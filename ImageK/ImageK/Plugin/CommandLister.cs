using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using ImageK.Text;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** Lists installed ImageJ commands or keyboard shortcuts in a TextWindow. */
    public class CommandLister : PlugIn
    {
        public void run(string arg)
        {
            Menus.ensureInitialized();
            if (arg != null && arg.StartsWith("shortcuts", StringComparison.OrdinalIgnoreCase))
                listShortcuts();
            else
                listCommands();
        }

        public void listCommands()
        {
            string[] list = getCommands();
            var sb = new StringBuilder();
            for (int i = 0; i < list.Length; i++)
                sb.AppendLine(list[i]);
            new TextWindow("Commands", "Command\tPlugin", sb.ToString(), 450, 500);
        }

        public void listShortcuts()
        {
            string[] list = getShortcuts();
            var sb = new StringBuilder();
            for (int i = 0; i < list.Length; i++)
                sb.AppendLine(list[i]);
            new TextWindow("Shortcuts", "Shortcut\tCommand", sb.ToString(), 400, 500);
        }

        public string[] getCommands()
        {
            Menus.ensureInitialized();
            Dictionary<string, object> commands = Menus.getCommands();
            if (commands == null || commands.Count == 0)
                return Array.Empty<string>();

            var list = new List<string>(commands.Count);
            foreach (var kv in commands)
            {
                string key = kv.Key;
                string plugin = kv.Value?.ToString() ?? "";
                if (!string.IsNullOrEmpty(key) && key != "-")
                    list.Add(key + "\t" + plugin);
            }
            string[] arr = list.ToArray();
            StringSorter.sort(arr);
            return arr;
        }

        public string[] getShortcuts()
        {
            Menus.ensureInitialized();
            var list = new List<string>();

            Dictionary<Keys, string> shortcuts = Menus.getShortcuts();
            if (shortcuts != null)
            {
                foreach (var kv in shortcuts)
                    list.Add(formatKey(kv.Key) + "\t" + kv.Value);
            }

            Dictionary<Keys, string> macroShortcuts = Menus.getMacroShortcuts();
            if (macroShortcuts != null)
            {
                foreach (var kv in macroShortcuts)
                    list.Add(formatKey(kv.Key) + "\t" + kv.Value + " (macro)");
            }

            string[] arr = list.ToArray();
            StringSorter.sort(arr);
            return arr;
        }

        private static string formatKey(Keys key)
        {
            bool shift = (key & Keys.Shift) == Keys.Shift;
            Keys baseKey = key & ~Keys.Shift;
            string name = baseKey.ToString();
            if (baseKey >= Keys.A && baseKey <= Keys.Z)
            {
                char ch = (char)('a' + (baseKey - Keys.A));
                name = shift ? char.ToUpperInvariant(ch).ToString() : ch.ToString();
            }
            else if (baseKey >= Keys.D0 && baseKey <= Keys.D9)
            {
                name = ((char)('0' + (baseKey - Keys.D0))).ToString();
            }
            else if (baseKey >= Keys.F1 && baseKey <= Keys.F12)
            {
                name = baseKey.ToString();
            }
            else if (shift)
            {
                name = "shift " + name;
            }
            return name;
        }
    }
}
