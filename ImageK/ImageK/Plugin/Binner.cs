using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Transform/Bin command.
     * It reduces the size of an image or stack by binning groups of
     * pixels of user-specified sizes. The resulting pixel can be
     * calculated as average, median, maximum or minimum.
     */
    public class Binner : PlugIn
    {
        public static int AVERAGE = 0, MEDIAN = 1, MIN = 2, MAX = 3, SUM = 4;
        private static readonly string[] methods = { "Average", "Median", "Min", "Max", "Sum" };
        private int xshrink = 2, yshrink = 2, zshrink = 1;
        private int method = AVERAGE;
        private float maxValue;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            if (!showDialog(imp))
                return;
            if (imp.getStackSize() == 1)
                Undo.setup(Undo.TYPE_CONVERSION, imp);
            imp.startTiming();
            ImagePlus imp2 = shrink(imp, xshrink, yshrink, zshrink, method);
            IJ.ShowTime(imp, imp.getStartTime(), "", imp.getStackSize());
            if (!imp2.isHyperStack())
                imp.setStack(imp2.getStack());
            imp.setCalibration(imp2.getCalibration());
            if (zshrink > 1)
                imp.setSlice(1);
        }

        public ImagePlus shrink(ImagePlus imp, int xshrink, int yshrink, int zshrink, int method)
        {
            this.xshrink = Math.Max(1, xshrink);
            this.yshrink = Math.Max(1, yshrink);
            this.zshrink = Math.Max(1, zshrink);
            int w = Math.Max(1, imp.getWidth() / this.xshrink);
            int h = Math.Max(1, imp.getHeight() / this.yshrink);
            ColorModel cm = imp.createLut().getColorModel();
            ImageStack stack = imp.getStack();
            ImageStack stack2 = new ImageStack(w, h, cm);
            int d = stack.size();
            if (method == SUM)
            {
                int bitDepth = imp.getBitDepth();
                if (bitDepth == 8)
                    maxValue = 255;
                else if (bitDepth == 16)
                    maxValue = 65535;
                else
                    maxValue = 0;
            }
            for (int z = 1; z <= d; z++)
            {
                IJ.showProgress(z, d);
                ImageProcessor ip = stack.getProcessor(z);
                if (ip.isInvertedLut())
                    ip.invert();
                ImageProcessor ip2 = shrink(ip, method);
                if (ip.isInvertedLut())
                    ip2.invert();
                stack2.addSlice(stack.getSliceLabel(z), ip2);
            }
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            if (this.zshrink > 1)
            {
                if (imp.isHyperStack())
                {
                    if (channels > 1 && (slices == 1 || frames == 1))
                    {
                        imp.setStack(stack2);
                        ImagePlus[] images = ChannelSplitter.split(imp);
                        for (int i = 0; i < images.Length; i++)
                        {
                            ImageStack tstack = shrinkZ(images[i].getStack(), this.zshrink);
                            images[i].setStack(tstack);
                        }
                        ImagePlus img = RGBStackMerge.mergeChannels(images, false);
                        stack2 = img.getStack();
                        if (slices > 1) slices /= this.zshrink;
                        if (frames > 1) frames /= this.zshrink;
                    }
                }
                else
                {
                    stack2 = shrinkZ(stack2, this.zshrink);
                }
            }
            ImagePlus imp2;
            if (imp.isHyperStack())
            {
                imp2 = imp;
                imp2.setStack(stack2, channels, slices, frames);
            }
            else
            {
                imp2 = imp.createImagePlus();
                imp2.setStack("Reduced " + imp.getShortTitle(), stack2);
            }
            Calibration cal2 = imp2.getCalibration();
            if (cal2.scaled())
            {
                cal2.pixelWidth *= this.xshrink;
                cal2.pixelHeight *= this.yshrink;
                cal2.pixelDepth *= this.zshrink;
            }
            if (method == SUM && imp2.getBitDepth() > 8)
            {
                ImageProcessor ip = imp2.getProcessor();
                ip.setMinAndMax(ip.getMin(), ip.getMax() * this.xshrink * this.yshrink * this.zshrink);
            }
            return imp2;
        }

        private ImageStack shrinkZ(ImageStack stack, int zshrink)
        {
            int w = stack.getWidth();
            int h = stack.getHeight();
            int d = stack.size();
            int d2 = Math.Max(1, d / zshrink);
            ImageStack stack2 = new ImageStack(w, h, stack.getColorModel());
            for (int z = 1; z <= d2; z++)
                stack2.addSlice(stack.getProcessor(z).duplicate());
            if (method == MEDIAN)
                method = AVERAGE;
            bool rgb = stack.getBitDepth() == 24;
            ImageProcessor ip = rgb ? (ImageProcessor)new ColorProcessor(d, h) : new FloatProcessor(d, h);
            for (int x = 0; x < w; x++)
            {
                IJ.showProgress(x + 1, w);
                for (int y = 0; y < h; y++)
                {
                    for (int z = 0; z < d; z++)
                    {
                        float value = (float)stack.getVoxel(x, y, z);
                        ip.setf(z, y, value);
                    }
                }
                ImageProcessor ip2 = shrink(ip, zshrink, 1, method);
                for (int x2 = 0; x2 < d2; x2++)
                {
                    for (int y2 = 0; y2 < h; y2++)
                        stack2.setVoxel(x, y2, x2, ip2.getf(x2, y2));
                }
            }
            return stack2;
        }

        public ImageProcessor shrink(ImageProcessor ip, int xshrink, int yshrink, int method)
        {
            this.xshrink = Math.Max(1, xshrink);
            this.yshrink = Math.Max(1, yshrink);
            return shrink(ip, method);
        }

        private ImageProcessor shrink(ImageProcessor ip, int method)
        {
            if (method < 0 || method >= methods.Length)
                method = AVERAGE;
            int w = Math.Max(1, ip.getWidth() / xshrink);
            int h = Math.Max(1, ip.getHeight() / yshrink);
            ImageProcessor ip2 = ip.createProcessor(w, h);
            if (ip is ColorProcessor cp)
                return shrinkRGB(cp, (ColorProcessor)ip2, method);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (method == AVERAGE)
                        ip2.setf(x, y, getAverage(ip, x, y));
                    else if (method == MEDIAN)
                        ip2.setf(x, y, getMedian(ip, x, y));
                    else if (method == MIN)
                        ip2.setf(x, y, getMin(ip, x, y));
                    else if (method == MAX)
                        ip2.setf(x, y, getMax(ip, x, y));
                    else if (method == SUM)
                        ip2.setf(x, y, getSum(ip, x, y));
                }
            }
            return ip2;
        }

        private ImageProcessor shrinkRGB(ColorProcessor cp, ColorProcessor cp2, int method)
        {
            ByteProcessor bp = cp.getChannel(1, null);
            cp2.setChannel(1, (ByteProcessor)shrink(bp, method));
            cp2.setChannel(2, (ByteProcessor)shrink(cp.getChannel(2, bp), method));
            cp2.setChannel(3, (ByteProcessor)shrink(cp.getChannel(3, bp), method));
            return cp2;
        }

        private float getAverage(ImageProcessor ip, int x, int y)
        {
            float sum = 0;
            for (int y2 = 0; y2 < yshrink; y2++)
                for (int x2 = 0; x2 < xshrink; x2++)
                    sum += ip.getf(x * xshrink + x2, y * yshrink + y2);
            return sum / (xshrink * yshrink);
        }

        private float getMedian(ImageProcessor ip, int x, int y)
        {
            int shrinksize = xshrink * yshrink;
            float[] pixels = new float[shrinksize];
            int p = 0;
            for (int y2 = 0; y2 < yshrink; y2++)
                for (int x2 = 0; x2 < xshrink; x2++)
                    pixels[p++] = ip.getf(x * xshrink + x2, y * yshrink + y2);
            Array.Sort(pixels);
            return pixels[(shrinksize - 1) / 2];
        }

        private float getMin(ImageProcessor ip, int x, int y)
        {
            float min = float.MaxValue;
            for (int y2 = 0; y2 < yshrink; y2++)
            {
                for (int x2 = 0; x2 < xshrink; x2++)
                {
                    float pixel = ip.getf(x * xshrink + x2, y * yshrink + y2);
                    if (pixel < min) min = pixel;
                }
            }
            return min;
        }

        private float getMax(ImageProcessor ip, int x, int y)
        {
            float max = -float.MaxValue;
            for (int y2 = 0; y2 < yshrink; y2++)
            {
                for (int x2 = 0; x2 < xshrink; x2++)
                {
                    float pixel = ip.getf(x * xshrink + x2, y * yshrink + y2);
                    if (pixel > max) max = pixel;
                }
            }
            return max;
        }

        private float getSum(ImageProcessor ip, int x, int y)
        {
            float sum = 0;
            for (int y2 = 0; y2 < yshrink; y2++)
                for (int x2 = 0; x2 < xshrink; x2++)
                    sum += ip.getf(x * xshrink + x2, y * yshrink + y2);
            if (maxValue > 0f && sum > maxValue)
                sum = maxValue;
            return sum;
        }

        private bool showDialog(ImagePlus imp)
        {
            bool stack = imp.getStackSize() > 1;
            if (imp.isComposite() && imp.getNChannels() == imp.getStackSize())
                stack = false;
            GenericDialog gd = new GenericDialog("Image Shrink");
            gd.addNumericField("X shrink factor:", xshrink, 0);
            gd.addNumericField("Y shrink factor:", yshrink, 0);
            if (stack)
                gd.addNumericField("Z shrink factor:", zshrink, 0);
            if (method < 0 || method >= methods.Length)
                method = 0;
            gd.addChoice("Bin Method: ", methods, methods[method]);
            if (imp.getStackSize() == 1)
            {
                gd.setInsets(5, 0, 0);
                gd.addMessage("This command supports Undo", null, Color.DarkGray);
            }
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            xshrink = (int)gd.getNextNumber();
            yshrink = (int)gd.getNextNumber();
            if (stack)
                zshrink = (int)gd.getNextNumber();
            method = gd.getNextChoiceIndex();
            if (method < 0) method = AVERAGE;
            return true;
        }
    }
}
