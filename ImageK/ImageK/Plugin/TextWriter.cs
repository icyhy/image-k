using System;
using System.Windows.Forms;
using ImageK.Text;

namespace ImageK.Plugin
{
    /** This plugin implements the File/Save As/Text command, which saves the
        contents of Editor windows and TextWindows (e.g., "Log" and "Results"). */
    public class TextWriter : PlugIn
    {
        public void run(string arg)
        {
            saveText(arg);
        }

        void saveText(string path)
        {
            Form frame = WindowManager.getFrontWindow() ?? WindowManager.getActiveWindow();
            if (frame is TextWindow tw)
            {
                TextPanel tp = tw.getTextPanel();
                tp?.saveAs(path ?? "");
            }
            else
            {
                IJ.error("Save As Text",
                    "This command requires a TextWindow, such\n" +
                    "as the \"Log\" window, or an Editor window. Use\n" +
                    "File>Save>Text Image to save an image as text.");
            }
        }
    }
}
