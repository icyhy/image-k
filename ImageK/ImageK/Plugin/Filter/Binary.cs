using System;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Implements the Erode, Dilate, Open, Close, Outline, Skeletonize
        and Fill Holes commands in the Process/Binary submenu. */
    public class Binary : BasePlugInFilter, ExtendedPlugInFilter, DialogListener
    {
        const int MAX_ITERATIONS = 100;
        const string NO_OPERATION = "Nothing";
        static readonly string[] outputTypes = { "Overwrite", "8-bit", "16-bit", "32-bit" };
        static readonly string[] operations = { NO_OPERATION, "Erode", "Dilate", "Open", "Close", "Outline", "Fill Holes", "Skeletonize" };
        const string COUNT_KEY = "binary.count";

        static int iterations = 1;
        static int count = (int)Prefs.get(COUNT_KEY, 1);
        string operation = NO_OPERATION;

        string arg;
        ImagePlus imp;
        PlugInFilterRunner pfr;
        bool doOptions;
        bool previewing;
        bool escapePressed;
        int foreground, background;
        int flags = DOES_8G | DOES_8C | SUPPORTS_MASKING | PARALLELIZE_STACKS | ExtendedPlugInFilter.Constants.KEEP_PREVIEW | KEEP_THRESHOLD;
        int nPasses;
        static double medianRadius = 3;

        public override int setup(string arg, ImagePlus imp)
        {
            this.arg = arg ?? "";
            IJ.register(typeof(Binary));
            doOptions = this.arg.Equals("options");
            if (doOptions)
            {
                if (imp == null) return NO_IMAGE_REQUIRED;
                ImageProcessor ip = imp.getProcessor();
                if (!(ip is ByteProcessor bp)) return NO_IMAGE_REQUIRED;
                if (!bp.isBinary()) return NO_IMAGE_REQUIRED;
            }
            if (this.arg.Equals("median"))
            {
                GenericDialog gd = new GenericDialog("Binary Median");
                gd.addNumericField("Radius:", medianRadius, 1);
                gd.showDialog();
                if (gd.wasCanceled())
                    return DONE;
                medianRadius = gd.getNextNumber();
            }
            return flags;
        }

        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr)
        {
            if (doOptions)
            {
                this.imp = imp;
                this.pfr = pfr;
                if (count < 1) count = 1;
                if (count > 8) count = 8;
                GenericDialog gd = new GenericDialog("Binary Options");
                gd.addNumericField("Iterations (1-" + MAX_ITERATIONS + "):", iterations, 0, 3, "");
                gd.addNumericField("Count (1-8):", count, 0, 3, "");
                gd.addCheckbox("Black background", Prefs.blackBackground);
                gd.addCheckbox("Pad edges when eroding", Prefs.padEdges);
                gd.addChoice("EDM output:", outputTypes, outputTypes[EDM.getOutputType()]);
                if (imp != null)
                {
                    gd.addChoice("Do:", operations, operation);
                    gd.addPreviewCheckbox(pfr);
                    gd.addDialogListener(this);
                    previewing = true;
                }
                gd.showDialog();
                previewing = false;
                if (gd.wasCanceled())
                    return DONE;
                Prefs.set(COUNT_KEY, count);
                if (imp == null)
                {
                    dialogItemChanged(gd, null);
                    return DONE;
                }
                return operation.Equals(NO_OPERATION) ? DONE : IJ.setupDialog(imp, flags);
            }
            else
            {
                if (!((ByteProcessor)imp.getProcessor()).isBinary())
                {
                    IJ.error("8-bit binary (0 and 255 only) image required.");
                    return DONE;
                }
                return IJ.setupDialog(imp, flags);
            }
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            iterations = (int)gd.getNextNumber();
            count = (int)gd.getNextNumber();
            Prefs.blackBackground = gd.getNextBoolean();
            Prefs.padEdges = gd.getNextBoolean();
            gd.setSmartRecording(EDM.getOutputType() == 0);
            int outType = gd.getNextChoiceIndex();
            if (outType >= 0)
                EDM.setOutputType(outType);
            gd.setSmartRecording(false);
            bool isInvalid = gd.invalidNumber();
            if (iterations < 1) { iterations = 1; isInvalid = true; }
            if (iterations > MAX_ITERATIONS) { iterations = MAX_ITERATIONS; isInvalid = true; }
            if (count < 1) { count = 1; isInvalid = true; }
            if (count > 8) { count = 8; isInvalid = true; }
            if (isInvalid) return false;
            if (imp != null)
            {
                operation = gd.getNextChoice();
                arg = operation.ToLowerInvariant();
            }
            return true;
        }

        public void setNPasses(int nPasses)
        {
            this.nPasses = nPasses;
        }

        public override void run(ImageProcessor ip)
        {
            int fg = Prefs.blackBackground ? 255 : 0;
            foreground = ip.isInvertedLut() ? 255 - fg : fg;
            background = 255 - foreground;
            ip.setSnapshotCopyMode(true);
            if (arg.Equals("median"))
                median(ip);
            else if (arg.Equals("outline"))
                outline(ip);
            else if (arg.StartsWith("fill"))
                fill(ip, foreground, background);
            else if (arg.StartsWith("skel"))
            {
                ip.resetRoi();
                skeletonize(ip);
            }
            else if (arg.Equals("erode") || arg.Equals("dilate"))
                doIterations(ip, arg);
            else if (arg.Equals("open"))
            {
                doIterations(ip, "erode");
                doIterations(ip, "dilate");
            }
            else if (arg.Equals("close"))
            {
                doIterations(ip, "dilate");
                doIterations(ip, "erode");
            }
            ip.setSnapshotCopyMode(false);
            ip.setBinaryThreshold();
        }

        void doIterations(ImageProcessor ip, string mode)
        {
            if (escapePressed) return;
            if (!previewing && iterations > 1)
                IJ.ShowStatus(arg + "... press ESC to cancel");
            for (int i = 0; i < iterations; i++)
            {
                if (IJ.escapePressed())
                {
                    escapePressed = true;
                    ip.reset();
                    return;
                }
                if (mode.Equals("erode"))
                    ((ByteProcessor)ip).erode(count, background);
                else
                    ((ByteProcessor)ip).dilate(count, background);
            }
        }

        void outline(ImageProcessor ip)
        {
            ip.setSnapshotCopyMode(false);
            if (Prefs.blackBackground) ip.invert();
            ((ByteProcessor)ip).outline();
            if (Prefs.blackBackground) ip.invert();
        }

        void median(ImageProcessor ip)
        {
            ip.resetThreshold();
            new RankFilters().rank(ip, medianRadius, RankFilters.MEAN);
            ip.threshold(127);
        }

        void skeletonize(ImageProcessor ip)
        {
            int fg = Prefs.blackBackground ? 255 : 0;
            if (ip.isInvertedLut())
                fg = 255 - fg;
            ((ByteProcessor)ip).skeletonize(fg);
        }

        void fill(ImageProcessor ip, int foreground, int background)
        {
            int width = ip.getWidth();
            int height = ip.getHeight();
            FloodFiller ff = new FloodFiller(ip);
            ip.setColor(127);
            for (int y = 0; y < height; y++)
            {
                if (ip.getPixel(0, y) == background) ff.fill(0, y);
                if (ip.getPixel(width - 1, y) == background) ff.fill(width - 1, y);
            }
            for (int x = 0; x < width; x++)
            {
                if (ip.getPixel(x, 0) == background) ff.fill(x, 0);
                if (ip.getPixel(x, height - 1) == background) ff.fill(x, height - 1);
            }
            byte[] pixels = (byte[])ip.getPixels();
            int n = width * height;
            for (int i = 0; i < n; i++)
            {
                if (pixels[i] == 127)
                    pixels[i] = (byte)background;
                else
                    pixels[i] = (byte)foreground;
            }
        }
    }
}
