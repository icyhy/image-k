using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Color/Make Composite command. */
    public class CompositeConverter : PlugIn
    {
        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            if (imp.isComposite())
            {
                CompositeImage ci = (CompositeImage)imp;
                if (ci.getMode() != IJ.COMPOSITE)
                {
                    ci.setMode(IJ.COMPOSITE);
                    ci.updateAndDraw();
                }
                return;
            }
            int c = imp.getNChannels();
            int z = imp.getNSlices();
            int t = imp.getNFrames();
            bool threeSliceStack = imp.getStackSize() == 3 && z == 3;
            if (imp.getBitDepth() == 24)
            {
                ImageWindow win = imp.getWindow();
                int slice = imp.getCurrentSlice();
                ImagePlus imp2 = makeComposite(imp);
                if (IJ.GetInstance() != null || win != null)
                    imp2.Show();
                imp.changes = false;
                if (z * t == 1)
                {
                    imp.hide();
                    if (imp2.getWindow() != null)
                        WindowManager.setCurrentWindow(imp2.getWindow());
                }
                else
                {
                    if (arg != null && arg.Equals("color"))
                        ((CompositeImage)imp2).setMode(IJ.COLOR);
                    imp2.setSlice(slice);
                    imp.close();
                }
            }
            else if (c >= 2 || (IJ.MacroRunning() && c >= 1) || threeSliceStack)
            {
                if (threeSliceStack)
                {
                    imp.setDimensions(3, 1, 1);
                    ImageStack stack = imp.getStack();
                    stack.setSliceLabel("Red", 1);
                    stack.setSliceLabel("Green", 2);
                    stack.setSliceLabel("Blue", 3);
                }
                string[] modes = { "Composite", "Color", "Grayscale" };
                string mode = modes[0];
                if (c == 1 && z * t > 7)
                    mode = modes[2];
                GenericDialog gd = new GenericDialog("Make Composite");
                gd.addChoice("Display Mode:", modes, mode);
                gd.showDialog();
                if (gd.wasCanceled())
                    return;
                int index = gd.getNextChoiceIndex();
                CompositeImage ci = new CompositeImage(imp, index + 1);
                if (imp.getBitDepth() != 8)
                {
                    ci.reset();
                    ci.resetDisplayRanges();
                }
                ImageWindow win = imp.getWindow();
                imp.hide();
                if (IJ.GetInstance() != null || win != null)
                    ci.Show();
            }
            else
            {
                IJ.error("To create a composite, the current image must be\n a stack with at least 2 channels or be in RGB format.");
            }
        }

        public static ImagePlus makeComposite(ImagePlus imp)
        {
            if (imp != null && imp.getBitDepth() == 24)
                return convertRGBToComposite(imp);
            return null;
        }

        private static ImagePlus convertRGBToComposite(ImagePlus imp)
        {
            if (imp.getBitDepth() != 24)
                throw new ArgumentException("RGB image or stack required");
            if (imp.getStackSize() == 1)
                return new CompositeImage(imp, IJ.COMPOSITE);
            int width = imp.getWidth();
            int height = imp.getHeight();
            ImageStack stack1 = imp.getStack();
            int z = imp.getNSlices();
            int t = imp.getNFrames();
            int n = z * t;
            ImageStack stack2 = new ImageStack(width, height);
            for (int i = 0; i < n; i++)
            {
                ColorProcessor ip = (ColorProcessor)stack1.getProcessor(1);
                stack1.deleteSlice(1);
                byte[] R = new byte[width * height];
                byte[] G = new byte[width * height];
                byte[] B = new byte[width * height];
                ip.getRGB(R, G, B);
                stack2.addSlice(null, R);
                stack2.addSlice(null, G);
                stack2.addSlice(null, B);
            }
            ImagePlus imp2 = new ImagePlus(imp.getTitle(), stack2);
            imp2.setDimensions(3, z, t);
            return new CompositeImage(imp2, IJ.COMPOSITE);
        }
    }
}
