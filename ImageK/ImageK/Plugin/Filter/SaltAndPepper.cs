using System;
using System.Drawing;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Implements ImageJ's Process/Noise/Salt and Pepper command. */
    public class SaltAndPepper : BasePlugInFilter
    {
        readonly Random r = new Random();

        public override int setup(string arg, ImagePlus imp)
        {
            return IJ.setupDialog(imp, DOES_8G + DOES_8C + SUPPORTS_MASKING);
        }

        public override void run(ImageProcessor ip)
        {
            add(ip, 0.05);
        }

        public int rand(int min, int max)
        {
            return max > min ? r.Next(min, max) : min;
        }

        public void add(ImageProcessor ip, double percent)
        {
            Rectangle roi = ip.getRoi();
            int n = (int)(percent * roi.Width * roi.Height);
            byte[] pixels = (byte[])ip.getPixels();
            int rx, ry;
            int width = ip.getWidth();
            int xmin = roi.X;
            int xmax = roi.X + roi.Width;
            int ymin = roi.Y;
            int ymax = roi.Y + roi.Height;
            for (int i = 0; i < n / 2; i++)
            {
                rx = rand(xmin, xmax);
                ry = rand(ymin, ymax);
                pixels[ry * width + rx] = 255;
                rx = rand(xmin, xmax);
                ry = rand(ymin, ymax);
                pixels[ry * width + rx] = 0;
            }
        }
    }
}
