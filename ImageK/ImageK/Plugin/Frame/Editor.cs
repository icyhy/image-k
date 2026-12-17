using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;

namespace ImageK.Plugin.Frame
{
    /// <summary>
    /// Simple TextBox-based editor for editing, formatting, saving, running, and debugging macros.
    /// </summary>
    public class Editor : PlugInFrame, Debugger
    {
        public const int MAX_SIZE = 28000, XINC = 10, YINC = 18;
        public const int MONOSPACED = 1, MENU_BAR = 2, RUN_BAR = 4, INSTALL_BUTTON = 8;
        public const int MACROS_MENU_ITEMS = 15;
        public const string INTERACTIVE_NAME = "Interactive Interpreter";
        public static Editor? currentMacroEditor;
        public static string JavaScriptIncludes = "importClass(Packages.ij.*);\n";

        protected bool changes;
        private readonly TextBox ta = null!;
        private readonly Button? runButton, installButton;
        private readonly MenuStrip? menuStrip;
        private static Editor? instance;
        private static string? defaultDir;
        private string? filePath;
        private string? rejectMacrosMsg;
        private bool isMacroWindow;
        private string? searchString;
        private bool caseSensitiveSearch;
        private int debugMode = Debugger.NOT_DEBUGGING;
        private int debugLine;
        private MacroInstaller? macroInstaller;

        public Editor() : this(24, 80, 0, MENU_BAR)
        {
        }

        public Editor(string name) : this(24, 80, 0, getOptions(name))
        {
        }

        public Editor(int rows, int columns, int fontSize, int options) : base("Editor")
        {
            Text = "Editor";
            Width = Math.Max(460, columns * 8);
            Height = Math.Max(340, rows * 18);

            if ((options & MENU_BAR) != 0)
            {
                menuStrip = buildMenuStrip();
                MainMenuStrip = menuStrip;
                Controls.Add(menuStrip);
            }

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
            ta.BringToFront();
            instance = this;
        }

        private MenuStrip buildMenuStrip()
        {
            var ms = new MenuStrip();
            var fileMenu = new ToolStripMenuItem("File");
            fileMenu.DropDownItems.Add("New...", null, (_, _) => create("Untitled.ijm", ""));
            fileMenu.DropDownItems.Add("Save", null, (_, _) => save());
            fileMenu.DropDownItems.Add("Save As...", null, (_, _) => saveAs());
            fileMenu.DropDownItems.Add("Revert", null, (_, _) => revert());

            var editMenu = new ToolStripMenuItem("Edit");
            editMenu.DropDownItems.Add("Undo", null, (_, _) => ta.Undo());
            editMenu.DropDownItems.Add("Cut", null, (_, _) => ta.Cut());
            editMenu.DropDownItems.Add("Copy", null, (_, _) => ta.Copy());
            editMenu.DropDownItems.Add("Paste", null, (_, _) => ta.Paste());
            editMenu.DropDownItems.Add("Select All", null, (_, _) => ta.SelectAll());
            editMenu.DropDownItems.Add("Zap Gremlins", null, (_, _) => zapGremlins());

            var fontMenu = new ToolStripMenuItem("Font");
            fontMenu.DropDownItems.Add("Make Text Larger", null, (_, _) => setFont(new Font(ta.Font.FontFamily, ta.Font.Size + 2f, ta.Font.Style)));
            fontMenu.DropDownItems.Add("Make Text Smaller", null, (_, _) => setFont(new Font(ta.Font.FontFamily, Math.Max(8f, ta.Font.Size - 2f), ta.Font.Style)));

            var macrosMenu = new ToolStripMenuItem("Macros");
            macrosMenu.DropDownItems.Add("Run Macro", null, (_, _) => runMacro(false));
            macrosMenu.DropDownItems.Add("Evaluate Line", null, (_, _) => evaluateLine());
            macrosMenu.DropDownItems.Add("Install Macros", null, (_, _) => installMacros());
            macrosMenu.DropDownItems.Add("Abort Macro", null, (_, _) => abortMacro());

            ms.Items.AddRange(new ToolStripItem[] { fileMenu, editMenu, fontMenu, macrosMenu });
            return ms;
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

        public void positionWindow()
        {
            Rectangle maxBounds = GUI.getMaxWindowBounds(this);
            int x = Math.Max(maxBounds.Left, Location.X + XINC);
            int y = Math.Max(maxBounds.Top, Location.Y + YINC);
            Location = new Point(x, y);
        }

        public void create(string name, string text)
        {
            Text = string.IsNullOrEmpty(name) ? "Macro.ijm" : name;
            isMacroWindow = Text.EndsWith(".ijm", StringComparison.OrdinalIgnoreCase)
                || Text.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
            ta.Text = text ?? "";
            changes = false;
            if (IJ.GetInstance() != null && !Visible)
                Show();
        }

        public void createMacro(string name, string text)
        {
            isMacroWindow = true;
            create(name, text);
            currentMacroEditor = this;
        }

        public void setRejectMacrosMsg(string? msg) => rejectMacrosMsg = msg;
        public string? getRejectMacrosMsg() => rejectMacrosMsg;

        public void open(string dir, string name)
        {
            string path = string.IsNullOrEmpty(dir) ? name : Path.Combine(dir, name);
            if (!File.Exists(path))
            {
                IJ.error("Editor", "File not found: " + path);
                return;
            }
            string text = File.ReadAllText(path);
            filePath = path;
            defaultDir = Path.GetDirectoryName(path);
            create(Path.GetFileName(path), text);
        }

        public bool save()
        {
            if (string.IsNullOrEmpty(filePath))
                return saveAs();
            return saveToPath(filePath);
        }

        public bool saveAs(string? path = null)
        {
            string? targetPath = path;
            if (string.IsNullOrEmpty(targetPath))
            {
                var sd = new SaveDialog("Save As...", Text, "");
                string? dir = sd.getDirectory();
                string? name = sd.getFileName();
                if (string.IsNullOrEmpty(name))
                    return false;
                targetPath = string.IsNullOrEmpty(dir) ? name : Path.Combine(dir, name);
            }
            return saveToPath(targetPath);
        }

        private bool saveToPath(string path)
        {
            File.WriteAllText(path, ta.Text ?? "", new UTF8Encoding(false));
            filePath = path;
            defaultDir = Path.GetDirectoryName(path);
            Text = Path.GetFileName(path);
            changes = false;
            return true;
        }

        public bool revert()
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;
            ta.Text = File.ReadAllText(filePath);
            changes = false;
            return true;
        }

        public void display(string title, string text)
        {
            create(title, text);
        }

        public string getText() => ta.Text;

        public void setText(string text)
        {
            ta.Text = text ?? "";
            changes = false;
        }

        public void append(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            ta.AppendText(s);
        }

        public void insertText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            ta.SelectedText = text;
        }

        public TextBox getTextArea() => ta;

        public void setFont(Font font)
        {
            if (font != null)
                ta.Font = font;
        }

        public int getFontSize() => (int)Math.Round(ta.Font.Size);

        public void setIsMacroWindow(bool mw) => isMacroWindow = mw;
        public bool getIsMacroWindow() => isMacroWindow;

        public static void setDefaultDirectory(string dir) => defaultDir = dir;
        public static string? getDefaultDirectory() => defaultDir;

        public void setFilePath(string? path) => filePath = path;
        public string? getFilePath() => filePath;

        public bool fileChanged() => changes;

        public bool find(string searchStr, bool caseSensitive = false)
        {
            if (string.IsNullOrEmpty(searchStr)) return false;
            searchString = searchStr;
            caseSensitiveSearch = caseSensitive;
            return findNext(0);
        }

        public bool findNext()
        {
            int start = ta.SelectionStart + ta.SelectionLength;
            return findNext(start);
        }

        private bool findNext(int startIndex)
        {
            if (string.IsNullOrEmpty(searchString)) return false;
            string text = ta.Text ?? "";
            StringComparison cmp = caseSensitiveSearch ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int idx = text.IndexOf(searchString, Math.Min(startIndex, text.Length), cmp);
            if (idx < 0 && startIndex > 0)
                idx = text.IndexOf(searchString, 0, cmp);
            if (idx < 0) return false;
            ta.Select(idx, searchString.Length);
            return true;
        }

        public void gotoLine(int lineNumber)
        {
            string text = ta.Text ?? "";
            if (lineNumber < 1) lineNumber = 1;
            int pos = 0;
            int currentLine = 1;
            while (currentLine < lineNumber && pos < text.Length)
            {
                if (text[pos++] == '\n')
                    currentLine++;
            }
            int lineEnd = text.IndexOf('\n', pos);
            if (lineEnd < 0) lineEnd = text.Length;
            ta.Select(pos, Math.Max(0, lineEnd - pos));
        }

        public void commentSelection()
        {
            string prefix = Text.EndsWith(".py", StringComparison.OrdinalIgnoreCase) ? "# " : "// ";
            transformSelectedLines(line => line.StartsWith(prefix, StringComparison.Ordinal) ? line : prefix + line);
        }

        public void uncommentSelection()
        {
            transformSelectedLines(line =>
            {
                if (line.StartsWith("// ", StringComparison.Ordinal)) return line.Substring(3);
                if (line.StartsWith("//", StringComparison.Ordinal)) return line.Substring(2);
                if (line.StartsWith("# ", StringComparison.Ordinal)) return line.Substring(2);
                if (line.StartsWith("#", StringComparison.Ordinal)) return line.Substring(1);
                return line;
            });
        }

        private void transformSelectedLines(Func<string, string> lineTransform)
        {
            string text = ta.Text ?? "";
            if (text.Length == 0) return;
            int selStart = ta.SelectionStart;
            int selEnd = selStart + ta.SelectionLength;
            int lineStart = text.LastIndexOf('\n', Math.Max(0, selStart - 1)) + 1;
            int lineEnd = text.IndexOf('\n', Math.Min(text.Length, selEnd));
            if (lineEnd < 0) lineEnd = text.Length;

            string block = text.Substring(lineStart, lineEnd - lineStart);
            string[] lines = block.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
                lines[i] = lineTransform(lines[i]);
            string updatedBlock = string.Join(Environment.NewLine, lines);
            ta.Text = text.Substring(0, lineStart) + updatedBlock + text.Substring(lineEnd);
            ta.Select(lineStart, updatedBlock.Length);
        }

        public void zapGremlins()
        {
            string text = ta.Text ?? "";
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\t' || c == '\n' || c == '\r' || (c >= 32 && c != 127))
                    sb.Append(c);
            }
            ta.Text = sb.ToString();
        }

        public void fixLineEndings()
        {
            string text = ta.Text ?? "";
            ta.Text = text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", Environment.NewLine);
        }

        public void updateClassName(string oldName, string newName)
        {
            if (string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName))
                return;
            string oldClass = Path.GetFileNameWithoutExtension(oldName);
            string newClass = Path.GetFileNameWithoutExtension(newName);
            if (!string.IsNullOrEmpty(oldClass) && !string.IsNullOrEmpty(newClass))
                ta.Text = Regex.Replace(ta.Text ?? "", @"\bclass\s+" + Regex.Escape(oldClass) + @"\b", "class " + newClass);
        }

        public void copyToImageInfo()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            imp.setProperty("Info", ta.Text);
        }

        public string? evaluateLine()
        {
            string text = ta.Text ?? "";
            if (text.Length == 0) return null;
            if (ta.SelectionLength > 0)
            {
                string selected = ta.SelectedText.Trim();
                return selected.Length == 0 ? null : IJ.runMacro(selected);
            }
            int pos = ta.SelectionStart;
            int lineStart = pos > 0 ? text.LastIndexOf('\n', pos - 1) + 1 : 0;
            int lineEnd = text.IndexOf('\n', pos);
            if (lineEnd < 0) lineEnd = text.Length;
            ta.SelectionStart = lineStart;
            ta.SelectionLength = Math.Max(0, lineEnd - lineStart);
            string line = text.Substring(lineStart, lineEnd - lineStart).Trim();
            if (line.Length == 0) return null;
            return IJ.runMacro(line);
        }

        public string? runMacro(bool debug = false)
        {
            if (!string.IsNullOrEmpty(rejectMacrosMsg))
            {
                IJ.error(rejectMacrosMsg);
                return null;
            }
            currentMacroEditor = this;
            string code = doInclude(ta.Text);
            if (debug)
            {
                debugMode = Debugger.STEP;
                var interp = new Interpreter();
                interp.setDebugger(this);
                interp.run(code);
                return null;
            }
            return new Macro_Runner().runMacro(code, null);
        }

        public void abortMacro()
        {
            debugMode = Debugger.NOT_DEBUGGING;
            Interpreter.abort();
        }

        public int installMacros()
        {
            macroInstaller ??= new MacroInstaller();
            return macroInstaller.install(doInclude(ta.Text));
        }

        public void setDebugMode(int mode) => debugMode = mode;
        public int getDebugMode() => debugMode;
        public int getDebugLine() => debugLine;

        public int debug(Interpreter interp, int mode)
        {
            debugMode = mode;
            if (interp != null)
            {
                debugLine = interp.getLineNumber();
                if (debugLine > 0)
                    gotoLine(debugLine);
            }
            return debugMode;
        }

        public void showLogWindow()
        {
            IJ.log(ta.Text ?? "");
        }

        public override void close()
        {
            if (instance == this) instance = null;
            if (currentMacroEditor == this) currentMacroEditor = null;
            base.close();
        }

        public static string getJSPrefix(string arg)
        {
            if (arg == null) arg = "";
            return JavaScriptIncludes + "function dummy() {}\n";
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
