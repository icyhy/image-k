using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Util;

namespace ImageK.Plugin.Frame
{
    /** Implements the Plugins/Utilities/Commands window, showing user-configured
        commands and recently executed commands. */
    public class Commands : PlugInFrame, CommandListener
    {
        public const string LOC_KEY = "commands.loc";
        public const string CMDS_KEY = "commands.cmds";
        private const string DIVIDER = "---------------";
        private const int MAX_RECENT = 15;

        private static readonly string[] DefaultCommands =
        {
            "Open...",
            "Close",
            "Save",
            "Invert",
            "Smooth",
            "Histogram",
            "Measure",
            DIVIDER
        };

        private static Commands? instance;
        private readonly ListBox listBox;
        private readonly Button editButton;
        private readonly List<string> commandList = new List<string>();

        public Commands() : base("Commands")
        {
            if (instance != null && !instance.IsDisposed)
            {
                if (IJ.GetInstance() != null)
                {
                    instance.Show();
                    instance.BringToFront();
                }
            }

            instance = this;
            Text = "Commands";
            Width = 240;
            Height = 360;

            listBox = new ListBox
            {
                Dock = DockStyle.Fill,
                SelectionMode = SelectionMode.One
            };
            listBox.DoubleClick += (_, _) => runSelectedCommand();
            listBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    runSelectedCommand();
                }
            };

            var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 36 };
            editButton = new Button
            {
                Text = "Edit",
                AutoSize = true,
                Location = new Point(8, 6)
            };
            editButton.Click += (_, _) => edit();
            bottomPanel.Controls.Add(editButton);

            Controls.Add(listBox);
            Controls.Add(bottomPanel);

            loadCommands();
            Executer.addCommandListener(this);

            FormClosing += (_, _) => cleanup();

            if (IJ.GetInstance() != null)
            {
                Point? loc = Prefs.getLocation(LOC_KEY);
                if (loc.HasValue && loc.Value != Point.Empty)
                {
                    StartPosition = FormStartPosition.Manual;
                    Location = loc.Value;
                }
                else
                {
                    StartPosition = FormStartPosition.CenterScreen;
                }
                Show();
            }
        }

        public static Commands? getInstance() => instance;

        private void loadCommands()
        {
            string saved = Prefs.get(CMDS_KEY, "");
            if (!string.IsNullOrWhiteSpace(saved))
            {
                string[] lines = Tools.split(saved, "\n");
                setCommands(lines);
                return;
            }
            setCommands(DefaultCommands);
        }

        public string[] getCommands() => commandList.ToArray();

        public void setCommands(string[] cmds)
        {
            commandList.Clear();
            bool hasDivider = false;
            if (cmds != null)
            {
                foreach (string raw in cmds)
                {
                    string item = raw?.Trim() ?? "";
                    if (item.Length == 0) continue;
                    if (item == DIVIDER) hasDivider = true;
                    commandList.Add(item);
                }
            }
            if (!hasDivider)
                commandList.Add(DIVIDER);

            refreshListBox();
        }

        private void refreshListBox()
        {
            listBox.BeginUpdate();
            listBox.Items.Clear();
            foreach (string cmd in commandList)
                listBox.Items.Add(cmd);
            listBox.EndUpdate();
        }

        private void runSelectedCommand()
        {
            if (listBox.SelectedItem is not string cmd)
                return;
            if (string.IsNullOrWhiteSpace(cmd) || cmd == DIVIDER)
                return;
            IJ.doCommand(cmd);
        }

        public string commandExecuting(string command)
        {
            if (string.IsNullOrWhiteSpace(command) ||
                command == "Commands..." ||
                command == DIVIDER)
            {
                return command;
            }

            int dividerIdx = commandList.IndexOf(DIVIDER);
            if (dividerIdx < 0)
            {
                commandList.Add(DIVIDER);
                dividerIdx = commandList.Count - 1;
            }

            // Do not duplicate entries above divider or recent duplicates below divider
            for (int i = dividerIdx + 1; i < commandList.Count; i++)
            {
                if (string.Equals(commandList[i], command, StringComparison.Ordinal))
                {
                    commandList.RemoveAt(i);
                    break;
                }
            }

            bool inPinnedSection = false;
            for (int i = 0; i < dividerIdx; i++)
            {
                if (string.Equals(commandList[i], command, StringComparison.Ordinal))
                {
                    inPinnedSection = true;
                    break;
                }
            }

            if (!inPinnedSection)
            {
                commandList.Insert(dividerIdx + 1, command);
                int recentCount = commandList.Count - (dividerIdx + 1);
                if (recentCount > MAX_RECENT)
                    commandList.RemoveRange(dividerIdx + 1 + MAX_RECENT, recentCount - MAX_RECENT);
                refreshListBox();
                saveCommands();
            }

            return command;
        }

        public void edit()
        {
            int dividerIdx = commandList.IndexOf(DIVIDER);
            int pinnedCount = dividerIdx >= 0 ? dividerIdx : commandList.Count;
            var pinnedSb = new StringBuilder();
            for (int i = 0; i < pinnedCount; i++)
                pinnedSb.AppendLine(commandList[i]);

            var recent = new List<string>();
            if (dividerIdx >= 0)
            {
                for (int i = dividerIdx + 1; i < commandList.Count; i++)
                    recent.Add(commandList[i]);
            }

            var gd = new GenericDialog("Edit Commands");
            gd.addTextAreas(pinnedSb.ToString(), null, 12, 30);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            string updated = gd.getNextText() ?? "";
            var merged = new List<string>();
            foreach (string line in updated.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0 && trimmed != DIVIDER)
                    merged.Add(trimmed);
            }
            merged.Add(DIVIDER);
            merged.AddRange(recent);
            setCommands(merged.ToArray());
            saveCommands();
        }

        private void saveCommands()
        {
            Prefs.set(CMDS_KEY, string.Join("\n", commandList));
        }

        private void cleanup()
        {
            Executer.removeCommandListener(this);
            saveCommands();
            if (IJ.GetInstance() != null && !IsDisposed)
                Prefs.saveLocation(LOC_KEY, Location);
            if (ReferenceEquals(instance, this))
                instance = null;
        }

        public override void close()
        {
            cleanup();
            base.close();
        }
    }
}
