using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /**
     * This class implements the Process/FFT/Bandpass Filter command.
     */
    public class FFTFilter : BasePlugInFilter
    {
        private ImagePlus imp;
        private int slice;
        private int stackSize = 1;

        private static double filterLargeDia = 40.0;
        private static double filterSmallDia = 3.0;
        private static int choiceIndex = 0;
        private static readonly string[] choices = { "None", "Horizontal", "Vertical" };
        private static string choiceDia = choices[0];
        private static double toleranceDia = 5.0;
        private static bool doScalingDia = true;
        private static bool saturateDia = true;
        private static bool displayFilter;
        private static bool processStack;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            if (imp == null)
            {
                IJ.noImage();
                return DONE;
            }
            stackSize = imp.getStackSize();
            if (imp.getProperty("FHT") is FHT)
            {
                IJ.error("FFT Filter", "Spatial domain image required");
                return DONE;
            }
            if (!showBandpassDialog(imp))
                return DONE;
            return processStack ? DOES_ALL + DOES_STACKS + PARALLELIZE_STACKS : DOES_ALL;
        }

        public override void run(ImageProcessor ip)
        {
            slice++;
            filter(ip);
        }

        private void filter(ImageProcessor ip)
        {
            ImageProcessor ip2 = ip;
            if (ip2 is ColorProcessor cp)
            {
                showStatus("Extracting brightness");
                ip2 = cp.getBrightness();
            }
            Rectangle roiRect = ip2.getRoi();
            int maxN = Math.Max(roiRect.Width, roiRect.Height);
            double sharpness = (100.0 - toleranceDia) / 100.0;
            bool doScaling = doScalingDia;
            bool saturate = saturateDia;

            IJ.showProgress(1, 20);

            int i = 2;
            while (i < 1.5 * maxN) i *= 2;

            double filterLarge = 2.0 * filterLargeDia / i;
            double filterSmall = 2.0 * filterSmallDia / i;

            Rectangle fitRect = new Rectangle(
                (int)Math.Round((i - roiRect.Width) / 2.0),
                (int)Math.Round((i - roiRect.Height) / 2.0),
                roiRect.Width,
                roiRect.Height);

            showStatus("Pad to " + i + "x" + i);
            ip2 = tileMirror(ip2, i, i, fitRect.X, fitRect.Y);
            IJ.showProgress(2, 20);

            showStatus(i + "x" + i + " forward transform");
            FHT fht = new FHT(ip2);
            fht.setShowProgress(false);
            fht.transform();
            IJ.showProgress(9, 20);

            showStatus("Filter in frequency domain");
            filterLargeSmall(fht, filterLarge, filterSmall, choiceIndex, sharpness);
            IJ.showProgress(11, 20);

            showStatus("Inverse transform");
            fht.inverseTransform();
            IJ.showProgress(19, 20);

            showStatus("Crop and convert to original type");
            fht.setRoi(fitRect);
            ip2 = fht.crop();
            if (doScaling)
            {
                ImagePlus imp2 = new ImagePlus(imp.getTitle() + "-filtered", ip2);
                new ContrastEnhancer().stretchHistogram(imp2, saturate ? 1.0 : 0.0);
                ip2 = imp2.getProcessor();
            }

            int bitDepth = imp.getBitDepth();
            switch (bitDepth)
            {
                case 8: ip2 = ip2.convertToByte(doScaling); break;
                case 16: ip2 = ip2.convertToShort(doScaling); break;
                case 24:
                    ip.snapshot();
                    showStatus("Setting brightness");
                    ((ColorProcessor)ip).setBrightness((FloatProcessor)ip2);
                    break;
                case 32: break;
            }

            if (bitDepth != 24)
            {
                ip.snapshot();
                ip.copyBits(ip2, roiRect.X, roiRect.Y, Blitter.COPY);
            }
            ip.resetMinAndMax();
            IJ.showProgress(20, 20);
        }

        private void showStatus(string msg)
        {
            if (stackSize > 1 && processStack)
                IJ.ShowStatus("FFT Filter: " + slice + "/" + stackSize);
            else
                IJ.ShowStatus(msg);
        }

        /** Puts ImageProcessor (ROI) into a new ImageProcessor of size width x height at position (x,y), mirrored around its edges. */
        public ImageProcessor tileMirror(ImageProcessor ip, int width, int height, int x, int y)
        {
            if (x < 0 || x > (width - 1) || y < 0 || y > (height - 1))
            {
                IJ.error("Image to be tiled is out of bounds.");
                return null;
            }

            ImageProcessor ipout = ip.createProcessor(width, height);
            ImageProcessor ip2 = ip.crop();
            int w2 = ip2.getWidth();
            int h2 = ip2.getHeight();

            int i1 = (int)Math.Ceiling(x / (double)w2);
            int i2 = (int)Math.Ceiling((width - x) / (double)w2);
            int j1 = (int)Math.Ceiling(y / (double)h2);
            int j2 = (int)Math.Ceiling((height - y) / (double)h2);

            if ((i1 % 2) > 0.5)
                ip2.flipHorizontal();
            if ((j1 % 2) > 0.5)
                ip2.flipVertical();

            for (int i = -i1; i < i2; i += 2)
                for (int j = -j1; j < j2; j += 2)
                    ipout.insert(ip2, x - i * w2, y - j * h2);

            ip2.flipHorizontal();
            for (int i = -i1 + 1; i < i2; i += 2)
                for (int j = -j1; j < j2; j += 2)
                    ipout.insert(ip2, x - i * w2, y - j * h2);

            ip2.flipVertical();
            for (int i = -i1 + 1; i < i2; i += 2)
                for (int j = -j1 + 1; j < j2; j += 2)
                    ipout.insert(ip2, x - i * w2, y - j * h2);

            ip2.flipHorizontal();
            for (int i = -i1; i < i2; i += 2)
                for (int j = -j1 + 1; j < j2; j += 2)
                    ipout.insert(ip2, x - i * w2, y - j * h2);

            return ipout;
        }

        private void filterLargeSmall(ImageProcessor ip, double filterLarge, double filterSmall, int stripesHorVert, double scaleStripes)
        {
            int maxN = ip.getWidth();
            float[] fht = (float[])ip.getPixels();
            float[] filter = new float[maxN * maxN];
            for (int i = 0; i < maxN * maxN; i++)
                filter[i] = 1f;

            double scaleLarge = filterLarge * filterLarge;
            double scaleSmall = filterSmall * filterSmall;
            scaleStripes = scaleStripes * scaleStripes;

            for (int j = 1; j < maxN / 2; j++)
            {
                int row = j * maxN;
                int backrow = (maxN - j) * maxN;
                float rowFactLarge = (float)Math.Exp(-(j * j) * scaleLarge);
                float rowFactSmall = (float)Math.Exp(-(j * j) * scaleSmall);

                for (int col = 1; col < maxN / 2; col++)
                {
                    int backcol = maxN - col;
                    float colFactLarge = (float)Math.Exp(-(col * col) * scaleLarge);
                    float colFactSmall = (float)Math.Exp(-(col * col) * scaleSmall);
                    float factor = (1f - rowFactLarge * colFactLarge) * rowFactSmall * colFactSmall;
                    switch (stripesHorVert)
                    {
                        case 1: factor *= (1f - (float)Math.Exp(-(col * col) * scaleStripes)); break;
                        case 2: factor *= (1f - (float)Math.Exp(-(j * j) * scaleStripes)); break;
                    }

                    fht[col + row] *= factor;
                    fht[col + backrow] *= factor;
                    fht[backcol + row] *= factor;
                    fht[backcol + backrow] *= factor;
                    filter[col + row] *= factor;
                    filter[col + backrow] *= factor;
                    filter[backcol + row] *= factor;
                    filter[backcol + backrow] *= factor;
                }
            }

            int rowmid = maxN * (maxN / 2);
            float midFactLarge = (float)Math.Exp(-(maxN / 2) * (maxN / 2) * scaleLarge);
            float midFactSmall = (float)Math.Exp(-(maxN / 2) * (maxN / 2) * scaleSmall);
            float factStripes = (float)Math.Exp(-(maxN / 2) * (maxN / 2) * scaleStripes);

            fht[maxN / 2] *= (1f - midFactLarge) * midFactSmall;
            fht[rowmid] *= (1f - midFactLarge) * midFactSmall;
            fht[maxN / 2 + rowmid] *= (1f - midFactLarge * midFactLarge) * midFactSmall * midFactSmall;
            filter[maxN / 2] *= (1f - midFactLarge) * midFactSmall;
            filter[rowmid] *= (1f - midFactLarge) * midFactSmall;
            filter[maxN / 2 + rowmid] *= (1f - midFactLarge * midFactLarge) * midFactSmall * midFactSmall;

            switch (stripesHorVert)
            {
                case 1:
                    fht[maxN / 2] *= (1f - factStripes);
                    fht[rowmid] = 0f;
                    fht[maxN / 2 + rowmid] *= (1f - factStripes);
                    filter[maxN / 2] *= (1f - factStripes);
                    filter[rowmid] = 0f;
                    filter[maxN / 2 + rowmid] *= (1f - factStripes);
                    break;
                case 2:
                    fht[maxN / 2] = 0f;
                    fht[rowmid] *= (1f - factStripes);
                    fht[maxN / 2 + rowmid] *= (1f - factStripes);
                    filter[maxN / 2] = 0f;
                    filter[rowmid] *= (1f - factStripes);
                    filter[maxN / 2 + rowmid] *= (1f - factStripes);
                    break;
            }

            for (int col = 1; col < maxN / 2; col++)
            {
                int backcol = maxN - col;
                float colFactLarge = (float)Math.Exp(-(col * col) * scaleLarge);
                float colFactSmall = (float)Math.Exp(-(col * col) * scaleSmall);
                switch (stripesHorVert)
                {
                    case 0:
                        fht[col] *= (1f - colFactLarge) * colFactSmall;
                        fht[backcol] *= (1f - colFactLarge) * colFactSmall;
                        fht[col + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall;
                        fht[backcol + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall;
                        filter[col] *= (1f - colFactLarge) * colFactSmall;
                        filter[backcol] *= (1f - colFactLarge) * colFactSmall;
                        filter[col + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall;
                        filter[backcol + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall;
                        break;
                    case 1:
                        factStripes = (float)Math.Exp(-(col * col) * scaleStripes);
                        fht[col] *= (1f - colFactLarge) * colFactSmall * (1f - factStripes);
                        fht[backcol] *= (1f - colFactLarge) * colFactSmall * (1f - factStripes);
                        fht[col + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        fht[backcol + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        filter[col] *= (1f - colFactLarge) * colFactSmall * (1f - factStripes);
                        filter[backcol] *= (1f - colFactLarge) * colFactSmall * (1f - factStripes);
                        filter[col + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        filter[backcol + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        break;
                    case 2:
                        factStripes = (float)Math.Exp(-(maxN / 2) * (maxN / 2) * scaleStripes);
                        fht[col] = 0f;
                        fht[backcol] = 0f;
                        fht[col + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        fht[backcol + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        filter[col] = 0f;
                        filter[backcol] = 0f;
                        filter[col + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        filter[backcol + rowmid] *= (1f - colFactLarge * midFactLarge) * colFactSmall * midFactSmall * (1f - factStripes);
                        break;
                }
            }

            for (int j = 1; j < maxN / 2; j++)
            {
                int row = j * maxN;
                int backrow = (maxN - j) * maxN;
                float rowFactLarge = (float)Math.Exp(-(j * j) * scaleLarge);
                float rowFactSmall = (float)Math.Exp(-(j * j) * scaleSmall);
                switch (stripesHorVert)
                {
                    case 0:
                        fht[row] *= (1f - rowFactLarge) * rowFactSmall;
                        fht[backrow] *= (1f - rowFactLarge) * rowFactSmall;
                        fht[row + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall;
                        fht[backrow + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall;
                        filter[row] *= (1f - rowFactLarge) * rowFactSmall;
                        filter[backrow] *= (1f - rowFactLarge) * rowFactSmall;
                        filter[row + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall;
                        filter[backrow + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall;
                        break;
                    case 1:
                        factStripes = (float)Math.Exp(-(maxN / 2) * (maxN / 2) * scaleStripes);
                        fht[row] = 0f;
                        fht[backrow] = 0f;
                        fht[row + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        fht[backrow + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        filter[row] = 0f;
                        filter[backrow] = 0f;
                        filter[row + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        filter[backrow + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        break;
                    case 2:
                        factStripes = (float)Math.Exp(-(j * j) * scaleStripes);
                        fht[row] *= (1f - rowFactLarge) * rowFactSmall * (1f - factStripes);
                        fht[backrow] *= (1f - rowFactLarge) * rowFactSmall * (1f - factStripes);
                        fht[row + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        fht[backrow + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        filter[row] *= (1f - rowFactLarge) * rowFactSmall * (1f - factStripes);
                        filter[backrow] *= (1f - rowFactLarge) * rowFactSmall * (1f - factStripes);
                        filter[row + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        filter[backrow + maxN / 2] *= (1f - rowFactLarge * midFactLarge) * rowFactSmall * midFactSmall * (1f - factStripes);
                        break;
                }
            }
            if (displayFilter && slice == 1)
            {
                FHT f = new FHT(new FloatProcessor(maxN, maxN, filter, null));
                f.swapQuadrants();
                new ImagePlus("Filter", f).Show();
            }
        }

        private bool showBandpassDialog(ImagePlus imp)
        {
            if (imp.isComposite())
                processStack = true;
            GenericDialog gd = new GenericDialog("FFT Bandpass Filter");
            gd.addNumericField("Filter_large structures down to", filterLargeDia, 0, 4, "pixels");
            gd.addNumericField("Filter_small structures up to", filterSmallDia, 0, 4, "pixels");
            gd.addChoice("Suppress stripes:", choices, choiceDia);
            gd.addNumericField("Tolerance of direction:", toleranceDia, 0, 2, "%");
            gd.addCheckbox("Autoscale after filtering", doScalingDia);
            gd.addCheckbox("Saturate image when autoscaling", saturateDia);
            gd.addCheckbox("Display filter", displayFilter);
            if (stackSize > 1)
                gd.addCheckbox("Process entire stack", processStack);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            if (gd.invalidNumber())
            {
                IJ.error("Error", "Invalid input number");
                return false;
            }
            filterLargeDia = gd.getNextNumber();
            filterSmallDia = gd.getNextNumber();
            choiceIndex = Math.Max(0, Math.Min(choices.Length - 1, gd.getNextChoiceIndex()));
            choiceDia = choices[choiceIndex];
            toleranceDia = gd.getNextNumber();
            doScalingDia = gd.getNextBoolean();
            saturateDia = gd.getNextBoolean();
            displayFilter = gd.getNextBoolean();
            if (stackSize > 1)
                processStack = gd.getNextBoolean();
            return true;
        }
    }
}
