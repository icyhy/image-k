using System;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Plugin.Frame;
using ImageK.Text;

namespace ImageK.Plugin
{
    /** This class creates a new macro, script, table, text window, or plugin source file. */
    public class NewPlugin : PlugIn
    {
        public const int MACRO = 0, JAVASCRIPT = 1, PLUGIN = 2, PLUGIN_FILTER = 3, PLUGIN_FRAME = 4,
            TEXT_FILE = 5, TABLE = 6, MACRO_TOOL = 7, PLUGIN_TOOL = 8, TEMPLATE = 9;

        private static int rows = 24;
        private static int columns = 80;
        private static int tableWidth = 350;
        private static int tableHeight = 250;

        private int type = MACRO;
        private string name = "Macro.ijm";
        private bool monospaced;
        private bool menuBar = true;
        private Editor? ed;

        public void run(string arg)
        {
            arg ??= "";
            type = -1;
            if (arg.StartsWith("text", StringComparison.Ordinal) || arg.Length == 0)
            {
                type = TEXT_FILE;
                name = IJ.altKeyDown() ? "Untitled.ijm" : "Untitled.txt";
            }
            else if (arg == "macro")
            {
                type = MACRO;
                name = "Macro.ijm";
            }
            else if (arg == "macro-tool")
            {
                type = TEMPLATE;
                name = "Circle_Tool.txt";
            }
            else if (arg == "javascript")
            {
                type = JAVASCRIPT;
                name = "Script.js";
            }
            else if (arg == "plugin")
            {
                type = TEMPLATE;
                name = "My_Plugin.src";
            }
            else if (arg == "frame")
            {
                type = TEMPLATE;
                name = "Plugin_Frame.src";
            }
            else if (arg == "plugin-tool")
            {
                type = TEMPLATE;
                name = "Prototype_Tool.src";
            }
            else if (arg == "filter")
            {
                type = TEMPLATE;
                name = "Filter_Plugin.src";
            }
            else if (arg == "table")
            {
                string options = Macro.GetOptions();
                if (IJ.isMacro() && options != null && options.Contains("[Text File]", StringComparison.Ordinal))
                {
                    type = TEXT_FILE;
                    name = "Untitled.txt";
                    arg = "text+dialog";
                }
                else
                {
                    type = TABLE;
                    name = "Table";
                }
            }

            menuBar = true;
            if (arg == "text+dialog" || type == TABLE)
            {
                if (!showDialog())
                    return;
            }

            if (type == -1)
                createPlugin("Converted_Macro.java", PLUGIN, arg);
            else if (type == TEMPLATE || type == MACRO || type == TEXT_FILE || type == JAVASCRIPT)
            {
                if (type == TEXT_FILE && name == "Macro")
                    name = "Untitled.txt";
                createMacro(name);
            }
            else if (type == TABLE)
                createTable();
            else
                createPlugin(name, type, arg);
        }

        public void createMacro(string name)
        {
            int options = (monospaced ? Editor.MONOSPACED : 0) + (menuBar ? Editor.MENU_BAR : 0);
            if (name.EndsWith(".ijm", StringComparison.Ordinal) || name.EndsWith(".js", StringComparison.Ordinal))
                options |= Editor.RUN_BAR;
            if (name.EndsWith(".ijm", StringComparison.Ordinal))
                options |= Editor.INSTALL_BUTTON;

            string text = type == TEMPLATE ? getTemplateSource(name) : "";
            ed = new Editor(rows, columns, 0, options);

            if (name.EndsWith(".src", StringComparison.Ordinal))
                name = name.Substring(0, name.Length - 4) + ".java";

            if (type == MACRO && !name.EndsWith(".ijm", StringComparison.Ordinal))
                name = SaveDialog.setExtension(name, ".ijm");
            else if (type == JAVASCRIPT && !name.EndsWith(".js", StringComparison.Ordinal))
            {
                if (name == "Macro") name = "script";
                name = SaveDialog.setExtension(name, ".js");
            }

            if (text != null)
                ed.create(name, text);
        }

        private static string getTemplateSource(string templateName)
        {
            return templateName switch
            {
                "My_Plugin.src" =>
                    "import ij.*;\nimport ij.process.*;\nimport ij.gui.*;\nimport java.awt.*;\nimport ij.plugin.*;\n\n" +
                    "public class My_Plugin implements PlugIn {\n\n\tpublic void run(String arg) {\n\t\tIJ.showMessage(\"My_Plugin\", \"Hello world!\");\n\t}\n\n}\n",
                "Filter_Plugin.src" =>
                    "import ij.*;\nimport ij.process.*;\nimport ij.gui.*;\nimport java.awt.*;\nimport ij.plugin.filter.*;\n\n" +
                    "public class Filter_Plugin implements PlugInFilter {\n\tImagePlus imp;\n\n\tpublic int setup(String arg, ImagePlus imp) {\n\t\tthis.imp = imp;\n\t\treturn DOES_ALL;\n\t}\n\n\tpublic void run(ImageProcessor ip) {\n\t\tip.invert();\n\t}\n\n}\n",
                "Plugin_Frame.src" =>
                    "import ij.*;\nimport ij.plugin.frame.*;\n\n" +
                    "public class Plugin_Frame extends PlugInFrame {\n\n\tpublic Plugin_Frame() {\n\t\tsuper(\"Plugin_Frame\");\n\t}\n\n}\n",
                "Prototype_Tool.src" =>
                    "import ij.*;\nimport ij.plugin.tool.PlugInTool;\n\n" +
                    "public class Prototype_Tool extends PlugInTool {\n\n\tpublic void run(String arg) {\n\t}\n\n}\n",
                "Circle_Tool.txt" =>
                    "macro \"Circle Tool - C00cO11cc\" {\n\tgetCursorLoc(x, y, z, flags);\n\tmakeOval(x-10, y-10, 20, 20);\n}\n",
                _ => ""
            };
        }

        private void createTable()
        {
            new TextWindow(name, "", tableWidth, tableHeight);
        }

        public void createPlugin(string name, int type, string methods)
        {
            ed = IJ.runPlugIn("ImageK.Plugin.Frame.Editor", "") as Editor ?? new Editor();
            string pluginName = name;
            if (!(pluginName.EndsWith(".java", StringComparison.OrdinalIgnoreCase)))
                pluginName = SaveDialog.setExtension(pluginName, ".java");
            string className = pluginName.Substring(0, pluginName.Length - 5);

            string text =
                "import ij.*;\n" +
                "import ij.process.*;\n" +
                "import ij.gui.*;\n" +
                "import java.awt.*;\n" +
                "import ij.plugin.*;\n\n" +
                "public class " + className + " implements PlugIn {\n\n" +
                "\tpublic void run(String arg) {\n" +
                methods +
                "\t}\n\n" +
                "}\n";
            text = text.Replace("\t", "    ");
            ed.create(pluginName, text);
        }

        public bool showDialog()
        {
            string title;
            string widthUnit, heightUnit;
            int width, height;
            if (type == TABLE)
            {
                title = "New Table";
                name = "Table";
                width = tableWidth;
                height = tableHeight;
                widthUnit = "pixels";
                heightUnit = "pixels";
            }
            else
            {
                title = "New Text Window";
                name = "Untitled";
                width = columns;
                height = rows;
                widthUnit = "characters";
                heightUnit = "lines";
            }

            var gd = new GenericDialog(title);
            gd.addStringField("Name:", name, 16);
            gd.addMessage("");
            gd.addNumericField("Width:", width, 0, 3, widthUnit);
            gd.addNumericField("Height:", height, 0, 3, heightUnit);
            if (type != TABLE)
            {
                gd.setInsets(5, 30, 0);
                gd.addCheckbox("Menu Bar", true);
                gd.setInsets(0, 30, 0);
                gd.addCheckbox("Monospaced Font", monospaced);
            }

            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            name = gd.getNextString();
            width = (int)gd.getNextNumber();
            height = (int)gd.getNextNumber();
            if (width < 1) width = 1;
            if (height < 1) height = 1;
            if (type != TABLE)
            {
                menuBar = gd.getNextBoolean();
                monospaced = gd.getNextBoolean();
                columns = width;
                rows = height;
                if (rows > 100) rows = 100;
                if (columns > 200) columns = 200;
            }
            else
            {
                tableWidth = width;
                tableHeight = height;
                if (tableWidth < 128) tableWidth = 128;
                if (tableHeight < 75) tableHeight = 75;
            }
            return true;
        }

        /** Returns the Editor the newly created macro or plugin was opened in. */
        public Editor? getEditor() => ed;
    }
}
