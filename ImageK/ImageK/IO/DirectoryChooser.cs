using System;
using System.IO;
using System.Windows.Forms;
using ImageK.Plugin.Frame;

namespace ImageK.IO
{
    /** This class displays a dialog box that allows the user to select a directory. */
    public class DirectoryChooser
    {
        private string directory;
        private string title;

        /** Display a dialog using the specified title. */
        public DirectoryChooser(string title)
        {
            this.title = title;
            string macroOptions = Macro.GetOptions();
            if (macroOptions != null)
            {
                directory = Macro.getValue(macroOptions, title, null);
                if (string.IsNullOrEmpty(directory))
                    directory = Macro.getValue(macroOptions, "choose", null);
                if (string.IsNullOrEmpty(directory))
                    directory = Macro.getValue(macroOptions, "open", null);
                if (!string.IsNullOrEmpty(directory))
                    directory = IJ.addSeparator(directory);
            }
            if (directory == null)
            {
                IJ.ShowStatus(title ?? "");
                getDirectoryUsingDialog(title);
                IJ.ShowStatus("");
            }
        }

        private void getDirectoryUsingDialog(string dialogTitle)
        {
            if (IJ.GetInstance() == null && !Environment.UserInteractive)
                return;
            using FolderBrowserDialog fbd = new FolderBrowserDialog();
            if (!string.IsNullOrEmpty(dialogTitle))
                fbd.Description = dialogTitle;
            string defaultDir = OpenDialog.getDefaultDirectory();
            if (!string.IsNullOrEmpty(defaultDir) && Directory.Exists(defaultDir))
                fbd.SelectedPath = defaultDir;
            if (fbd.ShowDialog() == DialogResult.OK && !string.IsNullOrEmpty(fbd.SelectedPath))
            {
                directory = IJ.addSeparator(fbd.SelectedPath);
                OpenDialog.setDefaultDirectory(directory);
            }
        }

        /** Returns the directory selected by the user. */
        public string getDirectory()
        {
            if (IJ.debugMode)
                IJ.log("DirectoryChooser.getDirectory: " + directory);
            if (IJ.recording() && !IJ.isMacOSX())
                Recorder.recordPath(title, directory);
            return directory;
        }

        /** Sets the default directory presented in the dialog. */
        public static void setDefaultDirectory(string dir)
        {
            if (dir == null || Directory.Exists(dir))
                OpenDialog.setDefaultDirectory(dir);
        }
    }
}
