using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Plugin.Frame;
using ImageK.Plugin.Tool;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Plugin
{
    /// <summary>
    /// Installs macro sets into Plugins/Macros and Toolbar macro tool slots.
    /// </summary>
    public class MacroInstaller : PlugIn
    {
        public const int MAX_SIZE = 28000, MAX_MACROS = 100;
        public const char commandPrefix = '^';
        private const string commandPrefixS = "^";
        private const int MACROS_MENU_COMMANDS = 7;

        private readonly List<string> macroNames = new();
        private readonly List<int> macroStarts = new();
        private int nMacros;
        private Macros.Program? pgm;
        private int nShortcuts;
        private int toolCount;
        private string? text;
        private string? anonymousName;
        private ToolStripMenuItem? macrosMenu;
        private bool menuReset;
        private int autoRunCount, autoRunAndHideCount;
        private bool openingStartupMacrosInEditor;
        private bool installTools = true;

        private static string? defaultDir, fileName;
        private static MacroInstaller? instance;
        private Thread? macroToolThread;

        private static Macros.Program? autoRunPgm;
        private static int autoRunAddress;
        private static string? autoRunName;
        private bool autoRunOnCurrentThread;

        public void run(string path)
        {
            if (string.IsNullOrEmpty(path))
                path = showDialog() ?? "";
            if (string.IsNullOrEmpty(path))
                return;
            openingStartupMacrosInEditor = path.Contains("StartupMacros", StringComparison.Ordinal);
            string? macroText = open(path);
            if (macroText != null)
            {
                string? extra = Interpreter.getAdditionalFunctions();
                if (extra != null)
                    macroText += (macroText.EndsWith("\n", StringComparison.Ordinal) || extra.StartsWith("\n", StringComparison.Ordinal))
                        ? extra : "\n" + extra;
                install(macroText);
            }
        }

        private void install()
        {
            macroNames.Clear();
            macroStarts.Clear();
            if (text != null)
            {
                Tokenizer tok = new Tokenizer();
                pgm = tok.tokenize(text);
            }
            if (pgm == null) return;

            int[] code = pgm.getCode();
            Symbol[] symbolTable = pgm.getSymbolTable();
            int count = 0;
            nShortcuts = 0;
            toolCount = 0;
            bool isPluginsMacrosMenu = macrosMenu != null && macrosMenu == Menus.getMacrosMenu();
            menuReset = false;

            if (pgm.hasVars && pgm.macroCount > 0 && pgm.getGlobals() == null)
                new Interpreter().saveGlobals(pgm);

            var tools = new List<string>();
            for (int i = 0; i < code.Length; i++)
            {
                int tok = code[i] & TOK_MASK;
                if (tok == MACRO && i + 1 < code.Length)
                {
                    int nextToken = code[i + 1] & TOK_MASK;
                    if (nextToken == STRING_CONSTANT)
                    {
                        int address = code[i + 1] >> TOK_SHIFT;
                        string name = symbolTable[address].str ?? "";
                        bool isTool = name.Contains('-') && (name.Contains("Tool") || name.Contains("tool"));
                        if (!isTool && !name.Contains("Tool Options"))
                            count++;
                        macroNames.Add(name);
                        macroStarts.Add(i + 2);
                        if (isTool)
                        {
                            tools.Add(name);
                            toolCount++;
                        }
                        else if (name.StartsWith("AutoRun", StringComparison.Ordinal))
                        {
                            if (autoRunCount == 0 && !openingStartupMacrosInEditor && !IJ.isMacro())
                            {
                                int codeAddress = macroStarts[^1];
                                if (autoRunOnCurrentThread)
                                {
                                    autoRunPgm = pgm;
                                    autoRunAddress = codeAddress;
                                    autoRunName = name;
                                }
                                else
                                {
                                    new MacroRunner(pgm, codeAddress, name, (string?)null);
                                }
                                if (name == "AutoRunAndHide")
                                    autoRunAndHideCount++;
                            }
                            autoRunCount++;
                            count--;
                        }
                        else if (!name.EndsWith("Tool Selected", StringComparison.Ordinal))
                        {
                            if (macrosMenu != null)
                            {
                                addShortcut(name);
                                resetMenu(isPluginsMacrosMenu);
                                var item = new ToolStripMenuItem(name);
                                item.Click += (_, _) => runMacro(name);
                                macrosMenu.DropDownItems.Add(item);
                            }
                        }
                    }
                }
                else if (tok == EOF)
                {
                    break;
                }
            }

            nMacros = count;
            if (toolCount > 0 && installTools)
            {
                ToolBar? tb = ToolBar.getInstance();
                if (tb != null)
                {
                    if (toolCount == 1)
                        tb.addMacroTool(tools[0], this);
                    else
                    {
                        for (int i = 0; i < tools.Count; i++)
                            tb.addMacroTool(tools[i], this, i);
                    }
                }
                installTools = false;
            }

            if (nMacros > 0 || macroNames.Count > 0)
                instance = this;
        }

        private void resetMenu(bool isPluginsMacrosMenu)
        {
            if (menuReset || macrosMenu == null)
                return;
            int itemCount = macrosMenu.DropDownItems.Count;
            int baseCount = isPluginsMacrosMenu ? MACROS_MENU_COMMANDS : Editor.MACROS_MENU_ITEMS;
            for (int i = itemCount - 1; i >= baseCount; i--)
                macrosMenu.DropDownItems.RemoveAt(i);
            menuReset = true;
        }

        public int install(string? macroText)
        {
            if (macroText == null && pgm == null)
                return 0;
            text = macroText;
            macrosMenu = Menus.getMacrosMenu();
            install();
            return nShortcuts;
        }

        public int install(string? macroText, ToolStripMenuItem? menu)
        {
            text = macroText;
            macrosMenu = menu;
            install();
            return nShortcuts;
        }

        public void installFile(string path)
        {
            string? content = open(path);
            if (content == null) return;
            install(content);
        }

        public void installTool(string path)
        {
            string? content = open(path);
            if (content != null)
                installSingleTool(content);
        }

        public void installLibrary(string path)
        {
            string? content = open(path);
            if (content != null)
                Interpreter.setAdditionalFunctions(content);
        }

        public void installSingleTool(string macroText)
        {
            text = macroText;
            macrosMenu = null;
            install();
        }

        private void addShortcut(string name)
        {
            int index1 = name.IndexOf('[');
            if (index1 == -1) return;
            int index2 = name.LastIndexOf(']');
            if (index2 <= index1 + 1) return;
            string shortcut = name.Substring(index1 + 1, index2 - index1 - 1);
            if (shortcut.Length > 1) shortcut = shortcut.ToUpperInvariant();
            int code = Menus.convertShortcutToCode(shortcut);
            if (code == 0) return;
            var macroShortcuts = Menus.getMacroShortcuts();
            macroShortcuts[(Keys)code] = commandPrefix + name;
            nShortcuts++;
        }

        private static string? showDialog()
        {
            defaultDir ??= Menus.getMacrosPath();
            OpenDialog od = new OpenDialog("Install Macros", defaultDir ?? "");
            string? name = od.GetFileName();
            if (name == null) return null;
            string? dir = od.GetDirectory();
            if (!(name.EndsWith(".txt", StringComparison.Ordinal) || name.EndsWith(".ijm", StringComparison.Ordinal)))
            {
                IJ.showMessage("Macro Installer", "File name must end with \".txt\" or \".ijm\" .");
                return null;
            }
            fileName = name;
            defaultDir = dir;
            return dir + name;
        }

        private static string? open(string? path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                return File.ReadAllText(path);
            }
            catch (Exception e)
            {
                IJ.error(e.Message);
                return null;
            }
        }

        public bool runMacroTool(string name)
        {
            if (pgm == null) return false;
            for (int i = 0; i < macroNames.Count; i++)
            {
                if (macroNames[i].StartsWith(name, StringComparison.Ordinal))
                {
                    if (macroToolThread != null && macroToolThread.IsAlive && (macroToolThread.Name?.Contains(name, StringComparison.Ordinal) ?? false))
                        return false;
                    MacroRunner mw = new MacroRunner(pgm, macroStarts[i], name, (string?)null);
                    macroToolThread = mw.getThread();
                    return true;
                }
            }
            return false;
        }

        public bool runMenuTool(string name, string command)
        {
            if (pgm == null) return false;
            for (int i = 0; i < macroNames.Count; i++)
            {
                if (macroNames[i].StartsWith(name, StringComparison.Ordinal))
                {
                    Recorder.recordInMacros = true;
                    new MacroRunner(pgm, macroStarts[i], name, command);
                    return true;
                }
            }
            return false;
        }

        public static bool runMacroCommand(string name)
        {
            if (instance == null || instance.pgm == null)
                return false;
            if (name.StartsWith(commandPrefixS, StringComparison.Ordinal))
                name = name.Substring(1);
            for (int i = 0; i < instance.macroNames.Count; i++)
            {
                if (name == instance.macroNames[i])
                {
                    new MacroRunner().run(instance.pgm, instance.macroStarts[i], name);
                    return true;
                }
            }
            return false;
        }

        public static bool isMacroCommand(string name)
        {
            if (instance == null) return false;
            if (name.StartsWith(commandPrefixS, StringComparison.Ordinal))
                name = name.Substring(1);
            return instance.macroNames.Contains(name);
        }

        public void runMacro(string name)
        {
            runMacro(name, null);
        }

        public void runMacro(string name, Editor? editor)
        {
            if (pgm == null) return;
            if (anonymousName != null && name == anonymousName)
            {
                new MacroRunner().run(pgm, 0, anonymousName);
                return;
            }
            for (int i = 0; i < macroNames.Count; i++)
            {
                if (name == macroNames[i])
                {
                    Interpreter.abort();
                    if (editor == null)
                        new MacroRunner().run(pgm, macroStarts[i], name);
                    else
                        new MacroRunner(pgm, macroStarts[i], name, editor);
                    return;
                }
            }
        }

        public int getMacroCount() => macroNames.Count;
        public string[] getMacroNames() => macroNames.ToArray();
        public Macros.Program? getProgram() => pgm;
        public bool isAutoRunAndHide() => autoRunAndHideCount > 0;
        public static MacroInstaller? getInstance() => instance;

        public void installStartupMacros(string path)
        {
            autoRunOnCurrentThread = true;
            installFile(path);
            autoRunOnCurrentThread = false;
        }

        public static void autoRun()
        {
            if (autoRunPgm != null)
                new MacroRunner().run(autoRunPgm, autoRunAddress, autoRunName ?? "AutoRun");
            autoRunPgm = null;
        }

        public override string ToString()
        {
            return "MacroInstaller[size=" + macroNames.Count + (macroNames.Count > 0 ? "," + macroNames[0] : "") + "]";
        }
    }
}
