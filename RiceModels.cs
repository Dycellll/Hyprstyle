using System.Text.Json.Serialization;

sealed class RiceFile
{
    public RiceFile() {}
    public string Path { get; set; } = "";
    public string? Blob { get; set; }
    public string? Sha256 { get; set; }
    public long Size { get; set; }
    public int Mode { get; set; }
    public string? Link { get; set; }
    public bool Dir { get; set; }
}

sealed class RiceComponent
{
    public RiceComponent() {}
    public string Name { get; set; } = "";
    public string Type { get; set; } = "copy";
    public string? Source { get; set; }
    public string? SaveHook { get; set; }
    public string? LoadHook { get; set; }
    public bool HyprConfig { get; set; }
    public List<RiceFile> Files { get; set; } = [];
}

sealed class RiceScriptRef
{
    public RiceScriptRef() {}
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public bool Bare { get; set; }
}

sealed class RiceManifest
{
    public RiceManifest() {}
    public int Format { get; set; }
    public string MinVersion { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<Dependency> Dependencies { get; set; } = [];
    public List<RiceComponent> Components { get; set; } = [];
    public List<RiceComponent> Extras { get; set; } = [];
    public RiceComponent? Scripts { get; set; }
    public List<RiceScriptRef> ScriptRefs { get; set; } = [];
}

readonly record struct RiceDependency(string Name, bool Optional, bool Found);

readonly record struct ExportItem(string Name, string Kind, long Bytes);

readonly record struct ExportResult(string Path, long Bytes, long SavedByDedup, int Scripts);

sealed class RiceInfo
{
    public required string FilePath { get; init; }
    public required long SizeBytes { get; init; }
    public required RiceManifest Manifest { get; init; }
    public required bool HasPreview { get; init; }
    public required bool WillReplace { get; init; }
    public required List<RiceDependency> Dependencies { get; init; }

    public List<RiceDependency> MissingRequired => Dependencies.Where(d => !d.Found && !d.Optional).ToList();

    public List<RiceDependency> MissingOptional => Dependencies.Where(d => !d.Found && d.Optional).ToList();
}

sealed class RiceException : Exception
{
    public RiceException(string message) : base(message)
    {
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RiceManifest))]
partial class RiceJsonContext : JsonSerializerContext
{
}
