using System;
using System.IO;
using System.Text;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;

namespace ImageK.Measure
{
    /// <summary>Implements the Apply Macro command in ResultsTables.</summary>
    public class ResultsTableMacros
    {
        private const string NAME = "TableMacro.ijm";
        private const string defaultMacro = "Sin=sin(row*0.1);\nCos=cos(row*0.1);\nSqr=Sin*Sin+Cos*Cos;";
        private ResultsTable? rt;
        private ResultsTable? rtBackup;
        private string? title;

        public ResultsTableMacros(ResultsTable? rt)
        {
            this.rt = rt ?? Analyzer.getResultsTable();
            title = this.rt?.getTitle();
            if (this.rt == null || this.rt.size() == 0)
            {
                IJ.error("Results Table required");
                return;
            }
            if (IJ.GetInstance() != null)
            {
                rtBackup = (ResultsTable)this.rt.clone();
                showDialog();
            }
        }

        public static bool apply(ResultsTable? rt, string macro)
        {
            if (rt == null || string.IsNullOrWhiteSpace(macro))
                return false;
            return rt.applyMacro(macro);
        }

        private void showDialog()
        {
            if (rt == null) return;
            string dialogTitle = "Apply Macro to " + (title != null ? "\"" + title + "\"" : "Table");
            GenericDialog gd = new GenericDialog(dialogTitle);
            gd.addTextAreas(getMacro(), null, 12, 48);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                if (rtBackup != null) rt = rtBackup;
                return;
            }
            string code = gd.getTextArea1()?.Text ?? "";
            rt.applyMacro(code);
            if (!string.IsNullOrEmpty(title))
                rt.show(title);
            string macrosDir = IJ.getDir("macros") ?? "";
            if (!string.IsNullOrEmpty(macrosDir))
                IJ.saveString(code, Path.Combine(macrosDir, NAME));
        }

        private static string getMacro()
        {
            string macrosDir = IJ.getDir("macros") ?? "";
            if (string.IsNullOrEmpty(macrosDir))
                return defaultMacro;
            string? macro = IJ.openAsString(Path.Combine(macrosDir, NAME));
            if (string.IsNullOrEmpty(macro) || macro.StartsWith("Error:", StringComparison.Ordinal))
                return defaultMacro;
            return macro.Replace("rowNumber", "row").Replace("rowIndex", "row");
        }
    }
}
