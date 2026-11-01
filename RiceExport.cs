using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

static partial class Rice
{
    private static readonly HashSet<string> AlreadyCompressed = new(StringComparer.Ordinal)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".avif", ".gif", ".mp4", ".mkv", ".webm", ".mov",
        ".mp3", ".ogg", ".opus", ".flac", ".zip", ".gz", ".xz", ".zst", ".7z", ".woff2"
    };

    private static readonly HashSet<string> Compressible = new(StringComparer.Ordinal)
    {
        "", ".json", ".css", ".conf", ".lua", ".sh", ".qml", ".toml", ".ini", ".txt", ".svg",
        ".ttf", ".otf", ".bmp"
    };

    private sealed record Packed(RiceFile Entry, string Path);

    private sealed record Group(RiceComponent Component, List<Packed> Items, bool Extra = false);

    public static ExportResult Export(string name, string folder, bool overwrite, Action<string, string, int, int>? progress = null,
        ISet<string>? exclude = null)
    {
        string stylePath = Styles.FindStyle(name)
            ?? throw new RiceException($"Style '{name}' does not exist.");

        string styleName = Styles.NameOf(stylePath);
        string output = OutputPath(styleName, folder);

        if (File.Exists(output) && !overwrite)
            throw new RiceException($"{output} already exists.");

        var groups = Gather(stylePath);

        if (exclude != null)
            groups.RemoveAll(g => exclude.Contains(g.Component.Name));

        var scripts = GatherScripts(stylePath, groups);
        var manifest = new RiceManifest
        {
            Format = Format,
            MinVersion = Updater.CurrentVersion,
            Name = styleName,
            Description = Styles.ReadDescription(stylePath),
            Notes = Styles.ReadNotes(stylePath, true),
            Dependencies = PerStyle.ReadDependencies(stylePath),
            Components = groups.Where(g => !g.Extra).Select(g => g.Component).ToList(),
            Extras = groups.Where(g => g.Extra).Select(g => g.Component).ToList(),
            Scripts = scripts?.Group.Component,
            ScriptRefs = scripts?.Refs ?? []
        };

        var packed = new List<Group>(groups);

        if (scripts != null)
            packed.Add(scripts.Group);

        AssignBlobs(packed);

        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string temp = $"{output}.tmp{Environment.ProcessId}";
        long saved = 0;

        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                saved = WriteBlobs(zip, packed, progress);
                WritePreview(zip, stylePath);

                var entry = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal);
                using var manifestStream = entry.Open();
                JsonSerializer.Serialize(manifestStream, manifest, RiceJsonContext.Default.RiceManifest);
            }

            File.Move(temp, output, overwrite: true);
        }
        catch
        {
            Files.DeleteFile(temp);
            throw;
        }

        return new ExportResult(output, new FileInfo(output).Length, saved, scripts?.Group.Items.Count ?? 0);
    }

    public static List<ExportItem> ExportItems(string name)
    {
        string stylePath = Styles.FindStyle(name)
            ?? throw new RiceException($"Style '{name}' does not exist.");

        return Gather(stylePath).Select(g =>
        {
            var files = g.Component.Files;
            string kind = !g.Extra ? "component"
                : files.Count == 1 && files[0].Path == "" ? "file"
                : "folder";

            return new ExportItem(g.Component.Name, kind, files.Sum(f => f.Size));
        }).ToList();
    }

    private static List<Group> Gather(string stylePath)
    {
        var groups = new List<Group>();
        var local = PerStyle.Read(stylePath);
        var localNames = local.Select(c => c.Name).ToHashSet();

        foreach (var config in Config.ComponentConfigs.Where(c => !localNames.Contains(c.Name)))
        {
            var component = new RiceComponent
            {
                Name = config.Name,
                Type = config.Type,
                Source = Portable(config.Source),
                SaveHook = config.SaveHook,
                LoadHook = config.LoadHook
            };

            var group = new Group(component, []);
            Collect(group, Path.Join(stylePath, config.Name));

            if (component.Type == "script" || component.Files.Count > 0)
                groups.Add(group);
        }

        foreach (var config in local)
        {
            var component = new RiceComponent
            {
                Name = config.Name,
                Type = config.Type,
                Source = Portable(config.Source),
                SaveHook = config.SaveHook,
                LoadHook = config.LoadHook
            };

            var group = new Group(component, []);
            Collect(group, PerStyle.Data(stylePath, config.Name));
            groups.Add(group);
        }

        GatherExtras(stylePath, groups);

        return groups;
    }

    private static void GatherExtras(string stylePath, List<Group> groups)
    {
        var claimed = groups.Select(g => g.Component.Name).ToHashSet();

        foreach (string root in new[] { stylePath, PerStyle.DataRoot(stylePath) })
        {
            if (!Directory.Exists(root))
                continue;

            var entries = new DirectoryInfo(root)
                .EnumerateFileSystemInfos()
                .OrderBy(e => e.Name, StringComparer.Ordinal);

            foreach (var entry in entries)
            {
                bool skip = entry.Name.StartsWith('.') || entry.LinkTarget != null || claimed.Contains(entry.Name) ||
                    (entry is DirectoryInfo && File.Exists(Path.Join(entry.FullName, Styles.Marker)));

                if (skip)
                    continue;

                var group = new Group(new RiceComponent { Name = entry.Name }, [], true);
                Collect(group, entry.FullName);

                if (group.Component.Files.Count == 0)
                    continue;

                claimed.Add(entry.Name);
                groups.Add(group);
            }
        }
    }

    private static string? Portable(string? source)
    {
        if (string.IsNullOrEmpty(source))
            return source;

        if (source == Config.Home)
            return "~";

        return source.StartsWith(Config.Home + "/") ? "~" + source[Config.Home.Length..] : source;
    }

    private static void Collect(Group group, string data)
    {
        if (File.Exists(data))
        {
            var file = new RiceFile { Path = "", Size = new FileInfo(data).Length, Mode = ModeOf(data) };
            group.Component.Files.Add(file);
            group.Items.Add(new Packed(file, data));
        }
        else if (Directory.Exists(data))
        {
            CollectDirectory(group, data, data);
        }
    }

    private static void CollectDirectory(Group group, string root, string directory)
    {
        var entries = new DirectoryInfo(directory)
            .EnumerateFileSystemInfos()
            .OrderBy(e => e.Name, StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            string relative = Path.GetRelativePath(root, entry.FullName);

            if (entry.LinkTarget != null)
            {
                group.Component.Files.Add(new RiceFile { Path = relative, Link = entry.LinkTarget });
            }
            else if (entry is DirectoryInfo)
            {
                group.Component.Files.Add(new RiceFile { Path = relative, Dir = true, Mode = ModeOf(entry.FullName) });
                CollectDirectory(group, root, entry.FullName);
            }
            else
            {
                var file = new RiceFile { Path = relative, Size = ((FileInfo)entry).Length, Mode = ModeOf(entry.FullName) };
                group.Component.Files.Add(file);
                group.Items.Add(new Packed(file, entry.FullName));
            }
        }
    }

    private static int ModeOf(string path) => (int)File.GetUnixFileMode(path);

    private static void AssignBlobs(List<Group> groups)
    {
        var items = groups.SelectMany(g => g.Items).ToList();
        var sizes = items.GroupBy(i => i.Entry.Size).ToDictionary(g => g.Key, g => g.Count());
        int counter = 0;

        foreach (var item in items)
        {
            if (sizes[item.Entry.Size] > 1)
            {
                string hash = HashFile(item.Path);
                item.Entry.Sha256 = hash;
                item.Entry.Blob = hash;
            }
            else
            {
                item.Entry.Blob = $"n{counter++}";
            }
        }
    }

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);

        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static CompressionLevel LevelFor(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();

        if (AlreadyCompressed.Contains(extension))
            return CompressionLevel.NoCompression;

        return Compressible.Contains(extension) ? CompressionLevel.Optimal : CompressionLevel.Fastest;
    }

    private static long WriteBlobs(ZipArchive zip, List<Group> groups, Action<string, string, int, int>? progress)
    {
        var written = new HashSet<string>();
        long saved = 0;
        int number = 0;

        foreach (var group in groups)
        {
            progress?.Invoke("Packing", group.Component.Name, ++number, groups.Count);

            foreach (var item in group.Items)
            {
                if (!written.Add(item.Entry.Blob!))
                {
                    saved += item.Entry.Size;
                    continue;
                }

                string hash = WriteBlob(zip, item.Entry.Blob!, item.Path);
                item.Entry.Sha256 ??= hash;
            }
        }

        return saved;
    }

    private static string WriteBlob(ZipArchive zip, string key, string path)
    {
        var entry = zip.CreateEntry(BlobPrefix + key, LevelFor(path));

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var input = File.OpenRead(path);
        using var output = entry.Open();

        var buffer = new byte[1 << 20];
        int read;

        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            output.Write(buffer, 0, read);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static void WritePreview(ZipArchive zip, string stylePath)
    {
        string preview = Path.Join(stylePath, Styles.PreviewFile);

        if (!File.Exists(preview))
            return;

        var entry = zip.CreateEntry(PreviewEntry, CompressionLevel.NoCompression);
        using var input = File.OpenRead(preview);
        using var output = entry.Open();
        input.CopyTo(output);
    }
}
