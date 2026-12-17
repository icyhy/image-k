using System;
using System.IO;
using ImageK.IO;
using ImageK.Text;

namespace ImageK.Plugin
{
    /** This plugin displays the contents of a text file in a window. */
    public class TextFileReader : PlugIn
    {
        public void run(string arg)
        {
            string path = arg;
            if (string.IsNullOrEmpty(path))
            {
                OpenDialog od = new OpenDialog("Open Text File...", null);
                string dir = od.GetDirectory();
                string name = od.GetFileName();
                if (name == null)
                    return;
                path = dir + name;
            }
            if (!File.Exists(path))
            {
                IJ.error("TextFileReader", "File not found: " + path);
                return;
            }
            string content = File.ReadAllText(path);
            new TextWindow(Path.GetFileName(path), content, 400, 450);
        }
    }
}
