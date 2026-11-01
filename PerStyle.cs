using System.Text.Json;
using System.Text.Json.Serialization;

sealed class LocalComponent
{
    public LocalComponent() {}
    public string Name { get; set; } = "";
    public string Type { get; set; } = "copy";
    public string? Source { get; set; }
    public string? SaveHook { get; set; }
    public string? LoadHook { get; set; }
    public bool HyprConfig { get; set; }
    public string? ReplacedBy { get; set; }
}

sealed class Dependency
{
    public Dependency() {}
    public string Name { get; set; } = "";
    public bool Optional { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true)]
[JsonSerializable(typeof(List<LocalComponent>))]
[JsonSerializable(typeof(List<Dependency>))]
partial class PerStyleJsonContext : JsonSerializerContext
{
}

static class PerStyle
{
    public const string FolderName = ".local";
    private const string DefinitionsName = "components.json";
    private const string DependenciesName = ".dependencies";

    public static string Folder(string stylePath) => Path.Join(stylePath, FolderName);

    public static string DataRoot(string stylePath) => Path.Join(Folder(stylePath), "data");

    public static string Data(string stylePath, string name) => Path.Join(DataRoot(stylePath), name);

    public static string DefinitionsFile(string stylePath) => Path.Join(Folder(stylePath), DefinitionsName);

    private static string DependenciesFile(string stylePath) => Path.Join(stylePath, DependenciesName);

    public static List<LocalComponent> Read(string stylePath)
    {
        string file = DefinitionsFile(stylePath);

        if (!File.Exists(file))
            return [];

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(file), PerStyleJsonContext.Default.ListLocalComponent) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static bool Has(string stylePath) => Read(stylePath).Count > 0;

    public static void Write(string stylePath, List<LocalComponent> components)
    {
        if (components.Count == 0)
        {
            Files.DeleteDirectory(Folder(stylePath));
            return;
        }

        string file = DefinitionsFile(stylePath);
        Files.EnsureParent(file);
        File.WriteAllText(file, JsonSerializer.Serialize(components, PerStyleJsonContext.Default.ListLocalComponent));
    }

    public static bool Remove(string stylePath, string name)
    {
        var components = Read(stylePath);

        if (components.RemoveAll(c => c.Name == name) == 0)
            return false;

        string data = Data(stylePath, name);

        if (Directory.Exists(data))
            Files.DeleteDirectory(data);
        else
            Files.DeleteFile(data);

        Write(stylePath, components);
        return true;
    }

    public static StyleComponent Build(LocalComponent c)
    {
        var global = string.IsNullOrEmpty(c.ReplacedBy)
            ? null
            : Config.ComponentConfigs.FirstOrDefault(g => g.Name == c.ReplacedBy);

        string type = global?.Type ?? c.Type;
        string? source = global != null ? global.Source : c.Source;
        string? saveHook = global != null ? global.SaveHook : c.SaveHook;
        string? loadHook = global != null ? global.LoadHook : c.LoadHook;

        StyleComponent component = type switch
        {
            "copy" => new CopyComponent(c.Name, Config.Expand(source), saveHook, loadHook, local: true),
            "script" => new ScriptComponent(c.Name, saveHook, loadHook, local: true),
            _ => throw new Exception($"Component '{c.Name}' has unknown type '{type}'")
        };

        return component;
    }

    public static bool SetReplacement(string stylePath, string name, string? globalName)
    {
        var components = Read(stylePath);
        var component = components.FirstOrDefault(c => c.Name == name);

        if (component == null)
            return false;

        component.ReplacedBy = globalName;
        Write(stylePath, components);
        return true;
    }

    public static List<Dependency> ReadDependencies(string stylePath)
    {
        string file = DependenciesFile(stylePath);

        if (!File.Exists(file))
            return [];

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(file), PerStyleJsonContext.Default.ListDependency) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static void WriteDependencies(string stylePath, List<Dependency> dependencies)
    {
        string file = DependenciesFile(stylePath);

        if (dependencies.Count == 0)
            Files.DeleteFile(file);
        else
            File.WriteAllText(file, JsonSerializer.Serialize(dependencies, PerStyleJsonContext.Default.ListDependency));
    }

    public static void CopyKept(string from, string to)
    {
        if (Directory.Exists(Folder(from)))
            Files.CopyDirectory(Folder(from), Folder(to));

        if (File.Exists(DependenciesFile(from)))
            File.Copy(DependenciesFile(from), DependenciesFile(to), overwrite: true);
    }
}
