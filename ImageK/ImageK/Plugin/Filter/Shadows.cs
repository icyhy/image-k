using System;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Implements the commands in the Process/Shadows submenu. */
    public class Shadows : BasePlugInFilter
    {
        string arg;
        ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.arg = arg;
            this.imp = imp;
            if (imp != null && imp.getStackSize() > 1 && "demo".Equals(arg))
            {
                IJ.error("Shadows Demo does not work with stacks.");
                return DONE;
            }
            return IJ.setupDialog(imp, DOES_ALL + SUPPORTS_MASKING);
        }

        public override void run(ImageProcessor ip)
        {
            if ("demo".Equals(arg))
            {
                int iterations = 20;
                IJ.resetEscape();
                for (int i = 0; i < iterations; i++)
                {
                    north(ip); update(imp, ip, i, iterations);
                    northeast(ip); update(imp, ip, i, iterations);
                    east(ip); update(imp, ip, i, iterations);
                    southeast(ip); update(imp, ip, i, iterations);
                    south(ip); update(imp, ip, i, iterations);
                    southwest(ip); update(imp, ip, i, iterations);
                    west(ip); update(imp, ip, i, iterations);
                    northwest(ip); update(imp, ip, i, iterations);
                    if (IJ.escapePressed())
                    {
                        IJ.beep();
                        break;
                    }
                }
            }
            else if ("north".Equals(arg)) north(ip);
            else if ("northeast".Equals(arg)) northeast(ip);
            else if ("east".Equals(arg)) east(ip);
            else if ("southeast".Equals(arg)) southeast(ip);
            else if ("south".Equals(arg)) south(ip);
            else if ("southwest".Equals(arg)) southwest(ip);
            else if ("west".Equals(arg)) west(ip);
            else if ("northwest".Equals(arg)) northwest(ip);
        }

        private static void update(ImagePlus imp, ImageProcessor ip, int i, int iterations)
        {
            imp.updateAndDraw();
            IJ.ShowStatus(i + "/" + iterations);
            IJ.wait(50);
            ip.reset();
        }

        public void north(ImageProcessor ip)
        {
            int[] kernel = { 1, 2, 1, 0, 1, 0, -1, -2, -1 };
            ip.convolve3x3(kernel);
        }

        public void south(ImageProcessor ip)
        {
            int[] kernel = { -1, -2, -1, 0, 1, 0, 1, 2, 1 };
            ip.convolve3x3(kernel);
        }

        public void east(ImageProcessor ip)
        {
            int[] kernel = { -1, 0, 1, -2, 1, 2, -1, 0, 1 };
            ip.convolve3x3(kernel);
        }

        public void west(ImageProcessor ip)
        {
            int[] kernel = { 1, 0, -1, 2, 1, -2, 1, 0, -1 };
            ip.convolve3x3(kernel);
        }

        public void northwest(ImageProcessor ip)
        {
            int[] kernel = { 2, 1, 0, 1, 1, -1, 0, -1, -2 };
            ip.convolve3x3(kernel);
        }

        public void southeast(ImageProcessor ip)
        {
            int[] kernel = { -2, -1, 0, -1, 1, 1, 0, 1, 2 };
            ip.convolve3x3(kernel);
        }

        public void northeast(ImageProcessor ip)
        {
            int[] kernel = { 0, 1, 2, -1, 1, 1, -2, -1, 0 };
            ip.convolve3x3(kernel);
        }

        public void southwest(ImageProcessor ip)
        {
            int[] kernel = { 0, -1, -2, 1, 1, -1, 2, 1, 0 };
            ip.convolve3x3(kernel);
        }
    }
}
