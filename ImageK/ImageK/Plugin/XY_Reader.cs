using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the File/Import/XY Coordinates command. It reads a
        two column text file, such as those created by File/Save As/XY Coordinates,
        as a polygon ROI. The ROI is displayed in the current image or, if the image
        is too small, in a new blank image.
    */
    public class XY_Reader : PlugIn
    {
        public void run(string arg)
        {
            TextReader tr = new TextReader();
            ImageProcessor ip = !string.IsNullOrEmpty(arg) ? tr.open(arg) : tr.open();
            if (ip == null)
                return;
            int width = ip.getWidth();
            int height = ip.getHeight();
            if (width != 2 || height < 3)
            {
                IJ.showMessage("XY Reader", "Two column text file required");
                return;
            }
            float[] x = new float[height];
            float[] y = new float[height];
            bool allIntegers = true;
            double length = 0.0;
            for (int i = 0; i < height; i++)
            {
                x[i] = ip.getf(0, i);
                y[i] = ip.getf(1, i);
                if ((int)x[i] != x[i] || (int)y[i] != y[i])
                    allIntegers = false;
                if (i > 0)
                {
                    double dx = x[i] - x[i - 1];
                    double dy = y[i] - y[i - 1];
                    length += Math.Sqrt(dx * dx + dy * dy);
                }
            }
            Roi roi;
            int type = length / x.Length > 10 ? Roi.POLYGON : Roi.FREEROI;
            if (allIntegers)
                roi = new PolygonRoi(Roi.toIntR(x), Roi.toIntR(y), height, type);
            else
                roi = new PolygonRoi(x, y, height, type);
            Rectangle r = roi.getBoundingRect();
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null || imp.getWidth() < r.X + r.Width || imp.getHeight() < r.Y + r.Height)
            {
                ImagePlus newImp = new ImagePlus(tr.getName() ?? "XY", new ByteProcessor(Math.Abs(r.X) + r.Width + 10, Math.Abs(r.Y) + r.Height + 10));
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                {
                    newImp.Show();
                    imp = WindowManager.getCurrentImage() ?? newImp;
                }
                else
                {
                    WindowManager.setTempCurrentImage(newImp);
                    imp = newImp;
                }
            }
            if (imp != null)
                imp.setRoi(roi);
        }
    }
}
