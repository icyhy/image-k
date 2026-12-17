using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** Displays a floating panel containing ImageJ menu commands in a hierarchical tree. */
    public class ControlPanel : PlugIn
    {
        private readonly Dictionary<string, Form> panels = new Dictionary<string, Form>();
        private readonly List<string> visiblePanels = new List<string>();
        private readonly List<string> expandedNodes = new List<string>();
        private readonly Dictionary<string, string> treeCommands = new Dictionary<string, string>();
        private bool savePropsUponClose = true;
        private bool propertiesChanged = true;

        private Dictionary<string, object>? commands;
        private string[]? pluginsArray;
        private TreeNode? root;
        private Form? mainForm;

        public void run(string arg)
        {
            load();
        }

        public void load()
        {
            Menus.ensureInitialized();
            commands = Menus.getCommands();
            pluginsArray = Menus.getPlugins();
            root = doRootFromMenus();
            if (root == null || root.Nodes.Count == 0)
                return;

            loadProperties();
            if (IJ.GetInstance() != null)
                createPanel(root);
        }

        public TreeNode? getRoot() => root;

        public Dictionary<string, string> getTreeCommands() => treeCommands;

        public string[]? getPluginsArray() => pluginsArray;

        private TreeNode? doRootFromMenus()
        {
            var node = new TreeNode("Control Panel");
            MenuStrip? menuBar = Menus.getMenuBar();
            if (menuBar == null)
                return null;

            foreach (ToolStripItem topItem in menuBar.Items)
            {
                if (topItem is ToolStripMenuItem menu)
                {
                    var menuNode = new TreeNode(menu.Text);
                    recurseSubMenu(menu, menuNode);
                    node.Nodes.Add(menuNode);
                }
            }
            return node;
        }

        private void recurseSubMenu(ToolStripMenuItem menu, TreeNode node)
        {
            foreach (ToolStripItem item in menu.DropDownItems)
            {
                if (item is ToolStripSeparator)
                    continue;
                if (item is not ToolStripMenuItem mItem)
                    continue;

                string label = mItem.Text ?? "";
                if (label == "-" || label.Length == 0)
                    continue;

                if (mItem.DropDownItems.Count > 0)
                {
                    var subNode = new TreeNode(label);
                    recurseSubMenu(mItem, subNode);
                    node.Nodes.Add(subNode);
                }
                else
                {
                    var leaf = new TreeNode(label);
                    node.Nodes.Add(leaf);
                    string cmd = stripShortcutSuffix(label);
                    if (cmd == "Reload Plugins")
                        treeCommands[cmd] = "Reload Plugins From Panel";
                    else if (!treeCommands.ContainsKey(cmd))
                        treeCommands[cmd] = cmd;
                }
            }
        }

        private static string stripShortcutSuffix(string label)
        {
            int bracket = label.LastIndexOf('[');
            if (bracket > 0 && label.EndsWith("]", StringComparison.Ordinal))
                return label.Substring(0, bracket).TrimEnd();
            return label;
        }

        private void createPanel(TreeNode rootNode)
        {
            if (mainForm != null && !mainForm.IsDisposed)
            {
                mainForm.BringToFront();
                return;
            }

            var form = new Form
            {
                Text = "Control Panel",
                Width = 260,
                Height = 460
            };

            var menuStrip = new MenuStrip();
            var helpMenu = new ToolStripMenuItem("Help");
            helpMenu.Click += (_, _) => showHelp();
            var optionsMenu = new ToolStripMenuItem("Options");
            var saveItem = new ToolStripMenuItem("Save Properties on Close") { Checked = savePropsUponClose, CheckOnClick = true };
            saveItem.CheckedChanged += (_, _) => savePropsUponClose = saveItem.Checked;
            optionsMenu.DropDownItems.Add(saveItem);
            menuStrip.Items.Add(optionsMenu);
            menuStrip.Items.Add(helpMenu);

            var treeView = new TreeView
            {
                Dock = DockStyle.Fill,
                ShowLines = true,
                ShowPlusMinus = true,
                ShowRootLines = true
            };
            foreach (TreeNode child in rootNode.Nodes)
                treeView.Nodes.Add((TreeNode)child.Clone());

            restoreExpandedNodes(treeView);

            treeView.NodeMouseDoubleClick += (_, e) => executeNodeCommand(e.Node);
            treeView.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter && treeView.SelectedNode != null)
                {
                    e.Handled = true;
                    executeNodeCommand(treeView.SelectedNode);
                }
            };
            treeView.AfterExpand += (_, e) =>
            {
                if (e.Node != null) setExpandedStateProperty(getNodePathString(e.Node));
            };
            treeView.AfterCollapse += (_, e) =>
            {
                if (e.Node != null) unsetExpandedStateProperty(getNodePathString(e.Node));
            };

            form.MainMenuStrip = menuStrip;
            form.Controls.Add(treeView);
            form.Controls.Add(menuStrip);

            restoreGeometry(form, "Control_Panel.@Main");
            form.FormClosing += (_, _) =>
            {
                if (savePropsUponClose)
                    saveProperties();
                panels.Remove("Control_Panel");
                mainForm = null;
            };

            panels["Control_Panel"] = form;
            mainForm = form;
            form.Show();
        }

        private void executeNodeCommand(TreeNode? node)
        {
            if (node == null || node.Nodes.Count > 0)
                return;
            string cmd = stripShortcutSuffix(node.Text);
            if (!string.IsNullOrWhiteSpace(cmd))
                IJ.doCommand(cmd);
        }

        private static string getNodePathString(TreeNode node)
        {
            var parts = new Stack<string>();
            parts.Push(node.Text);
            TreeNode? cur = node.Parent;
            while (cur != null)
            {
                parts.Push(cur.Text);
                cur = cur.Parent;
            }
            return "[Control Panel, " + string.Join(", ", parts) + "]";
        }

        private void restoreExpandedNodes(TreeView treeView)
        {
            if (expandedNodes.Count == 0)
                return;
            void Walk(TreeNodeCollection nodes)
            {
                foreach (TreeNode n in nodes)
                {
                    if (hasExpandedStateProperty(getNodePathString(n)))
                        n.Expand();
                    Walk(n.Nodes);
                }
            }
            Walk(treeView.Nodes);
        }

        public void loadProperties()
        {
            visiblePanels.Clear();
            expandedNodes.Clear();
            Dictionary<string, string> properties = Prefs.getControlPanelProperties();
            foreach (var kv in properties)
            {
                string key = kv.Key.StartsWith(".", StringComparison.Ordinal)
                    ? kv.Key.Substring(1)
                    : kv.Key;
                string val = kv.Value;
                if (string.IsNullOrEmpty(val))
                    continue;
                if (char.IsDigit(val[0]))
                    visiblePanels.Add(key);
                else if (val == "expand")
                    expandedNodes.Add(key);
            }
        }

        public void saveProperties()
        {
            if (propertiesChanged)
            {
                if (mainForm != null && !mainForm.IsDisposed)
                {
                    Rectangle r = mainForm.Bounds;
                    Prefs.set("Control_Panel.@Main", $"{r.X} {r.Y} {r.Width} {r.Height}");
                }
                foreach (string s in expandedNodes)
                    Prefs.set(s, "expand");
            }
            propertiesChanged = false;
        }

        private static void restoreGeometry(Form form, string key)
        {
            string geom = Prefs.get(key, "");
            if (string.IsNullOrWhiteSpace(geom))
            {
                form.StartPosition = FormStartPosition.CenterScreen;
                return;
            }
            int[]? coords = new ControlPanel().s2ints(geom);
            if (coords != null && coords.Length == 4)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = new Rectangle(coords[0], coords[1], coords[2], coords[3]);
            }
            else
            {
                form.StartPosition = FormStartPosition.CenterScreen;
            }
        }

        public void setExpandedStateProperty(string item)
        {
            string s = pStr2Key(item);
            if (!expandedNodes.Contains(s))
                expandedNodes.Add(s);
            propertiesChanged = true;
        }

        public bool hasExpandedStateProperty(string item)
        {
            return expandedNodes.Contains(pStr2Key(item));
        }

        public void unsetExpandedStateProperty(string item)
        {
            expandedNodes.Remove(pStr2Key(item));
            propertiesChanged = true;
        }

        public void closeAll()
        {
            if (mainForm != null && !mainForm.IsDisposed)
                mainForm.Close();
            foreach (var form in new List<Form>(panels.Values))
            {
                if (!form.IsDisposed)
                    form.Close();
            }
            panels.Clear();
            mainForm = null;
        }

        public static void showHelp()
        {
            IJ.showMessage("About Control Panel...",
                "This plugin displays a panel with ImageJ commands in a hierarchical tree structure.\n\n" +
                "Usage:\n" +
                "  Double-click on a leaf node to launch the corresponding ImageJ command (or plugin).\n" +
                "  Double-click or click +/- on a branch node to expand or collapse it.\n\n" +
                "Author: Cezar M. Tigaret (c.tigaret@ucl.ac.uk)\n" +
                "This code is in the public domain.");
        }

        public string pStr2Key(string pathString)
        {
            string keyword = pathString ?? "";
            if (keyword.StartsWith("[", StringComparison.Ordinal))
                keyword = keyword.Substring(1);
            if (keyword.EndsWith("]", StringComparison.Ordinal))
                keyword = keyword.Substring(0, keyword.Length - 1);

            string[] tokens = keyword.Split(',');
            var sb = new StringBuilder();
            foreach (string raw in tokens)
            {
                string token = raw.TrimStart();
                if (sb.Length > 0) sb.Append('.');
                sb.Append(token);
            }
            return sb.ToString().Replace(' ', '_');
        }

        public string key2pStr(string keyword)
        {
            if (string.IsNullOrEmpty(keyword))
                return "[]";
            string[] tokens = keyword.Split('.', StringSplitOptions.RemoveEmptyEntries);
            string joined = string.Join(", ", tokens);
            return "[" + joined.Replace('_', ' ') + "]";
        }

        /** Breaks the specified string into an array of ints. Returns null if there is an error. */
        public int[]? s2ints(string? s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return null;
            string[] tokens = s.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
                return null;
            int[] ints = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!int.TryParse(tokens[i], out ints[i]))
                    return null;
            }
            return ints;
        }
    }
}
