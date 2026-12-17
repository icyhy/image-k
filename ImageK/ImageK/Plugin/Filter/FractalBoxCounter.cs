using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /** Calculate the so-called "capacity" fractal dimension using the box-counting method. */
    public class FractalBoxCounter : BasePlugInFilter
    {
        private static string sizes = "2,3,4,6,8,12,16,32,64";
        private static bool blackBackground;
        private int[] boxSizes;
        private float[] boxCountSums;
        private int maxBoxSize;
        private int[] counts;
        private Rectangle roi;
        private int foreground;
        private ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_8G + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            GenericDialog gd = new GenericDialog("Fractal Box Counter");
            gd.addStringField("Box Sizes:", sizes, 20);
            gd.addCheckbox("Black Background", blackBackground);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            string s = gd.getNextString();
            blackBackground = gd.getNextBoolean();
            if (string.IsNullOrEmpty(s))
                return;

            boxSizes = s2ints(s);
            if (boxSizes == null || boxSizes.Length < 1)
                return;

            boxCountSums = new float[boxSizes.Length];
            sizes = s;
            maxBoxSize = 0;
            for (int i = 0; i < boxSizes.Length; i++)
                maxBoxSize = Math.Max(maxBoxSize, boxSizes[i]);
            counts = new int[maxBoxSize * maxBoxSize + 1];

            imp.deleteRoi();
            if (!ip.isBinary())
            {
                IJ.error("8-bit binary image (0 and 255) required.");
                return;
            }
            foreground = blackBackground ? 255 : 0;
            if (ip.isInvertedLut())
                foreground = 255 - foreground;
            doBoxCounts(ip);
            IJ.register(typeof(FractalBoxCounter));
        }

        /** Breaks the specified string into an array of ints. Returns null if there is an error. */
        public int[] s2ints(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return null;
            string[] tokens = s.Split(new[] { ',', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int[] ints = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!int.TryParse(tokens[i], out ints[i]) || ints[i] < 1)
                    return null;
            }
            return ints;
        }

        private bool findMargins(ImageProcessor ip)
        {
            int width = imp.getWidth();
            int height = imp.getHeight();
            int[] histogram;

            int left = -1;
            do
            {
                left++;
                if (left >= width)
                {
                    IJ.error("No non-background pixels found.");
                    return false;
                }
                ip.setRoi(left, 0, 1, height);
                histogram = ip.getHistogram();
            } while (histogram[foreground] == 0);

            int top = -1;
            do
            {
                top++;
                ip.setRoi(left, top, width - left, 1);
                histogram = ip.getHistogram();
            } while (histogram[foreground] == 0);

            int right = width + 1;
            do
            {
                right--;
                ip.setRoi(right - 1, top, 1, height - top);
                histogram = ip.getHistogram();
            } while (histogram[foreground] == 0);

            int bottom = height + 1;
            do
            {
                bottom--;
                ip.setRoi(left, bottom - 1, right - left, 1);
                histogram = ip.getHistogram();
            } while (histogram[foreground] == 0);

            roi = new Rectangle(left, top, right - left, bottom - top);
            return true;
        }

        private int count(int size, ImageProcessor ip)
        {
            int x = roi.X;
            int y = roi.Y;
            int w = size <= roi.Width ? size : roi.Width;
            int h = size <= roi.Height ? size : roi.Height;
            int right = roi.X + roi.Width;
            int bottom = roi.Y + roi.Height;
            int maxCount = size * size;

            for (int i = 1; i <= maxCount; i++)
                counts[i] = 0;

            bool done = false;
            do
            {
                ip.setRoi(x, y, w, h);
                int[] histogram = ip.getHistogram();
                counts[histogram[foreground]]++;
                x += size;
                if (x + size >= right)
                {
                    w = right - x;
                    if (x >= right)
                    {
                        w = size;
                        x = roi.X;
                        y += size;
                        if (y + size >= bottom)
                            h = bottom - y;
                        done = y >= bottom;
                    }
                }
            } while (!done);

            int boxSum = 0;
            for (int i = 1; i <= maxCount; i++)
            {
                int nBoxes = counts[i];
                if (nBoxes != 0)
                    boxSum += nBoxes;
            }
            return boxSum;
        }

        private double plot()
        {
            int n = boxSizes.Length;
            float[] logSizes = new float[n];
            for (int i = 0; i < n; i++)
                logSizes[i] = (float)Math.Log(boxSizes[i]);

            CurveFitter cf = new CurveFitter(Tools.toDouble(logSizes), Tools.toDouble(boxCountSums));
            cf.doFit(CurveFitter.STRAIGHT_LINE);
            double[] p = cf.getParams();
            double d = -p[1];
            string label = "D=" + IJ.d2s(d, 4);

            float[] px = new float[100];
            float[] py = new float[100];
            double[] a = Tools.getMinMax(logSizes);
            double xmin = a[0], xmax = a[1];
            a = Tools.getMinMax(boxCountSums);
            double ymin = a[0], ymax = a[1];
            double inc = (xmax - xmin) / 99.0;
            double tmp = xmin;
            for (int i = 0; i < 100; i++)
            {
                px[i] = (float)tmp;
                tmp += inc;
            }
            for (int i = 0; i < 100; i++)
                py[i] = (float)cf.f(p, px[i]);
            a = Tools.getMinMax(py);
            ymin = Math.Min(ymin, a[0]);
            ymax = Math.Max(ymax, a[1]);

            Plot pPlot = new Plot("Plot", "log (box size)", "log (count)", px, py);
            pPlot.setLimits(xmin, xmax, ymin, ymax);
            pPlot.addPoints(logSizes, boxCountSums, PlotWindow.CIRCLE);
            pPlot.addLabel(0.8, 0.2, label);
            if (IJ.GetInstance() != null || IJ.MacroRunning() || Interpreter.isBatchMode())
                pPlot.show();
            return d;
        }

        private void doBoxCounts(ImageProcessor ip)
        {
            if (!findMargins(ip))
                return;
            ResultsTable rt = ResultsTable.getResultsTable();
            rt.incrementCounter();
            rt.setLabel(imp.getShortTitle(), rt.size() - 1);
            for (int i = 0; i < boxSizes.Length; i++)
            {
                int boxSum = count(boxSizes[i], ip);
                rt.addValue("C" + boxSizes[i], boxSum);
                boxCountSums[i] = (float)Math.Log(boxSum);
            }
            double d = plot();
            rt.addValue("D", d);
            rt.show("Results");
            imp.deleteRoi();
        }
    }
}
