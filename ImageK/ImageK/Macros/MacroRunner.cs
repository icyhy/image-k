using System;
using System.IO;
using System.Threading;
using ImageK.Exceptions;
using ImageK.Plugin.Frame;

namespace ImageK.Macros
{
    /// <summary>This class runs macros in a separate thread.</summary>
    public class MacroRunner
    {
        private string? macro;
        private Program? pgm;
        private int address;
        private string? name;
        private Thread? thread;
        private string? argument;
        private Editor? editor;

        public MacroRunner()
        {
        }

        public MacroRunner(string macro) : this(macro, null)
        {
        }

        public MacroRunner(string macro, string? argument)
        {
            this.macro = macro;
            this.argument = argument;
            thread = new Thread(run) { Name = "Macro$", IsBackground = true };
            thread.Start();
        }

        public MacroRunner(FileInfo file)
        {
            if (!file.Exists || file.Length <= 0)
                return;
            try
            {
                macro = File.ReadAllText(file.FullName);
            }
            catch (Exception e)
            {
                IJ.error(e.Message);
                return;
            }
            thread = new Thread(run) { Name = "Macro$", IsBackground = true };
            thread.Start();
        }

        public MacroRunner(Program pgm, int address, string name) : this(pgm, address, name, (string?)null)
        {
        }

        public MacroRunner(Program pgm, int address, string name, string? argument)
        {
            this.pgm = pgm;
            this.address = address;
            this.name = name;
            this.argument = argument;
            thread = new Thread(run) { Name = name + "_Macro$", IsBackground = true };
            thread.Start();
        }

        public MacroRunner(Program pgm, int address, string name, Editor? editor)
        {
            this.pgm = pgm;
            this.address = address;
            this.name = name;
            this.editor = editor;
            thread = new Thread(run) { Name = name + "_Macro$", IsBackground = true };
            thread.Start();
        }

        public void run(string macroCode)
        {
            macro = macroCode;
            thread = new Thread(run) { Name = "Macro$", IsBackground = true };
            thread.Start();
        }

        public void runShortcut(Program program, int addr, string macroTitle)
        {
            pgm = program;
            address = addr;
            name = macroTitle;
            if (program.queueCommands)
                run();
            else
            {
                thread = new Thread(run) { Name = macroTitle + "_Macro$", IsBackground = true };
                thread.Start();
            }
        }

        public void run(Program program, int addr, string macroTitle)
        {
            pgm = program;
            address = addr;
            name = macroTitle;
            argument = null;
            run();
        }

        public Thread? getThread() => thread;

        public void setEditor(Editor? ed) => editor = ed;

        public void run()
        {
            Interpreter interp = new Interpreter { argument = argument };
            if (editor != null)
                interp.setDebugger(editor);
            try
            {
                if (pgm == null)
                    interp.run(macro ?? "");
                else
                    interp.runMacro(pgm, address, name ?? "");
            }
            catch (Exception e)
            {
                interp.abortMacro();
                IJ.ShowStatus("");
                IJ.showProgress(1.0);
                ImagePlus? imp = WindowManager.getCurrentImage();
                imp?.Unlock();
                if (e is RuntimeException && e.Message == Macro.MACRO_CANCELED)
                {
                    interp.error(null);
                    return;
                }
                IJ.handleException(e);
            }
            finally
            {
                if (thread != null)
                    WindowManager.setTempCurrentImage(null);
            }
        }
    }
}
