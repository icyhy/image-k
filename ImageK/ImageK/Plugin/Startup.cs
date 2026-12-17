using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Macros;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Startup command. */
    public class Startup : PlugIn
    {
        private const string NAME = "RunAtStartup.ijm";
        private GenericDialog gd;
        private static readonly string[] code = {
            "[Select from list]",
            "Black background",
            "Set default directory",
            "Debug mode",
            "10-bit (0-1023) range",
            "12-bit (0-4095) range",
            "Splash Screen",
            "Bolder selections",
            "Add to overlay",
            "Flip FITS images",
            "Calibrate conversions"
        };
        private string macro = "";

        public void run(string arg)
        {
            macro = getStartupMacro() ?? "";
            string macro2 = macro;
            if (!showDialog())
                return;
            if (!string.Equals(macro ?? "", macro2 ?? "", StringComparison.Ordinal))
            {
                if (!runMacro(macro ?? ""))
                    return;
                saveStartupMacro(macro ?? "");
            }
        }

        public string getStartupMacro()
        {
            string macrosDir = IJ.getDirectory("macros");
            if (string.IsNullOrEmpty(macrosDir))
                return null;
            string path = Path.Combine(macrosDir, NAME);
            if (!File.Exists(path))
                return null;
            string m = IJ.openAsString(path);
            if (m == null || m.StartsWith("Error:"))
                return null;
            return m;
        }

        private void saveStartupMacro(string m)
        {
            string macrosDir = IJ.getDirectory("macros");
            if (string.IsNullOrEmpty(macrosDir) || !Directory.Exists(macrosDir))
                return;
            IJ.saveString(m, Path.Combine(macrosDir, NAME));
        }

        private bool showDialog()
        {
            string macroOptions = Macro.GetOptions();
            gd = new GenericDialog("Startup Macro");
            string text = "Macro code contained in this text area\nexecutes when ImageJ starts up.";
            Font font = new Font("SansSerif", 14f, FontStyle.Regular);
            gd.setInsets(5, 15, 0);
            gd.addMessage(text, font);
            gd.setInsets(5, 10, 0);
            gd.addTextAreas(macro ?? "", null, 15, 50);
            gd.addChoice("Add code:", code, code[0]);
            ArrayList choices = gd.getChoices();
            if (choices != null && choices.Count > 0 && choices[0] is ComboBox choice)
                choice.SelectedIndexChanged += onChoiceChanged;
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            macro = gd.getNextText();
            if (macroOptions != null)
            {
                string codeOpt = Macro.getValue(macroOptions, "code", null);
                if (codeOpt != null)
                    macro = codeOpt;
            }
            return true;
        }

        private bool runMacro(string m)
        {
            Interpreter interp = new Interpreter();
            interp.run(m, null);
            return !interp.wasError;
        }

        private void onChoiceChanged(object? sender, EventArgs e)
        {
            if (sender is not ComboBox choice || choice.SelectedItem == null)
                return;
            string item = choice.SelectedItem.ToString();
            string statement = null;
            if (item.Equals(code[1]))
                statement = "setOption(\"BlackBackground\", true);\n";
            else if (item.Equals(code[2]))
                statement = "File.setDefaultDir(getDir(\"downloads\"));\n";
            else if (item.Equals(code[3]))
                statement = "setOption(\"DebugMode\", true);\n";
            else if (item.Equals(code[4]))
                statement = "call(\"ij.ImagePlus.setDefault16bitRange\", 10);\n";
            else if (item.Equals(code[5]))
                statement = "call(\"ij.ImagePlus.setDefault16bitRange\", 12);\n";
            else if (item.Equals(code[6]))
                statement = "run(\"About ImageJ...\");\nwait(3000);\nclose(\"About ImageJ\");\n";
            else if (item.Equals(code[7]))
                statement = "Roi.setDefaultStrokeWidth(2);\n";
            else if (item.Equals(code[8]))
                statement = "setOption(\"Add to overlay\", true);\n";
            else if (item.Equals(code[9]))
                statement = "setOption(\"FlipFitsImages\", false);\n";
            else if (item.Equals(code[10]))
                statement = "setOption(\"CalibrateConversions\", true);\n";
            if (statement != null && gd.getTextArea1() != null)
            {
                TextBox ta = gd.getTextArea1();
                int pos = ta.SelectionStart;
                ta.Text = ta.Text.Insert(pos, statement);
                ta.SelectionStart = pos + statement.Length;
            }
        }
    }
}
