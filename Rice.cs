using System.IO.Compression;
using System.Text.Json;

static partial class Rice
{
    private const int Format = 1;
    private const string ManifestEntry = "rice.json";
    private const string PreviewEntry = "preview.png";
    private const string BlobPrefix = "blobs/";
    private const long MaxManifestBytes = 16 * 1024 * 1024;

    public static string OutputPath(string name, string folder) =>
        Path.Join(Path.GetFullPath(Config.Expand(folder)), Path.GetFileName(name) + ".rice");

    public static bool IsOutsideHome(string? source)
    {
        if (string.IsNullOrEmpty(source))
            return false;

        string full = Path.GetFullPath(Config.Expand(source));

        return full != Config.Home && !full.StartsWith(Config.Home + "/");
    }

    public static RiceInfo Read(string file)
    {
        string path = Path.GetFullPath(Config.Expand(file));

        if (!File.Exists(path))
            throw new RiceException($"'{file}' doesn't exist.");

        try
        {
            using var zip = ZipFile.OpenRead(path);

            var manifest = ReadManifest(zip, file);
            Validate(manifest, zip, file);

            return new RiceInfo
            {
                FilePath = path,
                SizeBytes = new FileInfo(path).Length,
                Manifest = manifest,
                HasPreview = zip.GetEntry(PreviewEntry) != null,
                WillReplace = Styles.IsStyle(Styles.PathOf(manifest.Name)),
                Dependencies = manifest.Dependencies
                    .Select(d => new RiceDependency(d.Name, d.Optional, Dependencies.IsFound(d.Name)))
                    .ToList()
            };
        }
        catch (InvalidDataException)
        {
            throw new RiceException($"'{file}' isn't a valid .rice file.");
        }
    }

    private static RiceManifest ReadManifest(ZipArchive zip, string file)
    {
        var entry = zip.GetEntry(ManifestEntry)
            ?? throw new RiceException($"'{file}' isn't a valid .rice file.");

        if (entry.Length > MaxManifestBytes)
            throw new RiceException($"'{file}' isn't a valid .rice file.");

        try
        {
            using var stream = entry.Open();

            return JsonSerializer.Deserialize(stream, RiceJsonContext.Default.RiceManifest)
                ?? throw new RiceException($"'{file}' isn't a valid .rice file.");
        }
        catch (JsonException)
        {
            throw new RiceException($"'{file}' isn't a valid .rice file.");
        }
    }

    private static void Validate(RiceManifest manifest, ZipArchive zip, string file)
    {
        if (manifest.Format > Format)
            throw new RiceException($"'{file}' was made by a newer hyprstyle. Run 'hyprstyle update' and try again.");

        if (manifest.Format != Format)
            throw new RiceException($"'{file}' isn't a valid .rice file.");

        if (manifest.MinVersion != "" && Updater.IsNewer(manifest.MinVersion, Updater.CurrentVersion))
            throw new RiceException($"'{file}' needs hyprstyle {Updater.Clean(manifest.MinVersion)} or newer. Run 'hyprstyle update' and try again.");

        if (manifest.Dependencies.Any(d => string.IsNullOrWhiteSpace(d.Name)))
            throw new RiceException($"'{file}' has a dependency with no name.");

        var names = new HashSet<string>();

        foreach (var component in manifest.Components)
        {
            if (!IsSafeComponentName(component.Name))
                throw new RiceException($"'{file}' has a component with an invalid name: '{component.Name}'.");

            if (!names.Add(component.Name))
                throw new RiceException($"'{file}' has the component '{component.Name}' twice.");

            if (component.Type != "copy" && component.Type != "script")
                throw new RiceException($"Component '{component.Name}' has unknown type '{component.Type}'.");

            ValidateFiles(component, zip, file);
        }

        foreach (var extra in manifest.Extras)
        {
            if (!IsSafeComponentName(extra.Name) || !names.Add(extra.Name))
                throw new RiceException($"'{file}' has a file with an invalid name: '{extra.Name}'.");

            ValidateFiles(extra, zip, file);
        }

        ValidateScripts(manifest, zip, file);
    }

    private static bool IsSafeComponentName(string name) =>
        !string.IsNullOrWhiteSpace(name) && !name.Contains('/') && !name.StartsWith('.');

    private static bool IsSafeRelative(string path)
    {
        if (path == "")
            return true;

        return !Path.IsPathRooted(path) &&
            path.Split('/').All(part => part != "" && part != "." && part != "..");
    }

    private static void ValidateFiles(RiceComponent component, ZipArchive zip, string file)
    {
        var seen = new HashSet<string>();

        foreach (var entry in component.Files)
        {
            string problem = $"'{file}' has an unsafe entry in '{component.Name}'.";

            if (!IsSafeRelative(entry.Path) || !seen.Add(entry.Path))
                throw new RiceException(problem);

            if (entry.Path == "" && (component.Files.Count != 1 || entry.Dir || entry.Link != null))
                throw new RiceException(problem);

            if (entry.Link != null)
            {
                bool bad = entry.Link == "" || Path.IsPathRooted(entry.Link) ||
                    entry.Link.Split('/').Any(part => part == "..");

                if (bad)
                    throw new RiceException(problem);

                continue;
            }

            if (entry.Dir)
                continue;

            bool validKey = !string.IsNullOrEmpty(entry.Blob) && entry.Blob.All(char.IsAsciiLetterOrDigit);

            if (!validKey || zip.GetEntry(BlobPrefix + entry.Blob) == null)
                throw new RiceException($"'{file}' is damaged: a file of '{component.Name}' is missing.");
        }
    }
}
