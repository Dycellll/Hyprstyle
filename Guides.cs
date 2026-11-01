static class Guides
{
    public const string Export =
        """
        Export a style as a .rice file you can send to friends.

          hyprstyle export <name> [folder] [--yes] [--exclude a,b]
          hyprstyle export <name> --list

          name     the style to export
          folder   where to put the file (default: the current folder)

        Example:
          hyprstyle export BlackWhite ~/Downloads/

        It packs all your components, plus the style's own if it has any.
        See what would go in with --list, and leave things out with
        --exclude (components, files or folders, separated by commas).
        Without --yes it asks if you want to leave anything out.
        It also asks which programs the style needs (kitty, quickshell...),
        so your friends know before they import it. You can set those ahead
        of time with: hyprstyle deps <name> add <program>
        It then lets you keep, change or write the style's extra details
        (credits, setup steps...). Set them ahead of time with:
        hyprstyle notes <name> <text>
        Add --yes to overwrite an existing file without being asked.
        """;

    public const string Import =
        """
        Import a .rice file someone sent you.

          hyprstyle import <file.rice> [--name <name>] [--replace] [--yes] [--ignore-deps]
                                  [--skip a,b] [--use a=global,b=global]

        Example:
          hyprstyle import ~/Downloads/black.rice

        It checks that you have the programs the style needs, shows what it
        will add, and asks before doing anything. Nothing is loaded yet. When
        it's done, load the style with: hyprstyle set <name>

          --name         save it under another name
          --replace      overwrite a style that has the same name
          --yes          don't ask for confirmation
          --ignore-deps  import even if a needed program wasn't found
          --skip         leave out components, comma separated
          --use          run your global component in place of one, as name=global

        Want a look inside first? Run: hyprstyle inspect <file.rice>
        """;

    public const string Components =
        """
        Components that belong to one style only. They come from imported
        styles, and can't be added to existing ones. An imported style runs
        only these.

          hyprstyle components <name>                              list them
          hyprstyle replacecomponent <name> <component> <global>   run a global component instead
          hyprstyle removecomponent <name> <component>             remove one
        """;

    public const string ComponentAdvice =
        """
        To use your own setup for one of them, replace it with a global component.
        It runs in its place, with the files that came with the style.
          hyprstyle replacecomponent BlackWhite kitty kitty
        Use "none" as the global component to go back to the style's own.
        """;

    public const string Deps =
        """
        The programs a style needs, shown to whoever imports it.

          hyprstyle deps <name>                           list them
          hyprstyle deps <name> add <program> [--optional]   add one
          hyprstyle deps <name> remove <program>          remove one

        Use --optional for programs the style still works without.
        Example:
          hyprstyle deps BlackWhite add kitty
          hyprstyle deps BlackWhite add fastfetch --optional
        """;
}
