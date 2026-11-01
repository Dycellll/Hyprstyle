using System.IO.Compression;
using System.Security.Cryptography;

static partial class Rice
{
    public static string Import(string file, string? nameOverride, bool replace, Action<string, string, int, int>? progress = null,
        ISet<string>? skip = null, IDictionary<string, string>? use = null)
    {
        var info = Read(file);
        string name = nameOverride ?? info.Manifest.Name;
        string path = CheckTarget(name, replace);

        string stage = Path.Join(Config.StyleDir, ".rice-import-" + Guid.NewGuid().ToString("N"));
        string? backup = null;

        try
        {
            using (var zip = ZipFile.OpenRead(info.FilePath))
                Build(zip, info, stage, progress, skip, use);

            var aliases = new List<string>();

            if (Styles.IsStyle(path))
            {
                aliases = Styles.ReadAliases(path);
                Undo.Forget(name);
                backup = stage + ".old";
                Directory.Move(path, backup);
            }

            Files.EnsureParent(path);

            if (backup == null && Directory.Exists(path))
                Directory.Delete(path);

            try
            {
                Directory.Move(stage, path);
            }
            catch
            {
                if (backup != null)
                    Directory.Move(backup, path);

                throw;
            }

            Styles.WriteAliases(path, aliases);

            if (backup != null)
                Files.DeleteDirectory(backup);
        }
        finally
        {
            Files.DeleteDirectory(stage);
            Styles.RemoveEmptyFolders();
        }

        return name;
    }

    public static string CheckTarget(string name, bool replace)
    {
        if (!Styles.IsValidName(name))
            throw new RiceException($"'{name}' isn't a valid style name. Pick another one with --name.");

        if (Styles.AliasOwner(name) is string owner)
            throw new RiceException($"'{name}' is already an alias of '{Styles.NameOf(owner)}'.");

        if (Styles.ParentStyle(name) is string parent)
            throw new RiceException($"'{parent}' is a style, so it can't also be a folder.");

        string path = Styles.PathOf(name);

        if (Styles.IsStyle(path))
        {
            if (!replace)
                throw new RiceException($"Style '{name}' already exists. Use --replace to overwrite it, or --name to pick another name.");

            return path;
        }

        bool blocked = File.Exists(path) ||
            (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any());

        if (blocked)
            throw new RiceException($"'{name}' already exists and isn't a style.");

        return path;
    }

    private static void Build(ZipArchive zip, RiceInfo info, string stage, Action<string, string, int, int>? progress,
        ISet<string>? skip, IDictionary<string, string>? use)
    {
        var manifest = info.Manifest;
        var chosen = manifest.Components.Where(c => skip == null || !skip.Contains(c.Name)).ToList();

        Directory.CreateDirectory(stage);
        File.Create(Path.Join(stage, Styles.Marker)).Dispose();
        string description = Styles.CleanDescription(manifest.Description);
        Styles.WriteDescription(stage, description.Length > Styles.MaxDescriptionLength
            ? description[..Styles.MaxDescriptionLength]
            : description);
        Styles.WriteNotes(stage, manifest.Notes.Length > Styles.MaxNotesLength ? manifest.Notes[..Styles.MaxNotesLength] : manifest.Notes);
        PerStyle.WriteDependencies(stage, manifest.Dependencies);

        if (zip.GetEntry(PreviewEntry) is { } preview)
        {
            using var input = preview.Open();
            using var output = File.Create(Path.Join(stage, Styles.PreviewFile));
            input.CopyTo(output);
        }

        var extracted = new Dictionary<string, string>();
        int number = 0;

        foreach (var component in chosen)
        {
            progress?.Invoke("Importing", component.Name, ++number, chosen.Count);
            Extract(zip, component, PerStyle.Data(stage, component.Name), extracted);
        }

        foreach (var extra in manifest.Extras)
            Extract(zip, extra, PerStyle.Data(stage, extra.Name), extracted);

        ExtractScripts(zip, manifest, stage, extracted);
        HyprStyle.Adopt(stage);

        PerStyle.Write(stage, chosen.Select(c => new LocalComponent
        {
            Name = c.Name,
            Type = c.Type,
            Source = c.Source,
            SaveHook = RewriteRefs(c.SaveHook, manifest.ScriptRefs),
            LoadHook = RewriteRefs(c.LoadHook, manifest.ScriptRefs),
            HyprConfig = c.HyprConfig,
            ReplacedBy = use != null && use.TryGetValue(c.Name, out var global) ? global : null
        }).ToList());

        HyprStyle.MigrateImported(stage);
    }

    private static void Extract(ZipArchive zip, RiceComponent component, string root, Dictionary<string, string> extracted)
    {
        string full = Path.GetFullPath(root);
        var directories = new List<(string Path, int Mode)>();

        foreach (var entry in component.Files)
        {
            string destination = entry.Path == "" ? full : Path.GetFullPath(Path.Join(full, entry.Path));

            if (entry.Path != "" && !destination.StartsWith(full + "/"))
                throw new RiceException($"Component '{component.Name}' has an unsafe path.");

            if (entry.Dir)
            {
                Directory.CreateDirectory(destination);
                directories.Add((destination, entry.Mode));
            }
            else if (entry.Link != null)
            {
                Files.EnsureParent(destination);
                File.CreateSymbolicLink(destination, entry.Link);
            }
            else
            {
                Files.EnsureParent(destination);

                if (extracted.TryGetValue(entry.Blob!, out var first))
                    File.Copy(first, destination, overwrite: true);
                else
                    ExtractBlob(zip, entry, destination, component.Name);

                extracted.TryAdd(entry.Blob!, destination);

                File.SetUnixFileMode(destination,
                    (UnixFileMode)(entry.Mode & 0x1FF) | UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        foreach (var (directory, mode) in directories)
        {
            File.SetUnixFileMode(directory,
                (UnixFileMode)(mode & 0x1FF) |
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static void ExtractBlob(ZipArchive zip, RiceFile entry, string destination, string component)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var input = zip.GetEntry(BlobPrefix + entry.Blob)!.Open();
        using (var output = File.Create(destination))
        {
            var buffer = new byte[1 << 20];
            int read;

            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                output.Write(buffer, 0, read);
            }
        }

        string actual = Convert.ToHexStringLower(hash.GetHashAndReset());

        if (entry.Sha256 != null && !string.Equals(actual, entry.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new RiceException($"The file is damaged: '{component}' didn't pass its checksum.");
    }
}
