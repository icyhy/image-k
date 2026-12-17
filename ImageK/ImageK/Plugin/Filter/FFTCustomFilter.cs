using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** This class implements the Process/FFT/Custom Filter command. */
    public class FFTCustomFilter : BasePlugInFilter
    {
        private ImagePlus imp;
        private static int filterIndex = 1;
        private int slice;
        private int stackSize;
        private ImageProcessor filter;
        private static bool processStack;
        private int originalWidth;
        private int originalHeight;
        private Rectangle rect;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            if (imp == null)
            {
                IJ.noImage();
                return DONE;
            }
            stackSize = imp.getStackSize();
            filter = getFilter();
            if (filter == null)
                return DONE;
            if (imp.getProperty("FHT") != null)
            {
                IJ.error("FFT Custom Filter", "Spatial domain (non-FFT) image required");
                return DONE;
            }
            return processStack ? DOES_ALL + DOES_STACKS : DOES_ALL;
        }

        public override void run(ImageProcessor ip)
        {
            slice++;
            FHT fht = newFHT(ip);
            if (slice == 1)
                filter = resizeFilter(filter, fht.getWidth());
            fht.transform();
            customFilter(fht);
            doInverseTransform(fht, ip);
            if (slice == 1)
                ip.resetMinAndMax();
            if (slice == stackSize)
            {
                new ContrastEnhancer().stretchHistogram(imp, 0.0);
                imp.updateAndDraw();
            }
            IJ.showProgress(1.0);
        }

        private void doInverseTransform(FHT fht, ImageProcessor ip)
        {
            showStatus("Inverse transform");
            fht.inverseTransform();
            fht.resetMinAndMax();
            fht.setRoi(rect.X, rect.Y, rect.Width, rect.Height);
            ImageProcessor ip2 = fht.crop();
            int bitDepth = fht.originalBitDepth > 0 ? fht.originalBitDepth : imp.getBitDepth();
            switch (bitDepth)
            {
                case 8: ip2 = ip2.convertToByte(true); break;
                case 16: ip2 = ip2.convertToShort(true); break;
                case 24:
                    showStatus("Setting brightness");
                    fht.rgb.setBrightness((FloatProcessor)ip2);
                    ip2 = fht.rgb;
                    fht.rgb = null;
                    break;
                case 32: break;
            }
            ip.insert(ip2, 0, 0);
        }

        private FHT newFHT(ImageProcessor ip)
        {
            int width = ip.getWidth();
            int height = ip.getHeight();
            originalWidth = width;
            originalHeight = height;
            int maxN = Math.Max(width, height);
            int size = 2;
            while (size < 1.5 * maxN) size *= 2;
            rect = new Rectangle(
                (int)Math.Round((size - width) / 2.0),
                (int)Math.Round((size - height) / 2.0),
                width,
                height);
            FFTFilter fftFilter = new FFTFilter();
            FHT fht;
            if (ip is ColorProcessor cp)
            {
                showStatus("Extracting brightness");
                ImageProcessor ip2 = cp.getBrightness();
                fht = new FHT(fftFilter.tileMirror(ip2, size, size, rect.X, rect.Y));
                fht.rgb = (ColorProcessor)ip.duplicate();
            }
            else
                fht = new FHT(fftFilter.tileMirror(ip, size, size, rect.X, rect.Y));
            fht.originalWidth = originalWidth;
            fht.originalHeight = originalHeight;
            fht.originalBitDepth = imp.getBitDepth();
            return fht;
        }

        private void showStatus(string msg)
        {
            if (stackSize > 1)
                IJ.ShowStatus("FFT: " + slice + "/" + stackSize);
            else
                IJ.ShowStatus(msg);
        }

        private void customFilter(FHT fht)
        {
            showStatus("Filtering");
            fht.swapQuadrants(filter);
            float[] fhtPixels = (float[])fht.getPixels();
            bool isFloat = filter.getBitDepth() == 32;
            for (int i = 0; i < fhtPixels.Length; i++)
            {
                if (isFloat)
                    fhtPixels[i] = fhtPixels[i] * filter.getf(i);
                else
                    fhtPixels[i] = (float)(fhtPixels[i] * (filter.get(i) / 255.0));
            }
            fht.swapQuadrants(filter);
        }

        private ImageProcessor getFilter()
        {
            int[] wList = WindowManager.getIDList();
            if (wList == null || wList.Length < 2)
            {
                IJ.error("FFT", "A filter (as an open image) is required.");
                return null;
            }
            string[] titles = new string[wList.Length];
            for (int i = 0; i < wList.Length; i++)
            {
                ImagePlus winImp = WindowManager.getImage(wList[i]);
                titles[i] = winImp != null ? winImp.getTitle() : "";
            }
            if (filterIndex < 0 || filterIndex >= titles.Length)
                filterIndex = 1;
            GenericDialog gd = new GenericDialog("FFT Filter");
            gd.addChoice("Filter:", titles, titles[filterIndex]);
            if (stackSize > 1)
                gd.addCheckbox("Process entire stack", processStack);
            gd.showDialog();
            if (gd.wasCanceled())
                return null;
            filterIndex = gd.getNextChoiceIndex();
            if (stackSize > 1)
                processStack = gd.getNextBoolean();
            ImagePlus filterImp = WindowManager.getImage(wList[filterIndex]);
            if (filterImp == imp)
            {
                IJ.error("FFT", "The filter cannot be the same as the image being filtered.");
                return null;
            }
            if (filterImp.getStackSize() > 1)
            {
                IJ.error("FFT", "The filter cannot be a stack.");
                return null;
            }
            ImageProcessor fIp = filterImp.getProcessor();
            if (fIp != null && fIp.getBitDepth() != 32)
                fIp = fIp.convertToByte(true);
            return fIp;
        }

        private ImageProcessor resizeFilter(ImageProcessor ip, int maxN)
        {
            int width = ip.getWidth();
            int height = ip.getHeight();
            if (width == maxN && height == maxN)
                return ip;
            showStatus("Scaling filter to " + maxN + "x" + maxN);
            return ip.resize(maxN, maxN);
        }
    }
}
