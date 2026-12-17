using ImageK.Macros;

namespace ImageK.Plugin.Tool
{
    public class MacroToolRunner : PlugInTool
    {
        private readonly MacroInstaller? installer;

        public MacroToolRunner(MacroInstaller? installer)
        {
            this.installer = installer;
        }

        public override void runMacroTool(string name)
        {
            installer?.runMacroTool(name);
        }

        public override void runMenuTool(string name, string command)
        {
            installer?.runMenuTool(name, command);
        }

        public Macros.Program? getMacroProgram()
        {
            return installer?.getProgram();
        }

        public int getMacroCount()
        {
            return installer?.getMacroCount() ?? 0;
        }
    }
}
