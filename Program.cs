static class Program
{
    static void Main(string[] args)
    {
        if (args.Contains("--timing"))
        {
            Timing.Enabled = true;
            args = args.Where(a => a != "--timing").ToArray();
        }

        Timing.Mark("start");

        if (args.Contains("--no-transition"))
        {
            Transition.Disabled = true;
            args = args.Where(a => a != "--no-transition").ToArray();
        }

        ThreadPool.SetMinThreads(Math.Max(Environment.ProcessorCount, 8), 8);

        if (args.Length == 0)
        {
            Config.EnsureExists();
            Cli.Usage();
            return;
        }

        if (RunQuickCommand(args))
            return;

        Directory.CreateDirectory(Config.StyleDir);
        HyprStyle.Prepare();

        bool showNotice = true;

        switch (args[0])
        {
            case "list":
                StyleManager.ListStyles();
                break;

            case "save" when args.Length == 2:
                StyleManager.SaveStyle(args[1]);
                break;

            case "set" when args.Length == 2:
                StyleManager.SetStyle(args[1]);
                break;

            case "reload" when args.Length == 1:
                StyleManager.ReloadStyle();
                break;

            case "rename" when args.Length == 3:
                StyleManager.RenameStyle(args[1], args[2]);
                break;

            case "alias" when args.Length == 3:
                StyleManager.AddAlias(args[1], args[2]);
                break;

            case "deletealias" when args.Length == 3:
                StyleManager.RemoveAlias(args[1], args[2]);
                break;

            case "description" when args.Length >= 2:
                StyleManager.SetDescription(args[1], string.Join(' ', args[2..]));
                break;

            case "notes" when args.Length >= 2:
                StyleManager.SetNotes(args[1], string.Join(' ', args[2..]));
                break;

            case "undo" when args.Length == 1:
                StyleManager.UndoLast();
                break;

            case "delete" when args.Length == 2:
                StyleManager.DeleteStyle(args[1]);
                break;

            case "export":
                RiceCommands.Export(args[1..]);
                break;

            case "import":
                RiceCommands.Import(args[1..]);
                break;

            case "inspect":
                showNotice = !args.Contains("--json");
                RiceCommands.Inspect(args[1..]);
                break;

            case "components":
                RiceCommands.Components(args[1..]);
                break;

            case "removecomponent":
                RiceCommands.RemoveComponent(args[1..]);
                break;

            case "replacecomponent":
                RiceCommands.ReplaceComponent(args[1..]);
                break;

            case "deps":
                RiceCommands.Deps(args[1..]);
                break;

            case "json" when args.Length == 1:
                showNotice = false;
                StyleManager.PrintJson();
                break;

            case "gui" when args.Length == 1:
                showNotice = false;
                Gui.Open();
                break;

            case "gui" when args.Length == 3 && args[1] == "--import":
                showNotice = false;
                Gui.Open(args[2]);
                break;

            case "update" when args.Length == 1:
                showNotice = false;
                Updater.Update();
                break;

            default:
                Cli.Usage();
                Environment.ExitCode = 1;
                break;
        }

        if (showNotice)
            Updater.ShowNotice();

        Timing.Mark("done");
    }

    private static bool RunQuickCommand(string[] args)
    {
        switch (args[0])
        {
            case "current":
                StyleManager.CurrentStyle();
                return true;

            case "version" or "--version":
                Console.WriteLine(Updater.CurrentVersion);
                return true;

            case "changelogs" when args.Length == 1:
                Changelogs.Print();
                return true;

            case "--save-components" when args.Length == 2:
                Config.SaveComponents(args[1]);
                return true;

            case "--save-transition" when args.Length == 3:
                Config.SaveTransition(args[1], args[2]);
                return true;

            case "--refresh-update-cache":
                Updater.RefreshCache();
                return true;

            case "help":
                RiceCommands.Help(args[1..]);
                return true;

            case "setpreview" when args.Length <= 3:
                Previews.Set(args[1..]);
                Updater.ShowNotice();
                return true;

            case "deletepreview" when args.Length <= 2:
                Previews.Delete(args.Length == 2 ? args[1] : null);
                Updater.ShowNotice();
                return true;

            default:
                return false;
        }
    }
}
