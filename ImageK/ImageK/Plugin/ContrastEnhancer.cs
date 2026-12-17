using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements ImageJ's Process/Enhance Contrast command. */
    public class ContrastEnhancer : Measurements, PlugIn
    {
        static readonly double defaultSaturated = 0.35;
        static double gSaturated = defaultSaturated;
        static bool gEqualize;
        double saturated = defaultSaturated;
        int max, range;
        bool classicEqualization;
        int stackSize;
        bool updateSelectionOnly;
        bool equalize, normalize, processStack, useStackHistogram, entireImage;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            stackSize = imp.getStackSize();
            imp.trimProcessor();
            if (!showDialog(imp))
                return;
            Roi roi = imp.getRoi();
            if (roi != null) roi.endPaste();
            if (stackSize == 1)
                Undo.setup(Undo.TRANSFORM, imp);
            else
                Undo.reset();
            if (equalize)
                Equalize(imp);
            else
                stretchHistogram(imp, saturated);
            if (normalize)
            {
                ImageProcessor ip = imp.getProcessor();
                double maxVal = ip.getBitDepth() == 32 ? 1.0 : (ip.getBitDepth() == 16 ? 65535.0 : 255.0);
                ip.setMinAndMax(0, maxVal);
            }
            imp.updateAndDraw();
        }

        bool showDialog(ImagePlus imp)
        {
            string options = IJ.isMacro() ? Macro.GetOptions() : null;
            if (options != null && options.Contains("normalize_all"))
                Macro.setOptions(options.Replace("normalize_all", "process_all"));
            bool isMacro = options != null;
            if (!isMacro)
            {
                equalize = gEqualize;
                saturated = gSaturated;
            }
            int bitDepth = imp.getBitDepth();
            bool composite = imp.isComposite();
            if (composite) stackSize = 1;
            Roi roi = imp.getRoi();
            bool areaRoi = roi != null && roi.isArea() && !composite;
            GenericDialog gd = new GenericDialog("Enhance Contrast");
            gd.addNumericField("Saturated pixels:", saturated, 2, 5, "%");
            if (bitDepth != 24 && !composite)
                gd.addCheckbox("Normalize", normalize);
            if (areaRoi)
            {
                string label = bitDepth == 24 ? "Update entire image" : "Update all when normalizing";
                gd.addCheckbox(label, entireImage);
            }
            gd.addCheckbox("Equalize histogram", equalize);
            if (stackSize > 1)
            {
                if (!composite)
                    gd.addCheckbox("Process_all " + stackSize + " slices", processStack);
                gd.addCheckbox("Use stack histogram", useStackHistogram);
            }
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            saturated = gd.getNextNumber();
            if (bitDepth != 24 && !composite)
                normalize = gd.getNextBoolean();
            else
                normalize = false;
            if (areaRoi)
            {
                entireImage = gd.getNextBoolean();
                updateSelectionOnly = !entireImage;
                if (!normalize && bitDepth != 24)
                    updateSelectionOnly = false;
            }
            equalize = gd.getNextBoolean();
            processStack = stackSize > 1 && !composite ? gd.getNextBoolean() : false;
            useStackHistogram = stackSize > 1 ? gd.getNextBoolean() : false;
            if (saturated < 0.0) saturated = 0.0;
            if (saturated > 100.0) saturated = 100.0;
            if (processStack && !equalize)
                normalize = true;
            if (!isMacro)
            {
                gEqualize = equalize;
                gSaturated = saturated;
            }
            return true;
        }

        public void stretchHistogram(ImagePlus imp, double saturated)
        {
            ImageStatistics stats = null;
            if (useStackHistogram)
                stats = new StackStatistics(imp);
            if (processStack)
            {
                ImageStack stack = imp.getStack();
                int size = this.stackSize == 0 ? stack.size() : this.stackSize;
                for (int i = 1; i <= size; i++)
                {
                    IJ.showProgress(i, size);
                    ImageProcessor ip = stack.getProcessor(i);
                    ip.setRoi(imp.getRoi());
                    if (!useStackHistogram)
                        stats = ImageStatistics.getStatistics(ip, Measurements.MIN_MAX, null);
                    stretchHistogram(ip, saturated, stats);
                }
            }
            else
            {
                ImageProcessor ip = imp.getProcessor();
                ip.setRoi(imp.getRoi());
                if (stats == null)
                    stats = ImageStatistics.getStatistics(ip, Measurements.MIN_MAX, null);
                if (imp.isComposite())
                    stretchCompositeImageHistogram((CompositeImage)imp, saturated, stats);
                else
                    stretchHistogram(ip, saturated, stats);
            }
        }

        public void stretchHistogram(ImageProcessor ip, double saturated)
        {
            useStackHistogram = false;
            stretchHistogram(new ImagePlus("", ip), saturated);
        }

        public void stretchHistogram(ImageProcessor ip, double saturated, ImageStatistics stats)
        {
            int[] a = getMinAndMax(ip, saturated, stats);
            int hmin = a[0], hmax = a[1];
            if (hmax > hmin)
            {
                double min = stats.histMin + hmin * stats.binSize;
                double max = stats.histMin + hmax * stats.binSize;
                if (stats.histogram16 != null && ip is ShortProcessor)
                {
                    min = hmin;
                    max = hmax;
                }
                if (!updateSelectionOnly)
                    ip.resetRoi();
                if (normalize)
                    Normalize(ip, min, max);
                else
                {
                    if (updateSelectionOnly)
                    {
                        ImageProcessor mask = ip.getMask();
                        if (mask != null) ip.snapshot();
                        ip.setMinAndMax(min, max);
                        if (mask != null) ip.reset(mask);
                    }
                    else
                        ip.setMinAndMax(min, max);
                }
            }
        }

        void stretchCompositeImageHistogram(CompositeImage imp, double saturated, ImageStatistics stats)
        {
            ImageProcessor ip = imp.getProcessor();
            int[] a = getMinAndMax(ip, saturated, stats);
            int hmin = a[0], hmax = a[1];
            if (hmax > hmin)
            {
                double min = stats.histMin + hmin * stats.binSize;
                double max = stats.histMin + hmax * stats.binSize;
                if (stats.histogram16 != null && imp.getBitDepth() == 16)
                {
                    min = hmin;
                    max = hmax;
                }
                imp.setDisplayRange(min, max);
            }
        }

        int[] getMinAndMax(ImageProcessor ip, double saturated, ImageStatistics stats)
        {
            int hmin, hmax;
            int threshold;
            int[] histogram = stats.Histogram;
            if (stats.histogram16 != null && ip is ShortProcessor)
                histogram = stats.histogram16;
            int hsize = histogram.Length;
            threshold = saturated > 0.0 ? (int)(stats.pixelCount * saturated / 200.0) : 0;
            int i = -1;
            bool found;
            int count = 0;
            int maxindex = hsize - 1;
            do
            {
                i++;
                count += histogram[i];
                found = count > threshold;
            } while (!found && i < maxindex);
            hmin = i;

            i = hsize;
            count = 0;
            do
            {
                i--;
                count += histogram[i];
                found = count > threshold;
            } while (!found && i > 0);
            hmax = i;
            return new int[] { hmin, hmax };
        }

        void Normalize(ImageProcessor ip, double min, double max)
        {
            if (ip is FloatProcessor)
            {
                normalizeFloat(ip, min, max);
                return;
            }
            int max2 = 255;
            int lutRange = 256;
            if (ip is ShortProcessor)
            {
                max2 = 65535;
                lutRange = 65536;
            }
            int[] lut = new int[lutRange];
            for (int i = 0; i < lutRange; i++)
            {
                if (i <= min)
                    lut[i] = 0;
                else if (i >= max)
                    lut[i] = max2;
                else
                    lut[i] = (int)(((double)(i - min) / (max - min)) * max2);
            }
            applyTable(ip, lut);
        }

        void applyTable(ImageProcessor ip, int[] lut)
        {
            if (updateSelectionOnly)
            {
                ImageProcessor mask = ip.getMask();
                if (mask != null) ip.snapshot();
                ip.applyTable(lut);
                if (mask != null) ip.reset(mask);
            }
            else
                ip.applyTable(lut);
        }

        void normalizeFloat(ImageProcessor ip, double min, double max)
        {
            double scale = max > min ? 1.0 / (max - min) : 1.0;
            int size = ip.getWidth() * ip.getHeight();
            float[] pixels = (float[])ip.getPixels();
            double v;
            for (int i = 0; i < size; i++)
            {
                v = pixels[i] - min;
                if (v < 0.0) v = 0.0;
                v *= scale;
                if (v > 1.0) v = 1.0;
                pixels[i] = (float)v;
            }
        }

        public void Equalize(ImagePlus imp)
        {
            equalizeImagePlus(imp);
        }

        public void equalizeImagePlus(ImagePlus imp)
        {
            if (imp.getBitDepth() == 32)
            {
                IJ.error("Contrast Enhancer", "Equalization of 32-bit images not supported.");
                return;
            }
            classicEqualization = IJ.altKeyDown();
            int[] histogram = null;
            if (useStackHistogram)
            {
                ImageStatistics stats = new StackStatistics(imp);
                histogram = stats.Histogram;
                if (stats.histogram16 != null && imp.getBitDepth() == 16)
                    histogram = stats.histogram16;
            }
            if (processStack)
            {
                ImageStack stack = imp.getStack();
                int size = this.stackSize == 0 ? stack.size() : this.stackSize;
                for (int i = 1; i <= size; i++)
                {
                    IJ.showProgress(i, size);
                    ImageProcessor ip = stack.getProcessor(i);
                    int[] sliceHist = histogram ?? ip.getHistogram();
                    equalizeProcessor(ip, sliceHist);
                }
            }
            else
            {
                ImageProcessor ip = imp.getProcessor();
                if (histogram == null)
                    histogram = ip.getHistogram();
                equalizeProcessor(ip, histogram);
            }
            if (imp.getBitDepth() == 16 && processStack && imp.getStackSize() > 1)
            {
                ImageStack stack = imp.getStack();
                ImageProcessor ip = stack.getProcessor(stack.size() / 2);
                ImageStatistics stats = ip.getStats();
                imp.getProcessor().setMinAndMax(stats.min, stats.max);
            }
            else
                imp.getProcessor().resetMinAndMax();
        }

        public void Equalize(ImageProcessor ip)
        {
            equalizeProcessor(ip, ip.getHistogram());
        }

        private void equalizeProcessor(ImageProcessor ip, int[] histogram)
        {
            ip.resetRoi();
            if (ip is ShortProcessor)
            {
                max = 65535;
                range = 65535;
            }
            else
            {
                max = 255;
                range = 255;
            }
            double sum = getWeightedValue(histogram, 0);
            for (int i = 1; i < max; i++)
                sum += 2 * getWeightedValue(histogram, i);
            sum += getWeightedValue(histogram, max);
            double scale = sum > 0.0 ? range / sum : 0.0;
            int[] lut = new int[range + 1];
            lut[0] = 0;
            sum = getWeightedValue(histogram, 0);
            for (int i = 1; i < max; i++)
            {
                double delta = getWeightedValue(histogram, i);
                sum += delta;
                lut[i] = (int)Math.Round(sum * scale, MidpointRounding.AwayFromZero);
                sum += delta;
            }
            lut[max] = max;
            applyTable(ip, lut);
        }

        private double getWeightedValue(int[] histogram, int i)
        {
            int h = histogram[i];
            if (h < 2 || classicEqualization) return (double)h;
            return Math.Sqrt((double)h);
        }

        public void setNormalize(bool normalize)
        {
            this.normalize = normalize;
        }

        public void setEqualize(bool equalize)
        {
            this.equalize = equalize;
        }

        public void setSaturated(double saturated)
        {
            this.saturated = saturated;
        }

        public void setProcessStack(bool processStack)
        {
            this.processStack = processStack;
            this.normalize = true;
        }

        public void setUseStackHistogram(bool useStackHistogram)
        {
            this.useStackHistogram = useStackHistogram;
        }
    }
}
