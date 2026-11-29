using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

static class Previews
{
    public static void Capture(string stylePath)
    {
        try
        {
            Processes.Run("grim", GrimArgs(Path.Join(stylePath, Styles.PreviewFile)), suppressOutput: true);
        }
        catch
        {
        }
    }

    public static void Set(string[] args)
    {
        string? name = null;
        string? image = null;

        if (args.Length == 2)
        {
            name = args[0];
            image = args[1];
        }
        else if (args.Length == 1)
        {
            if (Styles.FindStyle(args[0]) != null)
                name = args[0];
            else
                image = args[0];
        }

        name ??= Styles.CurrentName();

        if (name == null)
        {
            Cli.Fail("No style selected.");
            return;
        }

        string? path = Styles.FindStyle(name);

        if (path == null)
        {
            Cli.Fail($"Style '{name}' does not exist.");
            return;
        }

        string target = Path.Join(path, Styles.PreviewFile);

        if (image == null)
        {
            TakeScreenshot(path, target);
            return;
        }

        string source = image.StartsWith("file://")
            ? Uri.UnescapeDataString(image[7..])
            : Config.Expand(image);

        if (!File.Exists(source))
        {
            Cli.Fail($"Couldn't find {image}.");
            return;
        }

        Files.CopyFile(source, target);
        Console.WriteLine($"Updated preview for {Styles.NameOf(path)}");
    }

    public static void Delete(string? name)
    {
        name ??= Styles.CurrentName();

        if (name == null)
        {
            Cli.Fail("No style selected.");
            return;
        }

        string? path = Styles.FindStyle(name);

        if (path == null)
        {
            Cli.Fail($"Style '{name}' does not exist.");
            return;
        }

        string file = Path.Join(path, Styles.PreviewFile);

        if (!File.Exists(file))
        {
            Cli.Fail($"'{Styles.NameOf(path)}' has no preview.");
            return;
        }

        File.Delete(file);
        Console.WriteLine($"Removed preview from {Styles.NameOf(path)}");
    }

    private static void TakeScreenshot(string stylePath, string target)
    {
        try
        {
            if (Processes.Run("grim", GrimArgs(target), suppressOutput: true) != 0)
                Cli.Fail("grim couldn't take a screenshot.");
            else
                Console.WriteLine($"Updated preview for {Styles.NameOf(stylePath)}");
        }
        catch (Win32Exception)
        {
            Cli.Fail("grim isn't installed or isn't on your PATH.");
            Cli.Notify("grim isn't installed or isn't on your PATH.");
        }
    }

    private static string[] GrimArgs(string target)
    {
        string? output = FocusedOutput();
        return output == null ? ["-s", "0.4", target] : ["-o", output, "-s", "0.4", target];
    }

    private static string? FocusedOutput()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("HYPRLAND_INSTANCE_SIGNATURE") != null)
            {
                using var doc = JsonDocument.Parse(Query("hyprctl", "-j", "monitors")!);
                foreach (var m in doc.RootElement.EnumerateArray())
                    if (m.GetProperty("focused").GetBoolean())
                        return m.GetProperty("name").GetString();
            }
            // This is literally "Hypr"style, there's no reason to add sway and niri support here, but oh well,
            // i found code for all of these so i might aswell, maybe hyprstyle works on sway and niri and thats cool
            else if (Environment.GetEnvironmentVariable("SWAYSOCK") != null)
            {
                using var doc = JsonDocument.Parse(Query("swaymsg", "-t", "get_outputs", "-r")!);
                foreach (var o in doc.RootElement.EnumerateArray())
                    if (o.GetProperty("focused").GetBoolean())
                        return o.GetProperty("name").GetString();
            }
            else if (Environment.GetEnvironmentVariable("NIRI_SOCKET") != null)
            {
                using var doc = JsonDocument.Parse(Query("niri", "msg", "--json", "focused-output")!);
                return doc.RootElement.GetProperty("name").GetString();
            }
        }
        catch
        {
        }

        return null;
    }

    private static string? Query(string file, params string[] args)
    {
        var info = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var a in args)
            info.ArgumentList.Add(a);

        using var process = Process.Start(info)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : null;
    }
}