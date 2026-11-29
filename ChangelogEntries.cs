static partial class Changelogs
{
    private static void Register()
    {
        AddChangelog("v1.8.1", 
            """
            - Fixed a bug with style screenshot captures, where the screenshot would capture all monitors, instead of only the focused monitor.
            """);
        AddChangelog("v1.8.0",
            """
            - Every style now carries a hyprstyle.lua, which holds its Hyprland settings (borders, animations, window rules...). It lives next to your hyprland.lua, and hyprstyle adds require("hyprstyle") to the top of hyprland.lua for you. Write the settings you want a style to carry in that file. Styles import and export with it, so they work on anyone's setup. See the README section "Writing your Hyprland config".
            - Removed the "One of Hyprland's own config files" switch and the hyprConfigComponents option. On the first run, hyprstyle pastes the files those components saved into each style's hyprstyle.lua, removes the components from your config and styles, and cleans up the option. The old files in ~/.config/hypr are deleted once their contents are in hyprstyle.lua, and their require() lines are removed from hyprland.lua. Old .rice files with flagged components are converted on import.
            - Fixed the details panel scrolling behind an open dropdown. Scrolling over a dropdown now only scrolls its list.
            - Improved CLI feature-parity with the GUI, for importing and exporting. CLI previously lacked some actions.
            """);
        AddChangelog("v1.7.1",
            """
            - Exporting now finds the shell scripts your hooks call (.sh, .bash and .zsh files in your home folder, and any scripts those call in turn), packs them into the .rice, and importing runs the bundled copies in their place. Importing lists them before it asks to continue.
            - Fixed the dropdown for a style's per-style components opening behind the components below it, and getting cut off at the bottom of the details panel.
            - Long dropdowns now show at most 7 rows and get a search bar, so you no longer scroll through every component. Type to filter, use the arrow keys and Enter to pick, Escape to close.
            - Redrew the .rice file icon. It's replaced when you install or update.
            """);
        AddChangelog("v1.7.0",
            """
            - Added exporting and importing. "hyprstyle export <name> [folder]" packs a style into a single .rice file you can send to friends, and "hyprstyle import <file.rice>" adds one. The GUI has an Export button in a style's details panel and an Import button next to Undo.
            - Exporting packs all your components along with the style, and asks which programs the style needs. Mark the ones it works without as optional. Importing checks you have them first, shows every component and hook it will add, and asks before changing anything.
            - Imported styles carry their own per-style components. They're marked in "hyprstyle list" and in the GUI, and you can view and remove them, never add them. An imported style runs only its own components, and you can swap any of them for one of your global components with "replacecomponent" or the dropdown in the GUI.
            - Added "hyprstyle inspect", "deps", "components", "replacecomponent", "removecomponent" and "help" for working with .rice files and per-style components.
            - .rice files now have their own icon, and double-clicking one opens the GUI with the import screen already filled in and checked. It's set up when you install or update, and you can also run "hyprstyle gui --import <file>".
            - .rice files store identical files once and never re-compress videos or images, and nothing is re-encoded, so quality never changes.
            """);
        AddChangelog("v1.6.2",
            """
            - Modified the GUI to run under a different process name (hyprstyle-gui), so that "pkill quickshell" in load hooks doesn't kill it.
            - Modified the transition to run under a different process name (hyprstyle-overlay), so that "pkill quickshell" in load hooks doesn't kill it.
            """);
        AddChangelog("v1.6.1",
            """
            - Added "--timing". Put it in a command, like "hyprstyle set my-style --timing", to see how long every step of a load or save took. Useful for optimizing your load/save times. Do note, they run in parallel, so the total time is not the sum of each step's time.
            """);
        AddChangelog("v1.6.0",
            """
            - Loading a style now plays a transition.
            - Pick between "circle" (grows from your cursor), "circle-centered", "horizontal", "vertical" and "diagonal", and set how long it lasts, in the GUI or with "transition" and "transitionMs" in config.json. Turn it off with "none", the GUI toggle, or --no-transition.
            - While a style loads, a subtle progress bar shows under the frozen screenshot, so the screen never just sits there.
            - The transition needs grim and quickshell. If either is missing, styles load as before.
            """);
        AddChangelog("v1.5.0",
            """
            - Styles can now have a short description, up to 60 characters. Set one with "hyprstyle description <name> <description>" or in the GUI's details panel. It shows up in "hyprstyle list" and under the style's name in the GUI.
            - Added "hyprstyle undo", and an Undo button in the GUI. It reverts your last load or save, and only remembers that one action.
            """);
        AddChangelog("v1.4.0",
            """
            - Added a Components tab in the GUI. Add, edit and remove your components there instead of editing config.json by hand.
            - Removed the "isDirectory" option. Hyprstyle works out on its own whether a component is a file or a folder, and removes the option from your config for you.
            - Added changelogs. Run "hyprstyle changelogs", or click the bar at the bottom of the GUI.
            - The GUI is now made of .qml files in ~/.config/hyprstyle/gui.
            """);
        AddChangelog("v1.3.1",
            """
            - Improved update logic on the GUI, which used to almost never trigger update checks on its own.
            """);
        AddChangelog("v1.3.0", 
            """
            - Improved the GUI by adding various animations and color to important actions.
            - Improved the updater by reducing the time between checks and adding notifications.
            - Fixed minor bugs regarding folder deleting, duplicate references, and various performance issues.
            """);
        AddChangelog("v1.2.3",
            """
            - Fixed a folder sidebar bug, where deleting the last folder would glitch the UI into thinking no styles existed, until you closed and reopened it.
            """);
        AddChangelog("v1.2.2",
            """
            - Fixed a GUI bug: the sidebar to pick between folders was the wrong width, taking up the entire window.
            - Reduced update cache lifetime from 12 hours to 1 hour. This means that updates on the github get noticed faster by the app.
            """);
        AddChangelog("v1.2.1",
            """
            - Fixed a minor bug with previews, where it would display the usage tutorial even though the command was valid.
            """);
        AddChangelog("v1.2.0",
            """
            - Added a GUI for Hyprstyle! Run "hyprstyle gui" to open it.
            - Added "hyprstyle reload", "hyprstyle rename", aliases, and various other commands.
            - Added "hyprstyle update" and the github update system.
            """);
        AddChangelog("v1.1.0",
            """
            - Improved speed of "hyprstyle current", which is now essentially instant.
            - A lot of minor bug fixes and improvements.
            """);
        AddChangelog("v1.0.0",
            """
            - Initial release of Hyprstyle.
            """);
    }
}
