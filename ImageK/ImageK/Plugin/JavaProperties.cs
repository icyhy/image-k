using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using ImageK.Text;

namespace ImageK.Plugin
{
    /** Displays runtime environment, OS, ImageJ and directory properties
        in a TextWindow. */
    public class JavaProperties : PlugIn
    {
        public void run(string arg)
        {
            string text = getPropertiesText();
            if (string.Equals(arg, "log", StringComparison.OrdinalIgnoreCase))
                IJ.log(text);
            new TextWindow("Properties", "", text, 450, 500);
        }

        public string getPropertiesText()
        {
            var sb = new StringBuilder();
            void Add(string name, object? value)
            {
                sb.Append("  ").Append(name).Append(": ").AppendLine(value?.ToString() ?? "null");
            }

            sb.AppendLine("Properties {");
            Add(".NET Version", Environment.Version);
            Add("Framework", RuntimeInformation.FrameworkDescription);
            Add("OS Description", RuntimeInformation.OSDescription);
            Add("OS Version", Environment.OSVersion);
            Add("OS Architecture", RuntimeInformation.OSArchitecture);
            Add("64-bit", IJ.is64Bit());
            Add("Processors", Environment.ProcessorCount);
            Add("IJ.getVersion()", IJ.getVersion());
            Add("IJ.getFullVersion()", IJ.getFullVersion());
            Add("IJ.freeMemory()", IJ.freeMemory());
            Add("IJ.currentMemory()", IJ.currentMemory());
            Add("IJ.maxMemory()", IJ.maxMemory());
            Add("IJ.getDir(\"imagej\")", SafeGetDir("imagej"));
            Add("IJ.getDir(\"plugins\")", SafeGetDir("plugins"));
            Add("IJ.getDir(\"macros\")", SafeGetDir("macros"));
            Add("IJ.getDir(\"luts\")", SafeGetDir("luts"));
            Add("IJ.getDir(\"current\")", SafeGetDir("current"));
            Add("IJ.getDir(\"temp\")", SafeGetDir("temp"));
            Add("IJ.getDir(\"home\")", SafeGetDir("home"));
            Add("Prefs.getPrefsDir()", Prefs.getPrefsDir());
            Add("Prefs.getCustomPropsPath()", Prefs.getCustomPropsPath());
            Add("Prefs.getCustomPrefsPath()", Prefs.getCustomPrefsPath());
            Add("Prefs.getImagesURL()", Prefs.getImagesURL());
            Add("Prefs.getThreads()", Prefs.getThreads());
            Add("Prefs.getGuiScale()", Prefs.getGuiScale());
            Add("Menus.getPlugInsPath()", Menus.getPlugInsPath());
            Add("Menus.getMacrosPath()", Menus.getMacrosPath());

            try
            {
                Screen[] screens = Screen.AllScreens;
                Add("Screens", screens.Length);
                for (int i = 0; i < screens.Length; i++)
                {
                    Screen s = screens[i];
                    Add($"Screen[{i}]", $"{s.Bounds} Primary={s.Primary} WorkingArea={s.WorkingArea}");
                }
            }
            catch (Exception e)
            {
                Add("Screens", e.Message);
            }

            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string? SafeGetDir(string key)
        {
            try
            {
                return IJ.getDir(key);
            }
            catch (Exception e)
            {
                return "<error: " + e.Message + ">";
            }
        }
    }
}
