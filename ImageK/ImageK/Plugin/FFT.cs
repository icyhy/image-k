using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /**
     * This class implements the FFT, Inverse FFT and Redisplay Power Spectrum commands
     * in the Process/FFT submenu.
     */
    public class FFT : PlugIn
    {
        public static bool displayRawPS;
        public static bool displayFHT;
        public static bool displayComplex;
        private static bool displayFFT = true;
        private static bool doFFT;
        private static bool reuseWindow;
        public static string fileName;

        private bool iDisplayRawPS;
        private bool iDisplayFHT;
        private bool iDisplayComplex;
        private bool iDisplayFFT;
        private bool iDoFFT;

        private ImagePlus imp, imp2;
        private bool padded;
        private int originalWidth;
        private int originalHeight;
        private int stackSize = 1;
        private int slice = 1;
        private bool showOutput = true;

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("options"))
            {
                showDialog();
                if (iDoFFT)
                    arg = "fft";
                else
                    return;
            }
            if (imp == null)
                imp = IJ.getImage();
            if (imp == null)
                return;
            if (arg.Equals("fft") && imp.isComposite())
            {
                if (!GUI.showCompositeAdvisory(imp, "FFT"))
                    return;
            }
            if (arg.Equals("redisplay"))
            {
                redisplayPowerSpectrum();
                return;
            }
            if (arg.Equals("swap"))
            {
                if (imp.getWidth() == imp.getHeight())
                {
                    swapQuadrants(imp.getStack());
                    imp.updateAndDraw();
                }
                else
                    IJ.error("Swap Quadrants", "Image must be square");
                return;
            }
            if (arg.Equals("inverse"))
            {
                if (imp.getTitle().StartsWith("FHT of"))
                {
                    doFHTInverseTransform();
                    return;
                }
                if (imp.getStackSize() == 2)
                {
                    doComplexInverseTransform();
                    return;
                }
            }
            ImageProcessor ip = imp.getProcessor();
            object obj = imp.getProperty("FHT");
            FHT fht = obj as FHT;
            stackSize = imp.getStackSize();
            bool doInv;
            if (fht == null && arg.Equals("inverse"))
            {
                IJ.error("FFT", "Frequency domain image required");
                return;
            }
            if (fht != null)
            {
                doInv = true;
                imp.deleteRoi();
            }
            else
            {
                if (imp.getRoi() != null)
                    ip = ip.crop();
                fht = newFHT(ip);
                if (fht == null)
                    return;
                doInv = false;
            }
            if (doInv)
                doInverseTransform(fht);
            else
            {
                fileName = imp.getTitle();
                doForwardTransform(fht);
            }
            IJ.showProgress(1.0);
        }

        /** Performs a forward FHT transform. */
        public static ImagePlus forward(ImagePlus imp)
        {
            FFT fft = new FFT();
            fft.imp = imp;
            fft.showOutput = false;
            fft.run("forward");
            return fft.imp2;
        }

        /** Multiplies a Fourier domain image by a filter. */
        public static void multiply(ImagePlus imp, ImageProcessor filter)
        {
            FHT fht = imp.getProperty("FHT") as FHT;
            if (fht == null)
                return;
            int size = fht.getWidth();
            bool isFloat = filter.getBitDepth() == 32;
            if (!isFloat)
                filter = filter.convertToByte(true);
            filter = filter.resize(size, size);
            swapQuadrants(filter);
            float[] fhtPixels = (float[])fht.getPixels();
            for (int i = 0; i < fhtPixels.Length; i++)
            {
                if (isFloat)
                    fhtPixels[i] = fhtPixels[i] * filter.getf(i);
                else
                    fhtPixels[i] = (float)(fhtPixels[i] * (filter.get(i) / 255.0));
            }
        }

        /** Performs an inverse FHT transform. */
        public static ImagePlus inverse(ImagePlus imp)
        {
            FFT fft = new FFT();
            fft.imp = imp;
            fft.showOutput = false;
            fft.run("inverse");
            return fft.imp2;
        }

        /** Does frequency domain filtering of the specified image. */
        public static void filter(ImagePlus imp, ImageProcessor filter)
        {
            FHT fht = imp.getProperty("FHT") as FHT;
            if (fht != null)
            {
                multiply(imp, filter);
                return;
            }
            ImagePlus imp2 = forward(imp);
            multiply(imp2, filter);
            imp.setProcessor(inverse(imp2).getProcessor());
        }

        public static void filter(ImagePlus imp, ImagePlus filter)
        {
            FFT.filter(imp, filter.getProcessor());
        }

        private void doInverseTransform(FHT fht)
        {
            fht = fht.getCopy();
            doMasking(fht);
            showStatus("Inverse transform");
            fht.inverseTransform();
            if (fht.quadrantSwapNeeded)
                fht.swapQuadrants();
            fht.resetMinAndMax();
            ImageProcessor ip2 = fht;
            if (fht.originalWidth > 0)
            {
                fht.setRoi(0, 0, fht.originalWidth, fht.originalHeight);
                ip2 = fht.crop();
            }
            int bitDepth = fht.originalBitDepth > 0 ? fht.originalBitDepth : imp.getBitDepth();
            if (!showOutput && bitDepth != 24)
                bitDepth = 32;
            switch (bitDepth)
            {
                case 8: ip2 = ip2.convertToByte(false); break;
                case 16: ip2 = ip2.convertToShort(false); break;
                case 24:
                    showStatus("Setting brightness");
                    if (fht.rgb == null || ip2 == null)
                    {
                        IJ.error("FFT", "Unable to set brightness");
                        return;
                    }
                    ColorProcessor rgb = (ColorProcessor)fht.rgb.duplicate();
                    rgb.setBrightness((FloatProcessor)ip2);
                    ip2 = rgb;
                    fht.rgb = null;
                    break;
                case 32: break;
            }
            if (bitDepth != 24 && fht.originalColorModel != null)
                ip2.setColorModel(fht.originalColorModel);
            string title = imp.getTitle();
            if (title.StartsWith("FFT of "))
                title = title.Substring(7);
            ImagePlus outImp = new ImagePlus("Inverse FFT of " + title, ip2);
            outImp.setCalibration(imp.getCalibration());
            if (showOutput)
                outImp.Show();
            else
                imp2 = outImp;
        }

        private void doForwardTransform(FHT fht)
        {
            showStatus("Forward transform");
            fht.transform();
            if (iDisplayRawPS || (displayRawPS && !IJ.isMacro()))
            {
                ImageProcessor rawps = fht.getRawPowerSpectrum();
                if (rawps != null)
                {
                    swapQuadrants(rawps);
                    ImagePlus psImp = new ImagePlus("PS of " + fileName, rawps);
                    enhanceContrast(psImp);
                    psImp.Show();
                }
            }
            if (iDisplayFHT || (displayFHT && !IJ.isMacro()))
            {
                ImageProcessor ip2 = fht.duplicate();
                swapQuadrants(ip2);
                ImagePlus fhtImp = new ImagePlus("FHT of " + fileName, ip2);
                enhanceContrast(fhtImp);
                setImageProperties(fhtImp, "Fast Hartley Transform");
                fhtImp.Show();
            }
            if (iDisplayComplex || (displayComplex && !IJ.isMacro()))
            {
                ImageStack ct = fht.getComplexTransform();
                ImagePlus ctImp = new ImagePlus("Complex of " + fileName, ct);
                enhanceContrast(ctImp);
                setImageProperties(ctImp, "Complex Fourier Transform");
                ctImp.Show();
            }
            if (!(iDisplayFHT || iDisplayComplex || iDisplayRawPS))
                iDisplayFFT = true;
            if (iDisplayFFT)
            {
                showStatus("Calculating power spectrum");
                ImageProcessor ps = fht.getPowerSpectrum();
                string title = "FFT of " + imp.getTitle();
                ImagePlus outImp = new ImagePlus(title, ps);
                if (showOutput)
                {
                    ImagePlus fftImage = reuseWindow ? WindowManager.getImage(title) : null;
                    if (fftImage != null)
                        fftImage.setImage(outImp);
                    else
                        outImp.Show();
                }
                fht.powerSpectrumMean = ps.getStats().mean;
                outImp.setProperty("FHT", fht);
                outImp.setCalibration(imp.getCalibration());
                string properties = "Fast Hartley Transform\n"
                    + "width: " + fht.originalWidth + "\n"
                    + "height: " + fht.originalHeight + "\n"
                    + "bitdepth: " + fht.originalBitDepth + "\n";
                outImp.setProperty("Info", properties);
                if (!showOutput)
                    imp2 = outImp;
            }
        }

        private void setImageProperties(ImagePlus target, string type)
        {
            target.setProp(" ", type);
            target.setProp("Original width", originalWidth);
            target.setProp("Original height", originalHeight);
        }

        private static void enhanceContrast(ImagePlus target)
        {
            new ContrastEnhancer().stretchHistogram(target, 0.35);
            target.updateAndDraw();
        }

        private FHT newFHT(ImageProcessor ip)
        {
            FHT fht;
            if (ip is ColorProcessor cp)
            {
                showStatus("Extracting brightness");
                ImageProcessor ip2 = cp.getBrightness();
                ImageProcessor paddedIp = pad(ip2);
                if (paddedIp == null) return null;
                fht = new FHT(paddedIp);
                fht.rgb = (ColorProcessor)ip.duplicate();
            }
            else
            {
                ImageProcessor paddedIp = pad(ip);
                if (paddedIp == null) return null;
                fht = new FHT(paddedIp);
            }
            if (padded)
            {
                fht.originalWidth = originalWidth;
                fht.originalHeight = originalHeight;
            }
            int bitDepth = imp.getBitDepth();
            fht.originalBitDepth = bitDepth;
            if (bitDepth != 24)
                fht.originalColorModel = ip.getColorModel();
            return fht;
        }

        private ImageProcessor pad(ImageProcessor ip)
        {
            originalWidth = ip.getWidth();
            originalHeight = ip.getHeight();
            int maxN = Math.Max(originalWidth, originalHeight);
            int i = 2;
            while (i < maxN) i *= 2;
            if (i == maxN && originalWidth == originalHeight)
            {
                padded = false;
                return ip;
            }
            maxN = i;
            showStatus("Padding to " + maxN + "x" + maxN);
            if (maxN >= 65536)
            {
                IJ.error("FFT", "Padded image is too large (" + maxN + "x" + maxN + ")");
                return null;
            }
            ImageStatistics stats = ImageStatistics.getStatistics(ip, Measurements.MEAN, null);
            ImageProcessor ip2 = ip.createProcessor(maxN, maxN);
            ip2.setValue(stats.mean);
            ip2.fill();
            ip2.insert(ip, 0, 0);
            padded = true;
            Undo.reset();
            return ip2;
        }

        private void showStatus(string msg)
        {
            if (stackSize > 1)
                IJ.ShowStatus("FFT: " + slice + "/" + stackSize);
            else
                IJ.ShowStatus(msg);
        }

        private void doMasking(FHT ip)
        {
            if (stackSize > 1)
                return;
            float[] fht = (float[])ip.getPixels();
            ImageProcessor mask = imp.getProcessor();
            mask = mask.convertToByte(false);
            if (mask.getWidth() != ip.getWidth() || mask.getHeight() != ip.getHeight())
                return;
            mask.resetRoi();
            ImageStatistics stats = mask.getStats();
            int[] hist = stats.Histogram;
            if (hist[0] == 0 && hist[255] == 0)
                return;
            bool passMode = hist[255] != 0;
            IJ.ShowStatus("Masking: " + (passMode ? "pass" : "filter"));
            mask = mask.duplicate();
            if (passMode)
                changeValuesAndSymmetrize(mask, 255, 0);
            else
                changeValuesAndSymmetrize(mask, 0, 255);
            for (int i = 0; i < 3; i++)
                smooth(mask);
            swapQuadrants(mask);
            byte[] maskPixels = (byte[])mask.getPixels();
            for (int i = 0; i < fht.Length; i++)
                fht[i] = (float)(fht[i] * (maskPixels[i] & 255) / 255.0);
        }

        private static void changeValuesAndSymmetrize(ImageProcessor ip, byte v1, byte v2)
        {
            byte[] pixels = (byte[])ip.getPixels();
            int n = ip.getWidth();
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] == v1)
                {
                    if (i % n == 0)
                    {
                        if (i > 0) pixels[n * n - i] = v1;
                    }
                    else if (i < n)
                        pixels[n - i] = v1;
                    else
                        pixels[n * (n + 1) - i] = v1;
                }
                else
                    pixels[i] = v2;
            }
        }

        internal static void smooth(ImageProcessor ip)
        {
            byte[] pixels = (byte[])ip.getPixels();
            byte[] pixels2 = (byte[])pixels.Clone();
            int n = ip.getWidth();
            int[] iMinus = new int[n];
            int[] iPlus = new int[n];
            for (int i = 0; i < n; i++)
            {
                iMinus[i] = (i - 1 + n) % n;
                iPlus[i] = (i + 1) % n;
            }
            for (int y = 0; y < n; y++)
            {
                int offset1 = n * iMinus[y];
                int offset2 = n * y;
                int offset3 = n * iPlus[y];
                for (int x = 0; x < n; x++)
                {
                    int sum = (pixels2[offset1 + iMinus[x]] & 255)
                            + (pixels2[offset1 + x] & 255)
                            + (pixels2[offset1 + iPlus[x]] & 255)
                            + (pixels2[offset2 + iMinus[x]] & 255)
                            + (pixels2[offset2 + x] & 255)
                            + (pixels2[offset2 + iPlus[x]] & 255)
                            + (pixels2[offset3 + iMinus[x]] & 255)
                            + (pixels2[offset3 + x] & 255)
                            + (pixels2[offset3 + iPlus[x]] & 255);
                    pixels[offset2 + x] = (byte)((sum + 4) / 9);
                }
            }
        }

        private void redisplayPowerSpectrum()
        {
            FHT fht = imp.getProperty("FHT") as FHT;
            if (fht == null)
            {
                IJ.error("FFT", "Frequency domain image required");
                return;
            }
            ImageProcessor ps = fht.getPowerSpectrum();
            imp.setProcessor(null, ps);
        }

        public static void swapQuadrants(ImageProcessor ip)
        {
            FHT.swapQuadrantsStatic(ip);
        }

        private static void swapQuadrants(ImageStack stack)
        {
            for (int i = 1; i <= stack.size(); i++)
                swapQuadrants(stack.getProcessor(i));
        }

        private void showDialog()
        {
            if (!IJ.isMacro())
            {
                iDisplayRawPS = displayRawPS;
                iDisplayFHT = displayFHT;
                iDisplayComplex = displayComplex;
                iDisplayFFT = displayFFT;
                iDoFFT = doFFT;
            }
            GenericDialog gd = new GenericDialog("FFT Options");
            gd.setInsets(0, 20, 0);
            gd.addMessage("Display:");
            gd.setInsets(5, 35, 0);
            gd.addCheckbox("FFT (\"FFT of...\") window", iDisplayFFT);
            gd.setInsets(0, 35, 0);
            gd.addCheckbox("Raw power spectrum", iDisplayRawPS);
            gd.setInsets(0, 35, 0);
            gd.addCheckbox("Fast Hartley Transform", iDisplayFHT);
            gd.setInsets(0, 35, 0);
            gd.addCheckbox("Complex Fourier Transform", iDisplayComplex);
            gd.setInsets(8, 20, 0);
            gd.addCheckbox("Reuse \"FFT of...\" window", reuseWindow);
            gd.addCheckbox("Do forward transform", iDoFFT);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            iDisplayFFT = gd.getNextBoolean();
            iDisplayRawPS = gd.getNextBoolean();
            iDisplayFHT = gd.getNextBoolean();
            iDisplayComplex = gd.getNextBoolean();
            reuseWindow = gd.getNextBoolean();
            iDoFFT = gd.getNextBoolean();
            if (!IJ.isMacro())
            {
                displayRawPS = iDisplayRawPS;
                displayFHT = iDisplayFHT;
                displayComplex = iDisplayComplex;
                displayFFT = iDisplayFFT;
                doFFT = iDoFFT;
            }
        }

        private void doFHTInverseTransform()
        {
            FHT fht = new FHT(imp.getProcessor().duplicate(), true);
            swapQuadrants(fht);
            fht.inverseTransform();
            fht.resetMinAndMax();
            string name = WindowManager.getUniqueName(imp.getTitle().Substring(7));
            IJ.showProgress(1.0);
            ImagePlus img = new ImagePlus(name, fht);
            img = unpad(img);
            img.Show();
        }

        private void doComplexInverseTransform()
        {
            ImageStack stack = imp.getStack();
            if (!"Real".Equals(stack.getSliceLabel(1)))
                return;
            int maxN = imp.getWidth();
            swapQuadrants(stack);
            float[] rein = (float[])stack.getPixels(1);
            float[] imin = (float[])stack.getPixels(2);
            float[] reout = new float[maxN * maxN];
            float[] imout = new float[maxN * maxN];
            c2c2DFFT(rein, imin, maxN, reout, imout);
            ImageStack stack2 = new ImageStack(maxN, maxN);
            swapQuadrants(stack);
            stack2.addSlice("Real", reout);
            stack2.addSlice("Imaginary", imout);
            string name = WindowManager.getUniqueName(imp.getTitle().Length > 10 ? imp.getTitle().Substring(10) : imp.getTitle());
            ImagePlus outImp = new ImagePlus(name, stack2);
            outImp = unpad(outImp);
            outImp.getProcessor().resetMinAndMax();
            outImp.Show();
        }

        private ImagePlus unpad(ImagePlus img)
        {
            double wProp = imp.getNumericProp("Original width");
            double hProp = imp.getNumericProp("Original height");
            int width = double.IsNaN(wProp) ? 0 : (int)wProp;
            int height = double.IsNaN(hProp) ? 0 : (int)hProp;
            if (width == 0 || height == 0 || (width == img.getWidth() && height == img.getHeight()))
                return img;
            int i = 2;
            while (i < width) i *= 2;
            if (i == width && width == height)
                return img;
            img.setRoi(0, 0, width, height);
            return img.crop("stack");
        }

        internal static void c2c2DFFT(float[] rein, float[] imin, int maxN, float[] reout, float[] imout)
        {
            FHT fht = new FHT(new FloatProcessor(maxN, maxN));
            float[] fhtpixels = (float[])fht.getPixels();
            for (int iy = 0; iy < maxN; iy++)
                cplxFHT(iy, maxN, rein, imin, false, fhtpixels);
            fht.inverseTransform();
            float[] hlp = new float[maxN * maxN];
            Array.Copy(fhtpixels, 0, hlp, 0, maxN * maxN);
            for (int iy = 0; iy < maxN; iy++)
                cplxFHT(iy, maxN, rein, imin, true, fhtpixels);
            fht.inverseTransform();
            Array.Copy(hlp, 0, reout, 0, maxN * maxN);
            Array.Copy(fhtpixels, 0, imout, 0, maxN * maxN);
        }

        private static void cplxFHT(int row, int maxN, float[] re, float[] im, bool reim, float[] fht)
        {
            int baseIdx = row * maxN;
            int offs = ((maxN - row) % maxN) * maxN;
            if (!reim)
            {
                for (int c = 0; c < maxN; c++)
                {
                    int l = offs + (maxN - c) % maxN;
                    fht[baseIdx + c] = ((re[baseIdx + c] + re[l]) - (im[baseIdx + c] - im[l])) * 0.5f;
                }
            }
            else
            {
                for (int c = 0; c < maxN; c++)
                {
                    int l = offs + (maxN - c) % maxN;
                    fht[baseIdx + c] = ((im[baseIdx + c] + im[l]) + (re[baseIdx + c] - re[l])) * 0.5f;
                }
            }
        }
    }
}
