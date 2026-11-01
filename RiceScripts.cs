using System.IO.Compression;
using System.Text;

static partial class Rice
{
    public const string ScriptsFolder = ".scripts";

    private const long MaxScriptBytes = 1024 * 1024;
    private const int MaxScriptDepth = 4;
    private const int MaxScripts = 64;

    private static readonly string[] ScriptExtensions = [".sh", ".bash", ".zsh"];
    private static readonly char[] TokenSplitters = [' ', '\t', '\r', '\n', ';', '&', '|', '(', ')', '<', '>', '`'];
    private static readonly char[] TokenBoundaries = [' ', '\t', '\r', '\n', ';', '&', '|', '(', ')', '<', '>', '`', '=', '"', '\''];
    private static readonly char[] Wildcards = ['*', '?', '[', '{'];

    private sealed class ScriptBundle
    {
        public ScriptBundle(string stylePath)
        {
            StylePath = Path.GetFullPath(stylePath);
            DataRoot = Path.GetFullPath(PerStyle.DataRoot(stylePath));
            Root = Path.Join(DataRoot, ScriptsFolder);
        }

        public string StylePath { get; }
        public string DataRoot { get; }
        public string Root { get; }
        public Dictionary<string, string> Names { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Used { get; } = new(StringComparer.Ordinal);
        public List<RiceScriptRef> Refs { get; } = [];
        public Group Group { get; } = new(new RiceComponent { Name = "scripts" }, []);
    }

    public static List<string> ScriptNames(RiceManifest manifest) =>
        manifest.Scripts?.Files.Select(f => f.Path).ToList() ?? [];

    public static List<string> ScriptOriginals(RiceManifest manifest, string name) =>
        manifest.ScriptRefs.Where(r => r.To == name).Select(r => r.From.Trim('"', '\'')).Distinct().ToList();


    private static ScriptBundle? GatherScripts(string stylePath, List<Group> groups)
    {
        var bundle = new ScriptBundle(stylePath);

        foreach (var component in groups.Where(g => !g.Extra).Select(g => g.Component))
        {
            FindScripts(component.SaveHook, bundle, 0);
            FindScripts(component.LoadHook, bundle, 0);
        }

        return bundle.Group.Items.Count > 0 ? bundle : null;
    }

    private static void FindScripts(string? text, ScriptBundle bundle, int depth)
    {
        if (string.IsNullOrWhiteSpace(text) || depth > MaxScriptDepth)
            return;

        foreach (string piece in text.Split(TokenSplitters, StringSplitOptions.RemoveEmptyEntries))
        {
            string raw = StripAssignment(piece);
            string core = raw.Trim('"', '\'');

            if (core.Contains('"') || core.Contains('\''))
                continue;

            string? full = ResolveScript(core, bundle);

            if (full == null)
                continue;

            bool balanced = raw.Length >= 2 && (raw[0] == '"' || raw[0] == '\'') && raw[^1] == raw[0];
            bool whole = balanced || raw == core;
            string original = whole ? raw : core;

            if (!bundle.Names.TryGetValue(full, out string? name))
            {
                if (bundle.Names.Count >= MaxScripts)
                    continue;

                string content;

                try
                {
                    content = File.ReadAllText(full);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                name = ScriptName(bundle, full);
                bundle.Names[full] = name;

                var file = new RiceFile { Path = name, Size = new FileInfo(full).Length, Mode = ModeOf(full) };
                bundle.Group.Component.Files.Add(file);
                bundle.Group.Items.Add(new Packed(file, full));

                FindScripts(content, bundle, depth + 1);
            }

            if (!bundle.Refs.Any(r => r.From == original))
                bundle.Refs.Add(new RiceScriptRef { From = original, To = name, Bare = !whole });
        }
    }

    private static string StripAssignment(string piece)
    {
        int equals = piece.IndexOf('=');

        bool assignment = equals > 0 && piece[..equals].All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

        return assignment ? piece[(equals + 1)..] : piece;
    }

    private static string? ResolveScript(string token, ScriptBundle bundle)
    {
        string path = token;

        if (path.StartsWith("~/"))
            path = Config.Home + path[1..];
        else if (path.StartsWith("$HOME/"))
            path = Config.Home + path[5..];
        else if (path.StartsWith("${HOME}/"))
            path = Config.Home + path[7..];
        else if (path.StartsWith("$STYLE_PATH/"))
            path = bundle.DataRoot + path[11..];
        else if (path.StartsWith("${STYLE_PATH}/"))
            path = bundle.DataRoot + path[13..];

        if (!Path.IsPathRooted(path) || path.Contains('$') || path.IndexOfAny(Wildcards) >= 0)
            return null;

        string full = Path.GetFullPath(path);

        if (!ScriptExtensions.Contains(Path.GetExtension(full).ToLowerInvariant()) || !File.Exists(full))
            return null;

        if (new FileInfo(full).Length > MaxScriptBytes)
            return null;

        bool own = full.StartsWith(bundle.Root + "/");
        bool inStyle = full.StartsWith(bundle.StylePath + "/");

        if (inStyle && !own)
            return null;

        return inStyle || !IsOutsideHome(full) ? full : null;
    }

    private static string ScriptName(ScriptBundle bundle, string full)
    {
        if (full.StartsWith(bundle.Root + "/"))
        {
            string kept = full[(bundle.Root.Length + 1)..];
            bundle.Used.Add(kept);
            return kept;
        }

        string safe = new(Path.GetFileName(full)
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_')
            .ToArray());

        int number = 1;
        string name;

        do
        {
            name = $"{number++}-{safe}";
        }
        while (!bundle.Used.Add(name));

        return name;
    }


    private static void ValidateScripts(RiceManifest manifest, ZipArchive zip, string file)
    {
        if (manifest.Scripts == null)
        {
            if (manifest.ScriptRefs.Count > 0)
                throw new RiceException($"'{file}' isn't a valid .rice file.");

            return;
        }

        foreach (var script in manifest.Scripts.Files)
        {
            if (script.Path == "" || script.Dir || script.Link != null)
                throw new RiceException($"'{file}' has an unsafe entry in 'scripts'.");
        }

        ValidateFiles(manifest.Scripts, zip, file);

        var present = manifest.Scripts.Files.Select(f => f.Path).ToHashSet();

        if (manifest.ScriptRefs.Any(r => r.From == "" || !present.Contains(r.To)))
            throw new RiceException($"'{file}' has a script reference that doesn't match a bundled script.");
    }

    private static void ExtractScripts(ZipArchive zip, RiceManifest manifest, string stage, Dictionary<string, string> extracted)
    {
        if (manifest.Scripts is not { Files.Count: > 0 } scripts)
            return;

        string root = Path.Join(PerStyle.DataRoot(stage), ScriptsFolder);

        Extract(zip, scripts, root, extracted);

        foreach (var script in scripts.Files)
        {
            string path = Path.Join(root, script.Path);
            string text = File.ReadAllText(path);
            string rewritten = RewriteRefs(text, manifest.ScriptRefs) ?? text;

            if (rewritten != text)
                File.WriteAllText(path, rewritten);
        }
    }

    private static string? RewriteRefs(string? text, List<RiceScriptRef> refs)
    {
        if (string.IsNullOrEmpty(text) || refs.Count == 0)
            return text;

        foreach (var reference in refs.OrderByDescending(r => r.From.Length))
        {
            string path = $"$STYLE_PATH/{ScriptsFolder}/{reference.To}";
            text = ReplaceToken(text, reference.From, reference.Bare ? path : $"\"{path}\"");
        }

        return text;
    }

    private static string ReplaceToken(string text, string target, string to)
    {
        var result = new StringBuilder();
        int index = 0;

        while (index < text.Length)
        {
            int hit = text.IndexOf(target, index, StringComparison.Ordinal);

            if (hit < 0)
                break;

            int end = hit + target.Length;
            bool startsClean = hit == 0 || TokenBoundaries.Contains(text[hit - 1]);
            bool endsClean = end == text.Length || TokenBoundaries.Contains(text[end]);

            if (startsClean && endsClean)
            {
                result.Append(text, index, hit - index).Append(to);
                index = end;
            }
            else
            {
                result.Append(text, index, hit - index + 1);
                index = hit + 1;
            }
        }

        result.Append(text, index, text.Length - index);

        return result.ToString();
    }
}
