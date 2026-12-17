using System.Threading;
using ImageK.Plugin;

namespace ImageK.Macros
{
    /// <summary>Runs the RunAtStartup and AutoRun macros.</summary>
    public class StartupRunner
    {
        public void run(bool batchMode)
        {
            if (IJ.debugMode) IJ.log("StartupRunner: " + batchMode);
            if (batchMode)
                run();
            else
            {
                Thread t = new Thread(run) { Name = "StartupRunner", IsBackground = true };
                t.Start();
            }
        }

        public void run()
        {
            string? startupMacro = new Startup().getStartupMacro();
            if (string.IsNullOrEmpty(startupMacro))
                startupMacro = Prefs.get("startup.macro", "");
            if (!string.IsNullOrEmpty(startupMacro) && startupMacro.Length > 4)
                IJ.runMacro(startupMacro);
            MacroInstaller.autoRun();
        }
    }
}
