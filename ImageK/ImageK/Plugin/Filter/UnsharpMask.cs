using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** This plugin-filter implements ImageJ's Unsharp Mask command. */
    public class UnsharpMask : BasePlugInFilter, ExtendedPlugInFilter, DialogListener
    {
        private static double sigma = 1.0;
        private static double weight = 0.6;
        private readonly int flags = DOES_ALL | SUPPORTS_MASKING | CONVERT_TO_FLOAT | SNAPSHOT | ExtendedPlugInFilter.Constants.KEEP_PREVIEW;
        private GaussianBlur gb;

        public override int setup(string arg, ImagePlus imp)
        {
            return flags;
        }

        public override void run(ImageProcessor ip)
        {
            sharpenFloat((FloatProcessor)ip, sigma, (float)weight);
        }

        /** Unsharp Mask filtering of a float image. 'fp' must have a valid snapshot. */
        public void sharpenFloat(FloatProcessor fp, double sigma, float weight)
        {
            if (gb == null) gb = new GaussianBlur();
            gb.blurGaussian(fp, sigma, sigma, 0.01);
            float[] pixels = (float[])fp.getPixels();
            float[] snapshotPixels = (float[])fp.getSnapshotPixels();
            int width = fp.getWidth();
            Rectangle roi = fp.getRoi();
            for (int y = roi.Y; y < roi.Y + roi.Height; y++)
            {
                for (int x = roi.X, p = width * y + x; x < roi.X + roi.Width; x++, p++)
                    pixels[p] = (snapshotPixels[p] - weight * pixels[p]) / (1f - weight);
            }
        }

        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr)
        {
            string options = Macro.GetOptions();
            bool oldMacro = false;
            if (options != null && options.IndexOf("gaussian=") >= 0)
            {
                oldMacro = true;
                Macro.setOptions(options.Replace("gaussian=", "radius="));
            }
            GenericDialog gd = new GenericDialog(command);
            sigma = Math.Abs(sigma);
            if (weight < 0) weight = 0;
            if (weight > 0.99) weight = 0.99;
            gd.addNumericField("Radius (Sigma):", sigma, 1);
            gd.addNumericField("Mask Weight (0.1-0.9):", weight, 2);
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            gd.showDialog();
            if (gd.wasCanceled()) return DONE;
            if (oldMacro) sigma /= 2.5;
            IJ.register(typeof(UnsharpMask));
            return IJ.setupDialog(imp, flags);
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            sigma = gd.getNextNumber();
            weight = gd.getNextNumber();
            if (sigma < 0 || weight < 0 || weight > 0.99 || gd.invalidNumber())
                return false;
            return true;
        }

        public void setNPasses(int nPasses)
        {
            if (gb == null) gb = new GaussianBlur();
            gb.setNPasses(nPasses);
        }
    }
}
