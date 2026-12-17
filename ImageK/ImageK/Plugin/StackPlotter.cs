using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;

namespace ImageK.Plugin
{
    /**
     * This plugin implements the Image/Stacks/Plot XY Profile command,
     * generating a stack of plots with the same vertical scale.
     */
    public class StackPlotter : PlugIn
    {
        private int channel = 1;
        private int slice = 1;
        private int frame = 1;
        private int frames = 1;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            ImagePlus output = createPlotStack(imp);
            if (output == null)
                return;
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                output.Show();
            else
                WindowManager.setTempCurrentImage(output);
            output.setSlice(slice);
        }

        public ImagePlus createPlotStack(ImagePlus imp)
        {
            if (imp.getRoi() == null)
            {
                IJ.error("Stack Plotter", "Line or rectangular selection required");
                return null;
            }
            int dim = imp.getNDimensions();
            if (dim < 3)
            {
                IJ.error("Stack Plotter", "This plugin requires a stack");
                return null;
            }

            int length = 0;
            if (dim == 3)
                length = imp.getImageStackSize();
            bool plotFrames = true;
            if (dim > 3)
            {
                channel = imp.getChannel();
                slice = imp.getSlice();
                frame = imp.getFrame();
                length = frames = imp.getNFrames();
                if (dim == 4 && length == 1)
                {
                    plotFrames = false;
                    length = imp.getNSlices();
                }
            }
            else
            {
                slice = imp.getCurrentSlice();
            }

            ProfilePlot[] pPlot = new ProfilePlot[length];
            double ymin = 0;
            double ymax = 0;
            for (int i = 0; i < length; i++)
            {
                if (dim == 3)
                    imp.setPosition(i + 1);
                else
                {
                    if (plotFrames)
                        imp.setPosition(channel, slice, i + 1);
                    else
                        imp.setPosition(channel, i + 1, frame);
                }
                pPlot[i] = new ProfilePlot(imp);
                if (pPlot[i].getMin() < ymin) ymin = pPlot[i].getMin();
                if (pPlot[i].getMax() > ymax) ymax = pPlot[i].getMax();
            }

            double ppMin = ProfilePlot.getFixedMin();
            double ppMax = ProfilePlot.getFixedMax();
            ProfilePlot.setMinAndMax(ymin, ymax);
            try
            {
                Plot firstPlot = pPlot[0].getPlot();
                Size size = firstPlot.getSize();
                ImageStack stack = new ImageStack(size.Width, size.Height);
                for (int i = 0; i < length; i++)
                {
                    Plot plot = pPlot[i].getPlot();
                    stack.addSlice(plot.getProcessor());
                }
                ImagePlus output = new ImagePlus("Profile Plots", stack);
                if (dim == 3) imp.setPosition(slice);
                if (dim > 3) imp.setPosition(channel, slice, frame);
                return output;
            }
            finally
            {
                ProfilePlot.setMinAndMax(ppMin, ppMax);
            }
        }
    }
}
