using System.Text.RegularExpressions;

static class HyprStyle
{
    public const string FileName = "hyprstyle.lua";

    private static readonly Regex Loads = new(@"^\s*require\s*\(?\s*[""']hyprstyle[""']", RegexOptions.Multiline);

    public static StyleComponent Component { get; } = new HyprStyleComponent();

    public static string HyprDir => $"{Config.Home}/.config/hypr";

    public static string LivePath => Path.Join(HyprDir, FileName);

    private static string MainConfigPath => Path.Join(HyprDir, "hyprland.lua");

    public static string? SavedFile(string stylePath) =>
        new[] { Path.Join(stylePath, FileName), PerStyle.Data(stylePath, FileName) }.FirstOrDefault(File.Exists);

    public static void Prepare()
    {
        try
        {
            Migrate();
            EnsureSetup();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Cli.Error($"Couldn't set up {FileName}: {e.Message}");
        }
    }

    public static void EnsureSetup()
    {
        if (!Directory.Exists(HyprDir))
            return;

        if (!File.Exists(LivePath))
            File.WriteAllText(LivePath, "");

        string main = new FileInfo(MainConfigPath).ResolveLinkTarget(true)?.FullName ?? MainConfigPath;

        if (!File.Exists(main))
            return;

        string text = File.ReadAllText(main);

        if (Loads.IsMatch(text))
            return;

        WriteAtomic(main, $"require(\"{Path.GetFileNameWithoutExtension(FileName)}\")\n{text}");
    }

    private static void WriteAtomic(string path, string text)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }

    private static void RetireLiveFiles(HashSet<string> merge)
    {
        string root = Path.GetFullPath(HyprDir) + "/";

        var files = Config.ComponentConfigs
            .Where(c => merge.Contains(c.Name))
            .Select(c => Path.GetFullPath(Config.Expand(c.Source)))
            .Where(p => p.StartsWith(root) && File.Exists(p))
            .Distinct()
            .ToList();

        if (files.Count == 0)
            return;

        var parts = files.Select(p => File.ReadAllText(p).Trim()).Where(t => t != "").ToList();

        if (parts.Count > 0 && Directory.Exists(HyprDir))
        {
            string current = File.Exists(LivePath) ? File.ReadAllText(LivePath).TrimEnd() : "";
            string added = string.Join("\n\n", parts);

            File.WriteAllText(LivePath, (current == "" ? added : current + "\n\n" + added) + "\n");
        }

        string main = new FileInfo(MainConfigPath).ResolveLinkTarget(true)?.FullName ?? MainConfigPath;
        string? config = File.Exists(main) ? File.ReadAllText(main) : null;

        foreach (var file in files)
        {
            if (config != null)
            {
                string module = Path.GetRelativePath(root, file);
                module = module.EndsWith(".lua") ? module[..^4] : module;

                string[] names = [module, module.Replace('/', '.')];

                foreach (var name in names.Distinct())
                {
                    string pattern = @"^[ \t]*require[ \t]*\(?[ \t]*[""']" + Regex.Escape(name) + @"[""'][ \t]*\)?[ \t]*(--[^\n]*)?\r?(\n|$)";
                    config = Regex.Replace(config, pattern, "", RegexOptions.Multiline);
                }
            }

            File.Delete(file);
        }

        if (config != null)
            WriteAtomic(main, config);
    }

    public static void Adopt(string stylePath)
    {
        string data = PerStyle.Data(stylePath, FileName);

        if (File.Exists(data))
            File.Move(data, Path.Join(stylePath, FileName), overwrite: true);
    }

    public static void MigrateImported(string stylePath) => MigrateStyle(stylePath, []);

    private static bool Mergeable(string? source)
    {
        string path = Config.Expand(source);

        return path != "" && Path.GetFileName(path) != "hyprland.lua" && !Directory.Exists(path);
    }

    private static void Migrate()
    {
        var merge = Config.LegacyHyprNames
            .Where(name => Config.ComponentConfigs.FirstOrDefault(c => c.Name == name) is { Type: "copy" } c && Mergeable(c.Source))
            .ToHashSet();

        foreach (var style in Styles.FindStyles())
            MigrateStyle(style, merge);

        RetireLiveFiles(merge);
        Config.DropLegacyHypr(merge);
    }

    private static void MigrateStyle(string style, HashSet<string> merge)
    {
        var local = PerStyle.Read(style);
        var localNames = local.Select(c => c.Name).ToHashSet();

        var moving = local.Where(c => c.Type == "copy" &&
            (c.HyprConfig || (c.ReplacedBy != null && merge.Contains(c.ReplacedBy))) &&
            Mergeable(c.Source) &&
            !Directory.Exists(PerStyle.Data(style, c.Name))).ToList();

        var paths = Config.ComponentConfigs
            .Where(c => merge.Contains(c.Name) && !localNames.Contains(c.Name))
            .Select(c => Path.Join(style, c.Name))
            .Concat(moving.Select(c => PerStyle.Data(style, c.Name)))
            .Where(File.Exists)
            .ToList();

        if (paths.Count == 0 && moving.Count == 0)
            return;

        if (SavedFile(style) == null && paths.Count > 0)
        {
            string merged = string.Join("\n\n", paths.Select(p => File.ReadAllText(p).Trim()).Where(t => t != ""));

            if (merged != "")
                File.WriteAllText(Path.Join(style, FileName), merged + "\n");
        }

        foreach (var path in paths)
            Files.DeleteFile(path);

        if (moving.Count == 0)
            return;

        var kept = local.Where(c => !moving.Contains(c)).ToList();

        if (kept.Count > 0)
            PerStyle.Write(style, kept);
        else
            Files.DeleteFile(PerStyle.DefinitionsFile(style));
    }
}

sealed class HyprStyleComponent : StyleComponent
{
    public HyprStyleComponent() : base(HyprStyle.FileName)
    {
    }

    public override void Save(string stylePath)
    {
        HyprStyle.EnsureSetup();

        if (File.Exists(HyprStyle.LivePath))
            Files.CopyFile(HyprStyle.LivePath, Path.Join(stylePath, HyprStyle.FileName));
    }

    public override void Load(string stylePath)
    {
        HyprStyle.EnsureSetup();

        if (!Directory.Exists(HyprStyle.HyprDir))
            return;

        if (HyprStyle.SavedFile(stylePath) is string saved)
            Files.CopyFile(saved, HyprStyle.LivePath);
        else
            File.WriteAllText(HyprStyle.LivePath, "");
    }
}
