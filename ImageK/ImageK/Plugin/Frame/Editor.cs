using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ImageK.Macros;

namespace ImageK.Plugin.Frame
{
    /// <summary>
    /// Simple TextBox-based editor for editing and running macros.
    /// </summary>
    public class Editor : PlugInFrame, Debugger
    {
        public const int MONOSPACED = 1, MENU_BAR = 2, RUN_BAR = 4, INSTALL_BUTTON = 8;
        public const int MACROS_MENU_ITEMS = 5;

        protected bool changes;
        private TextBox ta = null!;
        private Button? runButton, installButton;
        private static Editor? instance;
        private string? filePath;

        public Editor() : this(24, 80, 0, MENU_BAR)
        {
        }

        public Editor(string name) : this(24, 80, 0, getOptions(name))
        {
        }

        public Editor(int rows, int columns, int fontSize, int options) : base("Editor")
        {
            Text = "Editor";
            Width = Math.Max(420, columns * 8);
            Height = Math.Max(320, rows * 18);

            if ((options & RUN_BAR) != 0)
            {
                var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34 };
                runButton = new Button { Text = "Run", AutoSize = true };
                runButton.Click += (_, _) => runMacro();
                panel.Controls.Add(runButton);

                if ((options & INSTALL_BUTTON) != 0)
                {
                    installButton = new Button { Text = "Install", AutoSize = true };
                    installButton.Click += (_, _) => installMacros();
                    panel.Controls.Add(installButton);
                }
                Controls.Add(panel);
            }

            ta = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                AcceptsTab = true,
                AcceptsReturn = true,
                Dock = DockStyle.Fill,
                Font = (options & MONOSPACED) != 0
                    ? new Font(FontFamily.GenericMonospace, fontSize > 0 ? fontSize : 10f)
                    : new Font(FontFamily.GenericSansSerif, fontSize > 0 ? fontSize : 10f)
            };
            ta.TextChanged += (_, _) => changes = true;
            Controls.Add(ta);
            instance = this;
        }

        private static int getOptions(string? name)
        {
            int options = MENU_BAR;
            if (name == null) return options;
            if (name.EndsWith(".ijm", StringComparison.Ordinal) || name.EndsWith(".js", StringComparison.Ordinal)
                || name.EndsWith(".bsh", StringComparison.Ordinal) || name.EndsWith(".py", StringComparison.Ordinal))
                options |= RUN_BAR;
            if (name.EndsWith(".ijm", StringComparison.Ordinal))
                options |= INSTALL_BUTTON;
            return options;
        }

        public void create(string name, string text)
        {
            Text = string.IsNullOrEmpty(name) ? "Macro.ijm" : name;
            ta.Text = text ?? "";
            changes = false;
            if (IJ.GetInstance() != null && !Visible)
                Show();
        }

        public string getText() => ta.Text;

        public void setText(string text)
        {
            ta.Text = text ?? "";
            changes = false;
        }

        public void insertText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            ta.SelectedText = text;
        }

        public TextBox getTextArea() => ta;

        public void setFilePath(string? path) => filePath = path;
        public string? getFilePath() => filePath;

        public bool fileChanged() => changes;

        public string? runMacro()
        {
            string code = doInclude(ta.Text);
            return new Macro_Runner().runMacro(code, null);
        }

        public int installMacros()
        {
            return new MacroInstaller().install(doInclude(ta.Text));
        }

        public int debug(Interpreter interp, int mode)
        {
            return mode;
        }

        public static string doInclude(string macro)
        {
            if (string.IsNullOrEmpty(macro) || !macro.Contains("#include", StringComparison.Ordinal))
                return macro;
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return expandIncludes(macro, visited, 0);
        }

        private static string expandIncludes(string macro, HashSet<string> visited, int depth)
        {
            if (depth > 8) return macro;
            var sb = new StringBuilder();
            using var sr = new StringReader(macro);
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("#include", StringComparison.Ordinal))
                {
                    string rest = trimmed.Substring(8).Trim();
                    string includeName = rest.Trim('"', '\'', '<', '>', ' ');
                    string? resolved = resolveIncludePath(includeName);
                    if (resolved != null && visited.Add(resolved))
                    {
                        string incContent = File.ReadAllText(resolved);
                        sb.AppendLine(expandIncludes(incContent, visited, depth + 1));
                        continue;
                    }
                }
                sb.AppendLine(line);
            }
            return sb.ToString();
        }

        private static string? resolveIncludePath(string includeName)
        {
            if (string.IsNullOrEmpty(includeName)) return null;
            if (File.Exists(includeName)) return Path.GetFullPath(includeName);
            string? macrosDir = Menus.getMacrosPath();
            if (!string.IsNullOrEmpty(macrosDir))
            {
                string p = Path.Combine(macrosDir, includeName);
                if (File.Exists(p)) return Path.GetFullPath(p);
            }
            string cwd = Path.Combine(Directory.GetCurrentDirectory(), includeName);
            return File.Exists(cwd) ? Path.GetFullPath(cwd) : null;
        }

        public static Editor? getInstance() => instance;
    }
}
