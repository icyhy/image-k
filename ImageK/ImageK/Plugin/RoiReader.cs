using System;
using System.Drawing;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Opens ImageJ, NIH Image and Scion Image for windows ROI outlines.
        RoiDecoder.java has a description of the file format.
    */
    public class RoiReader : PlugIn
    {
        internal const int polygon = 0, rect = 1, oval = 2, line = 3, freeLine = 4, segLine = 5, noRoi = 6, freehand = 7, traced = 8;

        public void run(string arg)
        {
            OpenDialog od = new OpenDialog("Open ROI...", arg);
            string dir = od.getDirectory();
            string name = od.getFileName();
            if (name == null)
                return;
            try
            {
                openRoi(dir ?? "", name);
            }
            catch (IOException e)
            {
                string msg = e.Message;
                if (string.IsNullOrEmpty(msg))
                    msg = e.ToString();
                IJ.error("ROI Reader", msg);
            }
        }

        public void openRoi(string dir, string name)
        {
            string path = Path.Combine(dir ?? "", name);
            RoiDecoder rd = new RoiDecoder(path);
            Roi roi = rd.getRoi();
            Rectangle r = roi.getBounds();
            ImagePlus img = WindowManager.getCurrentImage();
            if (img == null || img.getWidth() < (r.X + r.Width) || img.getHeight() < (r.Y + r.Height))
            {
                ImageProcessor ip = new ByteProcessor(r.X + r.Width + 10, r.Y + r.Height + 10);
                img = new ImagePlus(name, ip);
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                    img.Show();
                else
                    WindowManager.setTempCurrentImage(img);
            }
            img.setRoi(roi);
        }
    }
}
