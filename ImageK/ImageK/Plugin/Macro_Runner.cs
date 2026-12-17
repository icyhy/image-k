using System;
using System.IO;
using System.Threading;
using ImageK.Exceptions;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Plugin.Frame;

namespace ImageK.Plugin
{
    /// <summary>
    /// Runs macro files (.txt or .ijm) or macro strings on the current thread.
    /// </summary>
    public class Macro_Runner : PlugIn
    {
        private static string? filePath;

        public void run(string name)
        {
            name ??= "";
            if (IJ.debugMode)
                IJ.log("Macro_Runner.run(): " + name);
            Thread thread = Thread.CurrentThread;
            string? threadName = thread.Name;
            if (threadName == null || !threadName.EndsWith("Macro$", StringComparison.Ordinal))
            {
                try { thread.Name = (threadName ?? "Worker") + "_Macro$"; }
                catch { }
            }

            if (string.IsNullOrEmpty(name))
            {
                OpenDialog od = new OpenDialog("Run Macro...", "");
                string? dir = od.GetDirectory();
                string? file = od.GetFileName();
                if (file != null)
                {
                    string full = (dir ?? "") + file;
                    runMacroFile(full, null);
                }
                return;
            }

            if (name.EndsWith("Tool.ijm", StringComparison.Ordinal) || name.EndsWith("Tool.txt", StringComparison.Ordinal)
                || name.EndsWith("Menu.ijm", StringComparison.Ordinal) || name.EndsWith("Menu.txt", StringComparison.Ordinal))
            {
                string full = Path.IsPathRooted(name) ? name : (Menus.getPlugInsPath() ?? "") + name;
                new MacroInstaller().installTool(full);
                return;
            }

            string path = Path.IsPathRooted(name) ? name : (Menus.getPlugInsPath() ?? "") + name;
            runMacroFile(path, null);
        }

        public string? runMacroFile(string name, string? arg)
        {
            arg ??= "";
            bool fullPath = Path.IsPathRooted(name);
            string path = name;
            if (!fullPath)
            {
                string? macrosDir = Menus.getMacrosPath();
                if (!string.IsNullOrEmpty(macrosDir))
                    path = Path.Combine(macrosDir, name);
            }

            bool hasExt = Path.HasExtension(path);
            bool exists = File.Exists(path);
            if (!exists && !hasExt)
            {
                if (File.Exists(path + ".txt")) { path += ".txt"; exists = true; }
                else if (File.Exists(path + ".ijm")) { path += ".ijm"; exists = true; }
            }
            if (!exists && !fullPath)
            {
                string cwdPath = Path.Combine(Directory.GetCurrentDirectory(), name);
                if (!hasExt)
                {
                    if (File.Exists(cwdPath + ".txt")) { path = cwdPath + ".txt"; exists = true; }
                    else if (File.Exists(cwdPath + ".ijm")) { path = cwdPath + ".ijm"; exists = true; }
                }
                else if (File.Exists(cwdPath))
                {
                    path = cwdPath;
                    exists = true;
                }
            }
            if (!exists)
            {
                IJ.error("RunMacro", "Macro not found:\n \n" + path);
                return null;
            }

            filePath = path;
            try
            {
                string macro = File.ReadAllText(path);
                OpenDialog.setLastDirectory((Path.GetDirectoryName(path) ?? "") + Path.DirectorySeparatorChar);
                OpenDialog.setLastName(Path.GetFileName(path));
                macro = Editor.doInclude(macro);
                return runMacro(macro, arg);
            }
            catch (Exception e)
            {
                if (e.Message != Macro.MACRO_CANCELED)
                    IJ.error(e.Message);
                return null;
            }
        }

        public string? runMacro(string macro, string? arg)
        {
            Interpreter interp = new Interpreter();
            try
            {
                return interp.run(macro, arg);
            }
            catch (Exception e)
            {
                interp.abortMacro();
                IJ.ShowStatus("");
                IJ.showProgress(1.0);
                WindowManager.getCurrentImage()?.Unlock();
                if (e is RuntimeException && e.Message == Macro.MACRO_CANCELED)
                    return "[aborted]";
                IJ.handleException(e);
            }
            return "[aborted]";
        }

        public static string? getFilePath() => filePath;
    }
}
