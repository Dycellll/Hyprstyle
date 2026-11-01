using System.Text;
using System.Text.Json;

static class RiceCommands
{
    private sealed class Options
    {
        public List<string> Positional { get; } = [];
        public HashSet<string> Flags { get; } = [];
        public Dictionary<string, string> Values { get; } = [];
    }

    private static Options? Parse(string[] args, string[] flags, string[] valued)
    {
        var options = new Options();

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            if (valued.Contains(arg))
            {
                if (i + 1 >= args.Length)
                {
                    Cli.Fail($"{arg} needs a value.");
                    return null;
                }

                options.Values[arg] = args[++i];
            }
            else if (flags.Contains(arg))
            {
                options.Flags.Add(arg);
            }
            else if (arg.StartsWith("--"))
            {
                Cli.Fail($"Unknown option '{arg}'.");
                return null;
            }
            else
            {
                options.Positional.Add(arg);
            }
        }

        return options;
    }

    private static void ShowGuide(string guide)
    {
        Console.WriteLine(guide);
        Environment.ExitCode = 1;
    }

    private static string Size(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} B" : $"{value:0.#} {units[unit]}";
    }

    private static string Describe(Dependency dependency) =>
        dependency.Optional ? $"{dependency.Name} (optional)" : dependency.Name;

    public static void Help(string[] args)
    {
        if (args.Length == 0)
        {
            Cli.Usage();
            return;
        }

        string? guide = args[0] switch
        {
            "export" => Guides.Export,
            "import" => Guides.Import,
            "components" or "removecomponent" => Guides.Components + "\n\n" + Guides.ComponentAdvice,
            "deps" => Guides.Deps,
            _ => null
        };

        if (guide == null)
            Cli.Fail($"There's no guide for '{args[0]}'. Try: export, import, components, deps.");
        else
            Console.WriteLine(guide);
    }

    public static void Export(string[] args)
    {
        var options = Parse(args, ["--yes", "--list", "--json"], ["--exclude"]);

        if (options == null)
            return;

        if (options.Flags.Contains("--list") && options.Positional.Count == 1)
        {
            ListExportItems(options.Positional[0], options.Flags.Contains("--json"));
            return;
        }

        if (options.Positional.Count is < 1 or > 2)
        {
            ShowGuide(Guides.Export);
            return;
        }

        string name = options.Positional[0];
        string folder = options.Positional.Count == 2 ? options.Positional[1] : ".";
        bool yes = options.Flags.Contains("--yes");

        string? path = Styles.FindStyle(name);

        if (path == null)
        {
            Cli.Fail($"Style '{name}' does not exist.");
            return;
        }

        string output = Rice.OutputPath(Styles.NameOf(path), folder);
        bool overwrite = yes;

        if (File.Exists(output) && !yes)
        {
            if (!Cli.Ask($"{output} already exists. Overwrite it?", false))
            {
                Cli.Fail($"{output} already exists. Add --yes to overwrite it.");
                return;
            }

            overwrite = true;
        }

        var exclude = (options.Values.GetValueOrDefault("--exclude") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();

        if (!yes && !Console.IsInputRedirected)
        {
            AskDependencies(path);
            AskNotes(path);

            if (exclude.Count == 0)
                exclude = AskExclusions(name);
        }

        try
        {
            var result = Rice.Export(name, folder, overwrite, Cli.Progress, exclude);
            string saved = result.SavedByDedup > 0
                ? $", {Size(result.SavedByDedup)} saved by storing identical files once"
                : "";

            string bundled = result.Scripts > 0
                ? $", {result.Scripts} script{(result.Scripts == 1 ? "" : "s")} bundled"
                : "";

            Cli.Finish($"Exported {Styles.NameOf(path)} to {result.Path} ({Size(result.Bytes)}{saved}{bundled})");
        }
        catch (Exception e) when (e is RiceException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine();
            Cli.Fail(e.Message);
        }
    }

    private static void ListExportItems(string name, bool json)
    {
        try
        {
            var items = Rice.ExportItems(name);

            if (!json)
            {
                foreach (var item in items)
                    Console.WriteLine($"  {item.Name}  ({item.Kind}, {Size(item.Bytes)})");

                return;
            }

            using var stream = new MemoryStream();

            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartArray();

                foreach (var item in items)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", item.Name);
                    writer.WriteString("kind", item.Kind);
                    writer.WriteNumber("bytes", item.Bytes);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            Console.WriteLine(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        }
        catch (RiceException e)
        {
            Cli.Fail(e.Message);
        }
    }

    private static HashSet<string> AskExclusions(string name)
    {
        try
        {
            var items = Rice.ExportItems(name);

            if (items.Count == 0)
                return [];

            Console.WriteLine("This will be exported:");

            foreach (var item in items)
                Console.WriteLine($"  {item.Name}  ({item.Kind}, {Size(item.Bytes)})");

            Console.Write("Leave anything out? Type names separated by commas, or press Enter to include everything: ");

            string answer = Console.ReadLine() ?? "";
            var names = answer.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
            var unknown = names.Where(n => !items.Any(i => i.Name == n)).ToList();

            if (unknown.Count > 0)
                Console.WriteLine($"Ignoring names that don't exist: {string.Join(", ", unknown)}.");

            names.IntersectWith(items.Select(i => i.Name));
            return names;
        }
        catch (RiceException)
        {
            return [];
        }
    }

    private static void AskNotes(string stylePath)
    {
        string notes = Styles.ReadNotes(stylePath, true);

        if (notes != "")
        {
            Console.WriteLine("Extra details people see before importing:");

            foreach (string line in notes.Split('\n'))
                Console.WriteLine($"  {line.TrimEnd()}");

            if (Cli.Ask("Keep these?", true))
                return;
        }
        else
        {
            Console.WriteLine($"You can add extra details (credits, setup steps, tips) for people who import this. Up to {Styles.MaxNotesLength} characters.");
        }

        while (true)
        {
            Console.Write("Extra details (empty for none): ");
            string text = Console.ReadLine()?.Trim() ?? "";

            if (text.Length > Styles.MaxNotesLength)
            {
                Console.WriteLine($"That's {text.Length} characters, the limit is {Styles.MaxNotesLength}.");
                continue;
            }

            Styles.WriteNotes(stylePath, text, true);
            return;
        }
    }

    private static void PrintNotes(RiceManifest manifest)
    {
        if (string.IsNullOrWhiteSpace(manifest.Notes))
            return;

        Console.WriteLine();
        Console.WriteLine("Extra details:");

        foreach (string line in manifest.Notes.Split('\n'))
            Console.WriteLine($"  {line.TrimEnd()}");
    }

    private static void PrintNeeds(RiceInfo info)
    {
        Console.WriteLine();
        Console.WriteLine("Needs:");

        if (info.Dependencies.Count == 0)
            Console.WriteLine("  nothing");

        foreach (var dependency in info.Dependencies)
        {
            string label = dependency.Optional ? $"{dependency.Name} (optional)" : dependency.Name;
            Console.WriteLine($"  {(dependency.Found ? "✓" : "✗")} {label}");
        }
    }

    private static void AskDependencies(string stylePath)
    {
        var dependencies = PerStyle.ReadDependencies(stylePath);

        if (dependencies.Count > 0)
        {
            Console.WriteLine("This style needs:");

            foreach (var dependency in dependencies)
                Console.WriteLine($"  {Describe(dependency)}");

            if (Cli.Ask("Keep these?", true))
                return;

            dependencies = [];
        }
        else
        {
            Console.WriteLine("Does this style need any programs installed to look right (kitty, quickshell, fastfetch...)?");
        }

        while (true)
        {
            Console.Write("Program (empty to finish): ");
            string? line = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(line))
                break;

            bool optional = Cli.Ask("Is the style fine without it?", false);

            dependencies.RemoveAll(d => d.Name == line);
            dependencies.Add(new Dependency { Name = line, Optional = optional });
        }

        PerStyle.WriteDependencies(stylePath, dependencies);
    }

    public static void Import(string[] args)
    {
        var options = Parse(args, ["--replace", "--yes", "--ignore-deps"], ["--name", "--skip", "--use"]);

        if (options == null)
            return;

        if (options.Positional.Count != 1)
        {
            ShowGuide(Guides.Import);
            return;
        }

        bool yes = options.Flags.Contains("--yes");
        bool replace = options.Flags.Contains("--replace");

        try
        {
            var info = Rice.Read(options.Positional[0]);
            var missing = info.MissingRequired;

            if (missing.Count > 0 && !options.Flags.Contains("--ignore-deps"))
            {
                string names = string.Join(", ", missing.Select(d => d.Name));

                Cli.Fail($"Missing: {names}. Install them and run the command again. If one isn't a program (a font, say), add --ignore-deps.");
                return;
            }

            if (info.MissingOptional.Count > 0)
                Console.WriteLine($"Optional and not found: {string.Join(", ", info.MissingOptional.Select(d => d.Name))}.");

            string name = options.Values.GetValueOrDefault("--name") ?? info.Manifest.Name;

            Rice.CheckTarget(name, replace);
            PrintSummary(info, name);

            if (!yes && !Cli.Ask("Import it?", false))
            {
                Cli.Fail(Console.IsInputRedirected
                    ? "Importing needs a confirmation. Run it in a terminal, or add --yes."
                    : "Nothing was imported.");
                return;
            }

            var skip = (options.Values.GetValueOrDefault("--skip") ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();

            var use = new Dictionary<string, string>();

            foreach (string pair in (options.Values.GetValueOrDefault("--use") ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int at = pair.IndexOf('=');

                if (at > 0 && at < pair.Length - 1)
                    use[pair[..at]] = pair[(at + 1)..];
            }

            string imported = Rice.Import(options.Positional[0], options.Values.GetValueOrDefault("--name"), replace, Cli.Progress, skip, use);

            Cli.Finish($"Imported {imported}. Load it with: hyprstyle set {imported}");
            Console.WriteLine("Its components belong to this style only. See: hyprstyle help components");
        }
        catch (Exception e) when (e is RiceException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine();
            Cli.Fail(e.Message);
        }
    }

    private static void PrintSummary(RiceInfo info, string name)
    {
        var manifest = info.Manifest;
        bool hooks = false;

        Console.WriteLine();
        Console.WriteLine($"{name} ({Size(info.SizeBytes)})");

        if (manifest.Description != "")
            Console.WriteLine($"  {manifest.Description}");

        PrintNotes(manifest);
        PrintNeeds(info);

        Console.WriteLine();
        Console.WriteLine($"This adds {manifest.Components.Count} component{(manifest.Components.Count == 1 ? "" : "s")} to the style:");

        foreach (var component in manifest.Components)
        {
            Console.WriteLine($"  {component.Name,-20} {component.Type,-7} {component.Source}");

            if (!string.IsNullOrWhiteSpace(component.LoadHook))
            {
                hooks = true;
                Console.WriteLine($"    runs on load: {component.LoadHook}");
            }

            if (!string.IsNullOrWhiteSpace(component.SaveHook))
            {
                hooks = true;
                Console.WriteLine($"    runs on save: {component.SaveHook}");
            }

            if (Rice.IsOutsideHome(component.Source))
                Console.WriteLine("    ! this one is outside your home folder");
        }

        var scripts = Rice.ScriptNames(manifest);

        if (scripts.Count > 0)
        {
            hooks = true;
            Console.WriteLine();
            Console.WriteLine($"It also brings {scripts.Count} script{(scripts.Count == 1 ? "" : "s")} that the hooks run in place of the originals:");

            foreach (string script in scripts)
                Console.WriteLine($"  {script}  ({string.Join(", ", Rice.ScriptOriginals(manifest, script))})");
        }

        Console.WriteLine();

        if (hooks)
            Console.WriteLine("Hooks are shell commands that run on your machine. Only import files from people you trust.");
    }

    public static void Inspect(string[] args)
    {
        var options = Parse(args, ["--json"], []);

        if (options == null)
            return;

        if (options.Positional.Count != 1)
        {
            Console.WriteLine("Usage: hyprstyle inspect <file.rice> [--json]");
            Environment.ExitCode = 1;
            return;
        }

        RiceInfo info;

        try
        {
            info = Rice.Read(options.Positional[0]);
        }
        catch (RiceException e)
        {
            Cli.Fail(e.Message);
            return;
        }

        if (options.Flags.Contains("--json"))
            PrintInspectJson(info);
        else
            PrintInspect(info);
    }

    private static void PrintInspect(RiceInfo info)
    {
        var manifest = info.Manifest;

        Console.WriteLine($"{manifest.Name} ({Size(info.SizeBytes)})");

        if (manifest.Description != "")
            Console.WriteLine($"  {manifest.Description}");

        PrintNotes(manifest);
        PrintNeeds(info);

        Console.WriteLine();
        Console.WriteLine("Components:");

        foreach (var component in manifest.Components)
        {
            Console.WriteLine($"  {component.Name,-20} {component.Type,-7} {component.Source}");

            if (!string.IsNullOrWhiteSpace(component.LoadHook))
                Console.WriteLine($"    runs on load: {component.LoadHook}");

            if (!string.IsNullOrWhiteSpace(component.SaveHook))
                Console.WriteLine($"    runs on save: {component.SaveHook}");
        }

        var scripts = Rice.ScriptNames(manifest);

        if (scripts.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Bundled scripts:");

            foreach (string script in scripts)
                Console.WriteLine($"  {script}  ({string.Join(", ", Rice.ScriptOriginals(manifest, script))})");
        }

        if (info.WillReplace)
            Console.WriteLine($"\nA style called '{manifest.Name}' already exists. Importing needs --replace or --name.");
    }

    private static void PrintInspectJson(RiceInfo info)
    {
        var manifest = info.Manifest;

        using var stream = new MemoryStream();

        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteString("name", manifest.Name);
            json.WriteString("description", manifest.Description);
            json.WriteString("notes", manifest.Notes);
            json.WriteNumber("sizeBytes", info.SizeBytes);
            json.WriteBoolean("willReplace", info.WillReplace);

            json.WriteStartArray("dependencies");

            foreach (var dependency in info.Dependencies)
            {
                json.WriteStartObject();
                json.WriteString("name", dependency.Name);
                json.WriteBoolean("optional", dependency.Optional);
                json.WriteBoolean("found", dependency.Found);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("components");

            foreach (var component in manifest.Components)
            {
                json.WriteStartObject();
                json.WriteString("name", component.Name);
                json.WriteString("type", component.Type);
                json.WriteString("source", component.Source ?? "");
                json.WriteString("saveHook", component.SaveHook ?? "");
                json.WriteString("loadHook", component.LoadHook ?? "");
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("scripts");

            foreach (string script in Rice.ScriptNames(manifest))
            {
                json.WriteStartObject();
                json.WriteString("name", script);
                json.WriteString("replaces", string.Join(", ", Rice.ScriptOriginals(manifest, script)));
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        Console.WriteLine(Encoding.UTF8.GetString(stream.ToArray()));
    }

    public static void Components(string[] args)
    {
        if (args.Length != 1)
        {
            ShowGuide(Guides.Components + "\n\n" + Guides.ComponentAdvice);
            return;
        }

        string? path = Styles.FindStyle(args[0]);

        if (path == null)
        {
            Cli.Fail($"Style '{args[0]}' does not exist.");
            return;
        }

        string name = Styles.NameOf(path);
        var local = PerStyle.Read(path);

        if (local.Count == 0)
        {
            Console.WriteLine($"'{name}' has no per-style components.");
            return;
        }

        Console.WriteLine($"Per-style components of {name}:");

        foreach (var component in local)
            Console.WriteLine($"  {component.Name,-20} {component.Source}");

        Console.WriteLine();
        Console.WriteLine(Guides.ComponentAdvice.Replace("<name>", name));
    }

    public static void RemoveComponent(string[] args)
    {
        var options = Parse(args, ["--yes"], []);

        if (options == null)
            return;

        if (options.Positional.Count != 2)
        {
            ShowGuide(Guides.Components + "\n\n" + Guides.ComponentAdvice);
            return;
        }

        string? path = Styles.FindStyle(options.Positional[0]);
        string component = options.Positional[1];

        if (path == null)
        {
            Cli.Fail($"Style '{options.Positional[0]}' does not exist.");
            return;
        }

        string name = Styles.NameOf(path);

        if (!PerStyle.Read(path).Any(c => c.Name == component))
        {
            Cli.Fail(Config.ComponentConfigs.Any(c => c.Name == component)
                ? $"'{component}' is a global component. Manage those in the GUI's Components tab or in config.json."
                : $"'{name}' has no per-style component called '{component}'.");
            return;
        }

        bool yes = options.Flags.Contains("--yes");

        if (!yes && !Console.IsInputRedirected && !Cli.Ask($"Remove '{component}' from '{name}'?", false))
        {
            Cli.Fail("Nothing was removed.");
            return;
        }

        PerStyle.Remove(path, component);
        Console.WriteLine($"Removed '{component}' from {name}.");
    }

    public static void ReplaceComponent(string[] args)
    {
        var options = Parse(args, [], []);

        if (options == null)
            return;

        if (options.Positional.Count != 3)
        {
            ShowGuide(Guides.Components + "\n\n" + Guides.ComponentAdvice);
            return;
        }

        string? path = Styles.FindStyle(options.Positional[0]);
        string component = options.Positional[1];
        string global = options.Positional[2];

        if (path == null)
        {
            Cli.Fail($"Style '{options.Positional[0]}' does not exist.");
            return;
        }

        string name = Styles.NameOf(path);

        if (!PerStyle.Read(path).Any(c => c.Name == component))
        {
            Cli.Fail($"'{name}' has no per-style component called '{component}'.");
            return;
        }

        bool own = global == "none";

        if (!own && !Config.ComponentConfigs.Any(c => c.Name == global))
        {
            Cli.Fail($"There is no global component called '{global}'.");
            return;
        }

        PerStyle.SetReplacement(path, component, own ? null : global);

        Console.WriteLine(own
            ? $"'{component}' in {name} uses its own files again."
            : $"'{component}' in {name} now runs your global component '{global}'.");
    }

    public static void Deps(string[] args)
    {
        var options = Parse(args, ["--optional"], []);

        if (options == null)
            return;

        var words = options.Positional;

        if (words.Count == 0)
        {
            ShowGuide(Guides.Deps);
            return;
        }

        string? path = Styles.FindStyle(words[0]);

        if (path == null)
        {
            Cli.Fail($"Style '{words[0]}' does not exist.");
            return;
        }

        string name = Styles.NameOf(path);
        var dependencies = PerStyle.ReadDependencies(path);

        if (words.Count == 1)
        {
            if (dependencies.Count == 0)
                Console.WriteLine($"'{name}' has no dependencies.");

            foreach (var dependency in dependencies)
                Console.WriteLine($"  {Describe(dependency)}");

            return;
        }

        string program = string.Join(' ', words.Skip(2));

        if (words[1] is not ("add" or "remove") || program == "")
        {
            ShowGuide(Guides.Deps);
            return;
        }

        if (words[1] == "add")
        {
            dependencies.RemoveAll(d => d.Name == program);
            dependencies.Add(new Dependency { Name = program, Optional = options.Flags.Contains("--optional") });
            PerStyle.WriteDependencies(path, dependencies);
            Console.WriteLine($"Added {Describe(dependencies[^1])} to {name}.");
            return;
        }

        if (dependencies.RemoveAll(d => d.Name == program) == 0)
        {
            Cli.Fail($"'{name}' doesn't list '{program}'.");
            return;
        }

        PerStyle.WriteDependencies(path, dependencies);
        Console.WriteLine($"Removed {program} from {name}.");
    }
}
