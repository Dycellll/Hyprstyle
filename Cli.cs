using System.ComponentModel;

static class Cli
{
    private static readonly object OutputLock = new();

    public static void Progress(string action, string component, int current, int total)
    {
        lock (OutputLock)
        {
            Console.Write($"\r  {action,-8} {component,-28} [{current,2}/{total,2}]");
        }
    }

    public static void Finish(string message)
    {
        lock (OutputLock)
        {
            Console.WriteLine($"\r  ✓ {message,-48}");
        }
    }

    public static void Error(string message)
    {
        lock (OutputLock)
        {
            Console.WriteLine();
            Console.WriteLine($"  ✗ {message}");
        }
    }

    public static void Fail(string message)
    {
        Console.WriteLine(message);
        Environment.ExitCode = 1;
    }

    public static bool Ask(string question, bool defaultYes)
    {
        if (Console.IsInputRedirected)
            return false;

        Console.Write($"{question} {(defaultYes ? "[Y/n]" : "[y/N]")} ");

        string answer = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();

        return answer == "" ? defaultYes : answer is "y" or "yes";
    }

    public static void Notify(string message)
    {
        try
        {
            Processes.Run("notify-send", ["hyprstyle", message], suppressOutput: true);
        }
        catch (Win32Exception)
        {
        }
    }

    public static void NotifyAll(IReadOnlyList<string> messages) =>
        Concurrent.ForEach(messages, Notify);

    public static void Usage()
    {
        Console.WriteLine(
            """
            Usage:
              hyprstyle list -- List all saved styles.
              hyprstyle current -- Get the current style name, or "" if there's none. Most useful for other programs to read the current style name.
              hyprstyle save <name> -- Save a new style or replace an existing one.
              hyprstyle set <name|alias> [--no-transition] -- Load a saved style. Add --no-transition to skip the animation (works on reload and undo too).
              hyprstyle reload -- Load the current style again.
              hyprstyle rename <name> <new_name> -- Rename a saved style.
              hyprstyle alias <name> <alias> -- Give a style an alias.
              hyprstyle deletealias <name> <alias> -- Remove an alias from a style.
              hyprstyle description <name> [description] -- Set a short description (up to 60 characters) for a style, or remove it if none is given.
              hyprstyle undo -- Undo the last "set" or "save".
              hyprstyle setpreview [name] [image] -- Set a style's preview from an image, or from a screenshot if no image is given. Defaults to the current style.
              hyprstyle deletepreview [name] -- Remove a style's preview. Defaults to the current style.
              hyprstyle delete <name> -- Delete a saved style.
              hyprstyle export <name> [folder] -- Pack a style into a .rice file you can share. Asks which programs it needs.
              hyprstyle import <file.rice> -- Add a style from a .rice file. Checks its dependencies first and asks before changing anything. Takes --name, --replace, --yes and --ignore-deps.
              hyprstyle inspect <file.rice> -- Show what's inside a .rice file without importing it.
              hyprstyle deps <name> [add <program> [--optional] | remove <program>] -- List, add or remove the programs a style needs.
              hyprstyle components <name> -- List the components that belong only to this style, and how to replace them.
              hyprstyle removecomponent <name> <component> -- Remove one of a style's own components.
              hyprstyle replacecomponent <name> <component> <global|none> -- Run one of your global components in place of a style's own.
              hyprstyle help [export|import|components|deps] -- Show a short guide.
              hyprstyle --timing <command> -- Run any command and print how long each of its steps took, for finding what slows your loads and saves down.
              hyprstyle gui [--import <file.rice>] -- Open the quickshell GUI, optionally with a .rice file ready to import.
              hyprstyle json -- Print all style data as JSON.
              hyprstyle update -- Update hyprstyle to the latest release.
              hyprstyle changelogs -- Show what changed in every version up to the one you have.
              hyprstyle version -- Print the installed version.

            Config: ~/.config/hyprstyle/config.json
            """
        );
    }
}
