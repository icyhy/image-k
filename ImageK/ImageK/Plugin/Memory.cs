using System;
using System.IO;
using System.Text;
using ImageK.Gui;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Memory command. */
    public class Memory : PlugIn
    {
        private string s;
        private int index1, index2;
        private string cfgPath;
        private bool fileMissing;

        public void run(string arg)
        {
            changeMemoryAllocation();
        }

        private void changeMemoryAllocation()
        {
            IJ.maxMemory(); // forces IJ to cache old limit
            int max = (int)(getMemorySetting() / 1048576L);
            bool unableToSet = max == 0;
            if (max == 0) max = (int)(maxMemory() / 1048576L);
            string title = "Memory " + (IJ.is64Bit() ? "(64-bit)" : "(32-bit)");
            GenericDialog gd = new GenericDialog(title);
            gd.addNumericField("Maximum memory:", max, 0, 6, "MB");
            gd.addNumericField("Parallel threads:", Prefs.getThreads(), 0, 6, "");
            gd.setInsets(12, 0, 0);
            gd.addCheckbox("Keep multiple undo buffers", Prefs.keepUndoBuffers);
            gd.setInsets(12, 0, 0);
            gd.addCheckbox("Run garbage collector on status bar click", !Prefs.noClickToGC);
            gd.addHelp(IJ.URL + "/docs/menus/edit.html#memory");
            gd.showDialog();
            if (gd.wasCanceled()) return;
            int max2 = (int)gd.getNextNumber();
            Prefs.setThreads((int)gd.getNextNumber());
            Prefs.keepUndoBuffers = gd.getNextBoolean();
            Prefs.noClickToGC = !gd.getNextBoolean();
            if (gd.invalidNumber())
            {
                IJ.showMessage("Memory", "The number entered was invalid.");
                return;
            }
            if (unableToSet && max2 != max)
            {
                if (!IJ.isMacro() && IJ.GetInstance() != null)
                    showError();
                return;
            }
            if (IJ.isMacintosh() && max2 < 256)
                max2 = 256;
            else if (max2 < 32)
                max2 = 32;
            if (max2 == max) return;
            int limit = IJ.IsWindows() ? 1600 : 1700;
            if (max2 >= limit && !IJ.is64Bit() && !IJ.isMacro() && IJ.GetInstance() != null)
            {
                if (!IJ.showMessageWithCancel(title,
                    "Note: setting the memory limit to a value\n"
                    + "greater than " + limit + "MB on a 32-bit system\n"
                    + "may cause ImageJ to fail to start."))
                    return;
            }
            try
            {
                string s2 = s.Substring(index2);
                if (s2.StartsWith("g"))
                    s2 = "m" + s2.Substring(1);
                string s3 = s.Substring(0, index1) + max2 + s2;
                File.WriteAllText(cfgPath, s3, Encoding.Latin1);
            }
            catch (IOException e)
            {
                string error = string.IsNullOrEmpty(e.Message) ? e.ToString() : e.Message;
                string name = IJ.isMacintosh() ? "Info.plist" : "ImageJ.cfg";
                string msg = "Unable to update the file \"" + name + "\".\n \n\"" + error + "\"";
                IJ.showMessage("Memory", msg);
                return;
            }
            if (!IJ.isMacro() && IJ.GetInstance() != null)
            {
                string hint = (IJ.IsWindows() && max2 > 640 && max2 > max)
                    ? "\nDelete the \"ImageJ.cfg\" file, located in the ImageJ folder,\nif ImageJ fails to start."
                    : "";
                IJ.showMessage("Memory", "The new " + max2 + "MB limit will take effect after ImageJ is restarted." + hint);
            }
        }

        public long getMemorySetting()
        {
            return getMemorySetting("ImageJ.cfg");
        }

        private void showError()
        {
            int max = (int)(maxMemory() / 1048576L);
            string msg =
                "ImageJ is unable to change the memory limit. For \n"
                + "more information, refer to the installation notes at\n \n"
                + "    " + IJ.URL + "/docs/install/\n"
                + " \n";
            if (fileMissing)
            {
                if (IJ.isMacintosh())
                    msg += "The ImageJ application (ImageJ.app) was not found.\n \n";
                else if (IJ.IsWindows())
                    msg += "ImageJ.cfg not found.\n \n";
                fileMissing = false;
            }
            if (max > 0)
                msg += "Current limit: " + max + "MB";
            IJ.showMessage("Memory", msg);
        }

        internal long getMemorySetting(string file)
        {
            string path = Path.IsPathRooted(file) ? file : Path.Combine(Prefs.getImageJDir(), file);
            if (IJ.debugMode) IJ.log("getMemorySetting: " + path);
            cfgPath = path;
            if (!File.Exists(path))
            {
                fileMissing = true;
                return 0L;
            }
            long max = 0L;
            try
            {
                byte[] buffer = File.ReadAllBytes(path);
                s = Encoding.Latin1.GetString(buffer);
                index1 = s.IndexOf("-mx", StringComparison.Ordinal);
                if (index1 == -1) index1 = s.IndexOf("-Xmx", StringComparison.Ordinal);
                if (index1 == -1) return 0L;
                index1 += (s[index1 + 1] == 'X') ? 4 : 3;
                index2 = index1;
                while (index2 < s.Length && char.IsDigit(s[index2]))
                    index2++;
                string s2 = s.Substring(index1, index2 - index1);
                max = (long)Tools.parseDouble(s2, 0.0) * 1024L * 1024L;
                if (index2 < s.Length && s[index2] == 'g')
                    max *= 1024L;
            }
            catch (Exception e)
            {
                IJ.log(e.ToString());
                return 0L;
            }
            return max;
        }

        /** Returns the maximum amount of memory available in this .NET runtime. */
        public long maxMemory()
        {
            long available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            if (available > 0)
                return available;
            return IJ.maxMemory();
        }
    }
}
