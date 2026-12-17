using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ImageK.Plugin
{
    /** Implements the Plugins/Utilities/Find Commands command. */
    public class CommandFinder : PlugIn
    {
        public sealed class CommandMatch
        {
            public string Command { get; init; } = "";
            public string MenuLocation { get; init; } = "";
            public string ClassCommand { get; init; } = "";
        }

        private static Form frame;
        private static bool closeWhenRunning = Prefs.get("command-finder.close", false);
        private static bool applyLut;

        private TextBox prompt;
        private DataGridView grid;
        private CheckBox closeCheckBox;
        private CheckBox lutCheckBox;
        private List<CommandMatch> allCommands;

        public void run(string arg)
        {
            if (frame != null && !frame.IsDisposed)
            {
                frame.BringToFront();
                return;
            }
            allCommands = buildCommandIndex();
            if (IJ.GetInstance() != null)
                showWindow();
        }

        public static List<CommandMatch> findMatchingCommands(string query)
        {
            List<CommandMatch> all = buildCommandIndex();
            return filterCommands(all, query);
        }

        public static List<CommandMatch> filterCommands(List<CommandMatch> all, string query)
        {
            string[] words = (query ?? "").ToLowerInvariant().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var matches = new List<CommandMatch>();
            foreach (CommandMatch entry in all)
            {
                string cmdLower = entry.Command.ToLowerInvariant();
                string pathLower = entry.MenuLocation.ToLowerInvariant();
                bool ok = true;
                for (int i = 0; i < words.Length; i++)
                {
                    if (!cmdLower.Contains(words[i], StringComparison.Ordinal) && !pathLower.Contains(words[i], StringComparison.Ordinal))
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                    matches.Add(entry);
            }
            return matches;
        }

        public static List<CommandMatch> buildCommandIndex()
        {
            var menuPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            MenuStrip mbar = Menus.getMenuBar();
            if (mbar != null)
            {
                foreach (ToolStripItem top in mbar.Items)
                    collectMenuPaths(top as ToolStripMenuItem, "", menuPaths);
            }

            Dictionary<string, object> commands = Menus.getCommands();
            var list = new List<CommandMatch>();
            if (commands != null)
            {
                foreach (var kv in commands.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                {
                    string cmd = kv.Key;
                    string cls = kv.Value?.ToString() ?? "";
                    menuPaths.TryGetValue(cmd, out string loc);
                    list.Add(new CommandMatch
                    {
                        Command = cmd,
                        MenuLocation = loc ?? "",
                        ClassCommand = cls
                    });
                }
            }
            return list;
        }

        private static void collectMenuPaths(ToolStripMenuItem item, string prefix, Dictionary<string, string> paths)
        {
            if (item == null) return;
            if (item.DropDownItems.Count == 0)
            {
                string cmd = item.Text ?? "";
                if (cmd.Length > 0 && !paths.ContainsKey(cmd))
                    paths[cmd] = prefix;
                return;
            }
            string nextPrefix = string.IsNullOrEmpty(prefix) ? item.Text : prefix + ">" + item.Text;
            foreach (ToolStripItem sub in item.DropDownItems)
                collectMenuPaths(sub as ToolStripMenuItem, nextPrefix, paths);
        }

        private void showWindow()
        {
            var form = new Form
            {
                Text = "Find Commands",
                Size = new Size(640, 420),
                StartPosition = FormStartPosition.CenterScreen,
                KeyPreview = true
            };
            frame = form;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
            top.Controls.Add(new Label { Text = "Search:", AutoSize = true, Padding = new Padding(0, 5, 4, 0) });
            prompt = new TextBox { Width = 320 };
            prompt.TextChanged += (s, e) => populateGrid(prompt.Text);
            top.Controls.Add(prompt);

            closeCheckBox = new CheckBox { Text = "Close when running", Checked = closeWhenRunning, AutoSize = true };
            lutCheckBox = new CheckBox { Text = "Lookup Tables", Checked = applyLut, AutoSize = true };
            lutCheckBox.CheckedChanged += (s, e) =>
            {
                applyLut = lutCheckBox.Checked;
                if (applyLut) prompt.Text = "Lookup Tables";
                else populateGrid(prompt.Text);
            };
            top.Controls.Add(closeCheckBox);
            top.Controls.Add(lutCheckBox);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            grid.Columns.Add("Command", "Command");
            grid.Columns.Add("Menu", "Menu Path");
            grid.Columns.Add("Class", "Class");
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) runRow(e.RowIndex); };

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var closeBtn = new Button { Text = "Close", AutoSize = true };
            closeBtn.Click += (s, e) => form.Close();
            var runBtn = new Button { Text = "Run", AutoSize = true };
            runBtn.Click += (s, e) => { if (grid.SelectedRows.Count > 0) runRow(grid.SelectedRows[0].Index); };
            bottom.Controls.Add(closeBtn);
            bottom.Controls.Add(runBtn);

            form.Controls.Add(grid);
            form.Controls.Add(top);
            form.Controls.Add(bottom);

            form.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                    form.Close();
                else if (e.KeyCode == Keys.Enter && grid.Rows.Count == 1)
                    runRow(0);
            };
            form.FormClosed += (s, e) =>
            {
                Prefs.set("command-finder.close", closeCheckBox.Checked);
                frame = null;
            };

            populateGrid("");
            WindowManager.addWindow(form);
            form.Show();
        }

        private void populateGrid(string query)
        {
            if (grid == null) return;
            grid.Rows.Clear();
            foreach (CommandMatch m in filterCommands(allCommands, query))
                grid.Rows.Add(m.Command, m.MenuLocation, m.ClassCommand);
        }

        private void runRow(int rowIndex)
        {
            string cmd = grid.Rows[rowIndex].Cells[0].Value?.ToString();
            if (string.IsNullOrEmpty(cmd)) return;
            IJ.doCommand(cmd);
            closeWhenRunning = closeCheckBox.Checked;
            if (closeWhenRunning && frame != null && !frame.IsDisposed)
                frame.Close();
        }
    }
}
