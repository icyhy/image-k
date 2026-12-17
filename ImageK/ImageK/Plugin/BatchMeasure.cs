using System;
using System.IO;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Process/Batch/Measure command,
        which measures all the images in a user-specified folder. */
    public class BatchMeasure : PlugIn
    {
        public void run(string arg)
        {
            string dir = IJ.getDirectory("Choose a Folder");
            if (dir == null) return;
            if (!Directory.Exists(dir)) return;
            string[] entries = Directory.GetFileSystemEntries(dir);
            if (entries == null) return;
            string[] list = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
                list[i] = Path.GetFileName(entries[i]);
            StringSorter.sort(list);
            Analyzer.setMeasurement(Measurements.LABELS, true);
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].StartsWith(".")) continue;
                string path = Path.Combine(dir, list[i]);
                if (Directory.Exists(path)) continue;
                IJ.showProgress(i + 1, list.Length);
                IJ.redirectErrorMessages(true);
                ImagePlus imp = !path.EndsWith("/") && !path.EndsWith("\\") ? IJ.openImage(path) : null;
                IJ.redirectErrorMessages(false);
                if (imp != null)
                {
                    IJ.run(imp, "Measure", "");
                    imp.close();
                }
                else
                {
                    IJ.log("IJ.openImage() returned null: " + path);
                }
            }
        }
    }
}
