using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Stacks/Tools/Reduce command. */
    public class StackReducer : PlugIn
    {
        ImagePlus imp;
        private static int factor = 2;
        private bool hyperstack, reduceSlices;

        public void run(string arg)
        {
            imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            ImageStack stack = imp.getStack();
            int size = stack.size();
            if (size == 1 || (imp.getNChannels() == size && imp.isComposite()))
            {
                IJ.error("Stack or hyperstack required");
                return;
            }
            if (!showDialog(stack))
                return;
            if (factor < 2)
                return;
            if (!hyperstack && (stack is VirtualStack vs))
            {
                int previousSize = stack.size();
                vs.reduce(factor);
                if (stack.size() < previousSize)
                    return;
            }
            if (hyperstack)
                reduceHyperstack(imp, factor, reduceSlices);
            else
                reduceStack(imp, factor);
        }

        public bool showDialog(ImageStack stack)
        {
            hyperstack = imp.isHyperStack();
            bool showCheckbox = false;
            if (hyperstack && imp.getNSlices() > 1 && imp.getNFrames() > 1)
                showCheckbox = true;
            else if (hyperstack && imp.getNSlices() > 1)
                reduceSlices = true;
            GenericDialog gd = new GenericDialog("Reduce Size");
            gd.addNumericField("Reduction Factor:", factor, 0);
            if (showCheckbox)
                gd.addCheckbox("Reduce in Z-Dimension", false);
            gd.showDialog();
            if (gd.wasCanceled()) return false;
            factor = (int)gd.getNextNumber();
            if (showCheckbox)
                reduceSlices = gd.getNextBoolean();
            return true;
        }

        public void reduceStack(ImagePlus imp, int factor)
        {
            if (factor < 1) factor = 1;
            ImageStack stack = imp.getStack();
            bool virtualStack = stack.isVirtual();
            int n = stack.size();
            ImageStack stack2 = new ImageStack(stack.getWidth(), stack.getHeight(), stack.getColorModel());
            for (int i = 1; i <= n; i += factor)
            {
                if (virtualStack) IJ.showProgress(i, n);
                stack2.addSlice(stack.getSliceLabel(i), stack.getProcessor(i));
            }
            imp.setStack(null, stack2);
            if (virtualStack)
            {
                IJ.showProgress(1.0);
                imp.setTitle(imp.getTitle());
            }
            Calibration cal = imp.getCalibration();
            if (cal.scaled()) cal.pixelDepth *= factor;
        }

        public void reduceHyperstack(ImagePlus imp, int factor, bool reduceSlices)
        {
            if (factor < 1) factor = 1;
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            int zfactor = reduceSlices ? factor : 1;
            int tfactor = reduceSlices ? 1 : factor;
            ImageStack stack = imp.getStack();
            ImageStack stack2 = new ImageStack(imp.getWidth(), imp.getHeight(), stack.getColorModel());
            bool virtualStack = stack.isVirtual();
            int slices2 = slices / zfactor + ((slices % zfactor) != 0 ? 1 : 0);
            int frames2 = frames / tfactor + ((frames % tfactor) != 0 ? 1 : 0);
            int n = channels * slices2 * frames2;
            for (int t = 1; t <= frames; t += tfactor)
            {
                for (int z = 1; z <= slices; z += zfactor)
                {
                    for (int c = 1; c <= channels; c++)
                    {
                        int i = imp.getStackIndex(c, z, t);
                        IJ.showProgress(i, n);
                        ImageProcessor ip = stack.getProcessor(i);
                        stack2.addSlice(stack.getSliceLabel(i), ip);
                    }
                }
            }
            imp.setStack(stack2, channels, slices2, frames2);
            Calibration cal = imp.getCalibration();
            if (cal.scaled()) cal.pixelDepth *= zfactor;
            if (virtualStack) imp.setTitle(imp.getTitle());
            IJ.showProgress(1.0);
        }
    }
}
