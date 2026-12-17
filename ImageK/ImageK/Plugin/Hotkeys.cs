using System;
using System.Collections.Generic;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;

namespace ImageK.Plugin
{
    /** Implements the Plugins/Shortcuts/Add Shortcut, Remove Shortcut and List Commands commands. */
    public class Hotkeys : PlugIn
    {
        private const string TITLE = "Hotkeys";
        private static string command = "";
        private static string shortcut = "";

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("install") || arg.Equals("install2"))
                installHotkey(arg);
            else if (arg.Equals("remove"))
                removeHotkey();
            else if (arg.Equals("list"))
                listCommands();
            else if (!string.IsNullOrEmpty(arg))
                new Executer(arg, null);
            IJ.register(typeof(Hotkeys));
        }

        private void installHotkey(string arg)
        {
            bool byName = arg.Equals("install2");
            string[] commands = byName ? null : getAllCommands();
            string[] shortcuts = getAvailableShortcuts();
            string nCommands = commands != null ? " (" + commands.Length + ")" : "";
            GenericDialog gd = new GenericDialog("Add Shortcut" + nCommands);
            gd.addChoice("Shortcut:", shortcuts, shortcuts.Length > 0 ? shortcuts[0] : "");
            if (byName)
                gd.addStringField("Command:", "", 20);
            else
                gd.addChoice("Command:", commands, string.IsNullOrEmpty(command) && commands.Length > 0 ? commands[0] : command);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            shortcut = gd.getNextChoice();
            if (byName)
            {
                command = gd.getNextString();
                Dictionary<string, object> cmds = Menus.getCommands();
                if (cmds == null || !cmds.ContainsKey(command))
                {
                    string command2 = command;
                    if (cmds == null || !cmds.ContainsKey(command))
                        command = command + " ";
                    if (cmds == null || !cmds.ContainsKey(command))
                    {
                        command = command2 + "...";
                        if (cmds == null || !cmds.ContainsKey(command))
                        {
                            command = command2;
                            IJ.error("Command not found:\n \n   \"" + command + "\"");
                            return;
                        }
                    }
                }
            }
            else
            {
                command = gd.getNextChoice();
                Dictionary<string, object> cmds = Menus.getCommands();
                if (command.Contains("[") && cmds != null && !cmds.ContainsKey(command))
                {
                    if (cmds.ContainsKey(command + "]"))
                        command += "]";
                }
            }
            string plugin = "ImageK.Plugin.Hotkeys(\"" + command + "\")";
            int err = Menus.installPlugin(plugin, Menus.SHORTCUTS_MENU, "*" + command, shortcut, IJ.GetInstance());
            switch (err)
            {
                case int c when c == Menus.COMMAND_IN_USE:
                    IJ.showMessage(TITLE, "The command \"" + command + "\" is already installed.");
                    break;
                case int c when c == Menus.INVALID_SHORTCUT:
                    IJ.showMessage(TITLE, "The shortcut must be a single character or F1-F24.");
                    break;
                case int c when c == Menus.SHORTCUT_IN_USE:
                    IJ.showMessage(TITLE, "The \"" + shortcut + "\" shortcut is in use.");
                    break;
                default:
                    shortcut = "";
                    break;
            }
        }

        private void removeHotkey()
        {
            string[] shortcuts = getShortcuts();
            if (shortcuts == null)
            {
                IJ.showMessage("Remove...", "No shortcuts found.");
                return;
            }
            GenericDialog gd = new GenericDialog("Remove");
            gd.addChoice("Shortcut:", shortcuts, shortcuts[0]);
            if (shortcuts.Length > 1)
                gd.addCheckbox("Remove all " + shortcuts.Length + " shortcuts", false);
            gd.addMessage("Shortcuts are not removed\nuntil ImageJ is restarted.");
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            command = gd.getNextChoice();
            bool removeAll = false;
            if (shortcuts.Length > 1)
                removeAll = gd.getNextBoolean();
            if (removeAll)
            {
                bool ok = IJ.showMessageWithCancel("Remove", "Remove all " + shortcuts.Length + " shortcuts?");
                if (!ok)
                    return;
                command = "";
            }
            else
            {
                shortcuts = new[] { command };
            }
            int count = 0;
            for (int i = 0; i < shortcuts.Length; i++)
            {
                int err = Menus.uninstallPlugin(shortcuts[i]);
                if (err == Menus.NORMAL_RETURN)
                    count++;
            }
            if (count == 0)
                IJ.ShowStatus("No shortcuts removed");
            else
                IJ.ShowStatus(count + " shortcut" + (count > 1 ? "s" : "") + " removed; ImageJ restart required");
        }

        public ResultsTable buildCommandsTable()
        {
            string[] commands = getAllCommands();
            Dictionary<string, object> classes = Menus.getCommands();
            ResultsTable rt = new ResultsTable();
            for (int i = 0; i < commands.Length; i++)
            {
                rt.incrementCounter();
                rt.addValue("Command", commands[i]);
                string plugin = classes != null && classes.TryGetValue(commands[i], out object obj) ? obj?.ToString() : "";
                rt.addValue("Plugin", plugin);
            }
            return rt;
        }

        private void listCommands()
        {
            ResultsTable rt = buildCommandsTable();
            if (IJ.GetInstance() != null || Interpreter.isBatchMode())
                rt.show("Commands");
        }

        public string[] getAllCommands()
        {
            var list = new List<string>();
            Dictionary<string, object> commandTable = Menus.getCommands();
            if (commandTable == null)
            {
                Menus.ensureInitialized();
                commandTable = Menus.getCommands();
            }
            if (commandTable == null)
                return Array.Empty<string>();
            Dictionary<Keys, string> shortcutTable = Menus.getShortcuts();
            var shortcutCommands = shortcutTable != null
                ? new HashSet<string>(shortcutTable.Values, StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
            foreach (string cmd in commandTable.Keys)
            {
                if (!cmd.StartsWith("*") && !cmd.StartsWith(" ") && cmd.Length < 35 && !shortcutCommands.Contains(cmd))
                    list.Add(cmd);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }

        public string[] getAvailableShortcuts()
        {
            var list = new List<string>();
            for (char c = '0'; c <= '9'; c++)
            {
                string sc = c.ToString();
                if (!Menus.shortcutInUse(sc))
                    list.Add(sc);
            }
            for (char c = 'a'; c <= 'z'; c++)
            {
                string sc = c.ToString();
                if (!Menus.shortcutInUse(sc))
                    list.Add(sc);
            }
            for (char c = 'A'; c <= 'Z'; c++)
            {
                string sc = c.ToString();
                if (!Menus.shortcutInUse(sc))
                    list.Add(sc);
            }
            for (int i = 1; i <= 12; i++)
            {
                string sc = "F" + i;
                if (!Menus.shortcutInUse(sc))
                    list.Add(sc);
            }
            return list.ToArray();
        }

        public string[] getShortcuts()
        {
            var list = new List<string>();
            Dictionary<string, object> commandTable = Menus.getCommands();
            if (commandTable == null)
                return null;
            foreach (string cmd in commandTable.Keys)
            {
                if (cmd.StartsWith("*"))
                    list.Add(cmd);
            }
            if (list.Count == 0)
                return null;
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }
    }
}
