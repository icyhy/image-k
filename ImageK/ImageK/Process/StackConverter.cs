using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;

namespace ImageK.Process
{
    /** This class does stack type conversions. */
    public class StackConverter
    {
        private ImagePlus imp;
        private int type, nSlices, width, height;

        public StackConverter(ImagePlus imp)
        {
            this.imp = imp;
            type = imp.getType();
            nSlices = imp.getStackSize();
            if (nSlices < 2)
                throw new ArgumentException("Stack required");
            width = imp.getWidth();
            height = imp.getHeight();
        }

        /** Converts this Stack to 8-bit grayscale. */
        public void convertToGray8()
        {
            ImageStack stack1 = imp.getStack();
            int currentSlice = imp.getCurrentSlice();
            ImageProcessor ip = imp.getProcessor();
            bool colorLut = ip.isColorLut();
            bool pseudoColorLut = colorLut && ip.isPseudoColorLut();
            bool composite = imp.isComposite();
            if (type == ImagePlus.GRAY8 && pseudoColorLut && !composite)
            {
                bool invertedLut = ip.isInvertedLut();
                ip.setColorModel(LookUpTable.createGrayscaleColorModel(invertedLut));
                stack1.setColorModel(ip.getColorModel());
                imp.updateAndDraw();
                return;
            }
            if (!composite && (type == ImagePlus.COLOR_RGB || type == ImagePlus.COLOR_256 || colorLut))
            {
                convertRGBToGray8();
                imp.setSlice(currentSlice);
                return;
            }
            if (Prefs.calibrateConversions && !composite && (type == ImagePlus.GRAY16 || type == ImagePlus.GRAY32))
            {
                if (type == ImagePlus.GRAY16 && imp.getCalibration().calibrated())
                    convertToGray32();
                ImageConverter.convertAndCalibrate(imp, "8-bit");
                return;
            }

            ImageStack stack2 = new ImageStack(width, height);
            string label;
            double min = ip.getMin();
            double max = ip.getMax();
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            LUT[] luts = composite ? ((CompositeImage)imp).getLuts() : null;
            bool scale = ImageConverter.getDoScaling();
            for (int i = 1; i <= nSlices; i++)
            {
                label = stack1.getSliceLabel(1);
                ip = stack1.getProcessor(1);
                stack1.deleteSlice(1);
                if (luts != null)
                {
                    int index = (i - 1) % luts.Length;
                    min = luts[index].min;
                    max = luts[index].max;
                }
                ip.setMinAndMax(min, max);
                stack2.addSlice(label, ip.convertToByte(scale));
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to 8-bits: " + i + "/" + nSlices);
                }
            }
            imp.setStack(null, stack2);
            imp.setCalibration(imp.getCalibration()); //update calibration
            if (composite && luts != null)
            {
                if (scale)
                {
                    for (int i = 0; i < luts.Length; i++)
                    {
                        luts[i].min = 0;
                        luts[i].max = 255;
                    }
                }
                ((CompositeImage)imp).setLuts(luts);
            }
            ImageConverter.record();
            imp.setSlice(currentSlice);
            IJ.showProgress(1.0);
        }

        /** Converts an RGB or 8-bit color stack to 8-bit grayscale. */
        void convertRGBToGray8()
        {
            ImageStack stack1 = imp.getStack();
            if (stack1 is PlotVirtualStack pvs)
            {
                pvs.setBitDepth(8);
                imp.setStack(stack1);
                return;
            }
            ImageStack stack2 = new ImageStack(width, height);
            ImageProcessor ip;
            string label;
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            for (int i = 1; i <= nSlices; i++)
            {
                label = stack1.getSliceLabel(1);
                ip = stack1.getProcessor(1);
                stack1.deleteSlice(1);
                if (ip is ByteProcessor)
                    ip = new ColorProcessor(ip.createImage());
                bool scale = ImageConverter.getDoScaling();
                stack2.addSlice(label, ip.convertToByte(scale));
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to 8-bits: " + i + "/" + nSlices);
                }
            }
            imp.setStack(null, stack2);
            IJ.showProgress(1.0);
        }

        /** Converts this Stack to 16-bit grayscale. */
        public void convertToGray16()
        {
            if (type == ImagePlus.GRAY16)
                return;
            if (!(type == ImagePlus.GRAY8 || type == ImagePlus.GRAY32))
                throw new ArgumentException("Unsupported conversion");
            if (Prefs.calibrateConversions && imp.getNChannels() == 1 && type == ImagePlus.GRAY32)
            {
                ImageConverter.convertAndCalibrate(imp, "16-bit");
                return;
            }
            ImageProcessor ip = imp.getProcessor();
            double min = ip.getMin();
            double max = ip.getMax();
            ImageStack stack1 = imp.getStack();
            ImageStack stack2 = new ImageStack(width, height);
            int channels = imp.getNChannels();
            LUT[] luts = channels > 1 ? imp.getLuts() : null;
            if (luts != null && luts.Length != channels)
                luts = null;
            string label;
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            bool scale = type == ImagePlus.GRAY32 && ImageConverter.getDoScaling();
            ImageProcessor ip1, ip2;
            for (int i = 1; i <= nSlices; i++)
            {
                label = stack1.getSliceLabel(1);
                ip1 = stack1.getProcessor(1);
                if (luts != null)
                {
                    int index = (i - 1) % luts.Length;
                    min = luts[index].min;
                    max = luts[index].max;
                }
                ip1.setMinAndMax(min, max);
                ip2 = ip1.convertToShort(scale);
                stack1.deleteSlice(1);
                stack2.addSlice(label, ip2);
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to 16-bits: " + i + "/" + nSlices);
                }
            }
            IJ.showProgress(1.0);
            imp.setStack(null, stack2);
            if (imp.isComposite() && luts != null)
            {
                if (scale)
                {
                    for (int i = 0; i < luts.Length; i++)
                    {
                        luts[i].min = 0;
                        luts[i].max = 65535;
                    }
                }
                ((CompositeImage)imp).setLuts(luts);
                imp.updateAndDraw();
            }
            else if (scale)
                imp.setDisplayRange(0, 65535);
        }

        /** Converts this Stack to 32-bit (float) grayscale. */
        public void convertToGray32()
        {
            if (type == ImagePlus.GRAY32)
                return;
            if (!(type == ImagePlus.GRAY8 || type == ImagePlus.GRAY16 || type == ImagePlus.COLOR_RGB))
                throw new ArgumentException("Unsupported conversion");
            ImageStack stack1 = imp.getStack();
            ImageStack stack2 = new ImageStack(width, height);
            string label;
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            ImageProcessor ip1, ip2;
            Calibration cal = imp.getCalibration();
            double min = imp.getDisplayRangeMin();
            double max = imp.getDisplayRangeMax();
            int channels = imp.getNChannels();
            LUT[] luts = channels > 1 ? imp.getLuts() : null;
            if ((luts != null && luts.Length != channels) || cal.calibrated())
                luts = null;
            for (int i = 1; i <= nSlices; i++)
            {
                label = stack1.getSliceLabel(1);
                ip1 = stack1.getProcessor(1);
                ip1.setCalibrationTable(cal.getCTable());
                ip2 = ip1.convertToFloat();
                stack1.deleteSlice(1);
                stack2.addSlice(label, ip2);
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to 32-bits: " + i + "/" + nSlices);
                }
            }
            IJ.showProgress(1.0);
            imp.setStack(null, stack2);
            imp.setCalibration(imp.getCalibration()); //update calibration
            if (type == ImagePlus.COLOR_RGB)
            {
                imp.resetDisplayRange();
                imp.updateAndDraw();
            }
            if (imp.isHyperStack() && luts != null)
                ((CompositeImage)imp).setLuts(luts);
            else if (!cal.calibrated())
                imp.setDisplayRange(min, max);
        }

        /** Converts the Stack to RGB. */
        public void convertToRGB()
        {
            int z = imp.getNSlices();
            int t = imp.getNFrames();
            if (imp.isComposite())
            {
                Plugin.RGBStackConverter.convertToRGB(imp);
                return;
            }
            ImageStack stack1 = imp.getStack();
            if (stack1 is PlotVirtualStack pvs)
            {
                pvs.setBitDepth(24);
                imp.setStack(stack1);
                return;
            }
            ImageStack stack2 = new ImageStack(width, height);
            string label;
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            ImageProcessor ip1, ip2;
            for (int i = 1; i <= nSlices; i++)
            {
                label = stack1.getSliceLabel(i);
                ip1 = stack1.getProcessor(i);
                ip2 = ip1.convertToRGB();
                stack2.addSlice(label, ip2);
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to RGB: " + i + "/" + nSlices);
                }
            }
            IJ.showProgress(1.0);
            imp.setStack(null, stack2);
            imp.setDimensions(1, z, t);
            imp.setCalibration(imp.getCalibration()); //update calibration
        }

        /** Converts the stack (which must be RGB) to a 3 channel (red, green and blue) hyperstack. */
        public void convertToRGBHyperstack()
        {
            if (type != ImagePlus.COLOR_RGB)
                throw new ArgumentException("RGB stack required");
            ImagePlus prevTemp = WindowManager.getTempCurrentImage();
            WindowManager.setTempCurrentImage(imp);
            try
            {
                new CompositeConverter().run("composite");
            }
            finally
            {
                WindowManager.setTempCurrentImage(prevTemp);
            }
        }

        /** Converts the stack (which must be RGB) to a 3 channel (hue, saturation and brightness) hyperstack. */
        public void convertToHSBHyperstack()
        {
            if (type != ImagePlus.COLOR_RGB)
                throw new ArgumentException("RGB stack required");
            ImageStack stack1 = imp.getStack();
            ImageStack stack2 = new ImageStack(width, height);
            int nSlices = stack1.getSize();
            Calibration cal = imp.getCalibration();
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            for (int i = 1; i <= nSlices; i++)
            {
                string label = stack1.getSliceLabel(i);
                ColorProcessor cp = (ColorProcessor)stack1.getProcessor(i);
                ImageStack stackHSB = cp.getHSBStack();
                stack2.addSlice(label, stackHSB.getProcessor(1));
                stack2.addSlice(label, stackHSB.getProcessor(2));
                stack2.addSlice(label, stackHSB.getProcessor(3));
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to HSB: " + i + "/" + nSlices);
                }
            }
            IJ.showProgress(1.0);
            imp.setStack(null, stack2);
            imp.setProp("HSB_Stack", "true");
            imp.setCalibration(cal);
            imp.setDimensions(3, nSlices, 1);
        }

        /** Converts the stack (which must be RGB) to a 3 channel (hue, saturation and brightness) 32-bit hyperstack. */
        public void convertToHSB32Hyperstack()
        {
            if (type != ImagePlus.COLOR_RGB)
                throw new ArgumentException("RGB stack required");
            ImageStack stack1 = imp.getStack();
            ImageStack stack2 = new ImageStack(width, height);
            int nSlices = stack1.getSize();
            Calibration cal = imp.getCalibration();
            int inc = nSlices / 20;
            if (inc < 1) inc = 1;
            for (int i = 1; i <= nSlices; i++)
            {
                string label = stack1.getSliceLabel(i);
                ColorProcessor cp = (ColorProcessor)stack1.getProcessor(i);
                ImageStack stackHSB = cp.getHSB32Stack();
                stack2.addSlice(label, stackHSB.getProcessor(1));
                stack2.addSlice(label, stackHSB.getProcessor(2));
                stack2.addSlice(label, stackHSB.getProcessor(3));
                if ((i % inc) == 0)
                {
                    IJ.showProgress((double)i / nSlices);
                    IJ.ShowStatus("Converting to HSB: " + i + "/" + nSlices);
                }
            }
            IJ.showProgress(1.0);
            imp.setStack(null, stack2);
            imp.setCalibration(cal);
            imp.setDimensions(3, nSlices, 1);
        }

        /** Converts the stack (which must be RGB) to a 3 channel Lab hyperstack. */
        public void convertToLabHyperstack()
        {
            if (type != ImagePlus.COLOR_RGB)
                throw new ArgumentException("RGB stack required");
            if (imp != null)
                throw new ArgumentException("Stacks currently not supported");
        }

        /** Converts the stack to 8-bits indexed color. */
        public void convertToIndexedColor(int nColors)
        {
            if (type != ImagePlus.COLOR_RGB)
                throw new ArgumentException("RGB stack required");
            ImageStack stack = imp.getStack();
            int size = stack.size();
            ImageProcessor montage = new ColorProcessor(width * size, height);
            for (int i = 0; i < size; i++)
                montage.insert(stack.getProcessor(i + 1), i * width, 0);
            MedianCut mc = new MedianCut((ColorProcessor)montage);
            montage = mc.convertToByte(nColors);
            ImageStack stack2 = new ImageStack(width, height, montage.getColorModel());
            for (int i = 0; i < size; i++)
            {
                montage.setRoi(i * width, 0, width, height);
                ImageProcessor slice = montage.crop();
                slice.setColorModel(montage.getColorModel());
                stack2.addSlice(stack.getSliceLabel(i + 1), slice);
            }
            imp.setStack(null, stack2);
            imp.setTypeToColor256();
        }
    }
}
