abstract class StyleComponent
{
    public string Name { get; }

    protected StyleComponent(string name)
    {
        Name = name;
    }

    public abstract void Save(string stylePath);
    public abstract void Load(string stylePath);
}

sealed class CopyComponent : StyleComponent
{
    private readonly string source;
    private readonly string? saveHook;
    private readonly string? loadHook;
    private readonly bool local;

    public CopyComponent(string name, string source, string? saveHook, string? loadHook, bool local = false)
        : base(name)
    {
        this.source = source;
        this.saveHook = saveHook;
        this.loadHook = loadHook;
        this.local = local;
    }

    private string HookPath(string stylePath) =>
        local ? PerStyle.DataRoot(stylePath) : stylePath;

    private string DataPath(string stylePath) =>
        local ? PerStyle.Data(stylePath, Name) : Path.Join(stylePath, Name);

    public override void Save(string stylePath)
    {
        if (string.IsNullOrEmpty(source))
            return;

        string destination = DataPath(stylePath);

        if (Directory.Exists(source))
            Files.CopyDirectory(source, destination);
        else if (File.Exists(source))
            Files.CopyFile(source, destination);
        else
            return;

        Processes.RunHook(saveHook, HookPath(stylePath), Name);
    }

    public override void Load(string stylePath)
    {
        if (string.IsNullOrEmpty(source))
            return;

        string saved = DataPath(stylePath);

        if (Directory.Exists(saved))
            Files.ReplaceDirectory(saved, source);
        else if (File.Exists(saved))
            Files.CopyFile(saved, source);
        else
            return;

        Processes.RunHook(loadHook, HookPath(stylePath), Name);
    }
}

sealed class ScriptComponent : StyleComponent
{
    private readonly string? saveHook;
    private readonly string? loadHook;

    private readonly bool local;

    public ScriptComponent(string name, string? saveHook, string? loadHook, bool local = false) : base(name)
    {
        this.saveHook = saveHook;
        this.loadHook = loadHook;
        this.local = local;
    }

    private string HookPath(string stylePath) =>
        local ? PerStyle.DataRoot(stylePath) : stylePath;

    public override void Save(string stylePath) => Processes.RunHook(saveHook, HookPath(stylePath), Name);

    public override void Load(string stylePath) => Processes.RunHook(loadHook, HookPath(stylePath), Name);
}
