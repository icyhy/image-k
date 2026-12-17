using System;
using System.Threading;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Implements the Plugins/Utilities/Run Benchmark command when
        the current image is 512x512 and RGB. */
    public class Benchmark : BasePlugInFilter
    {
        private ImagePlus? imp;
        private bool showUpdates = true;
        private int counter;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            counter = 0;
            return DOES_ALL + NO_CHANGES + SNAPSHOT;
        }

        public override void run(ImageProcessor ip)
        {
            ThreadPriority prevPriority = Thread.CurrentThread.Priority;
            try
            {
                try { Thread.CurrentThread.Priority = ThreadPriority.Lowest; } catch { }
                ip.setInterpolate(false);
                for (int i = 0; i < 4; i++)
                {
                    ip.invert();
                    updateScreen(imp);
                }
                for (int i = 0; i < 4; i++)
                {
                    ip.flipVertical();
                    updateScreen(imp);
                }
                ip.flipHorizontal(); updateScreen(imp);
                ip.flipHorizontal(); updateScreen(imp);
                for (int i = 0; i < 6; i++)
                {
                    ip.smooth();
                    updateScreen(imp);
                }
                ip.reset();
                for (int i = 0; i < 6; i++)
                {
                    ip.sharpen();
                    updateScreen(imp);
                }
                ip.reset();
                ip.smooth(); updateScreen(imp);
                ip.findEdges(); updateScreen(imp);
                ip.invert(); updateScreen(imp);
                ip.autoThreshold(); updateScreen(imp);
                ip.reset();
                ip.medianFilter(); updateScreen(imp);
                for (int i = 0; i < 360; i += 15)
                {
                    ip.reset();
                    ip.rotate(i);
                    updateScreen(imp);
                }
                double scale = 1.5;
                for (int i = 0; i < 8; i++)
                {
                    ip.reset();
                    ip.scale(scale, scale);
                    updateScreen(imp);
                    scale *= 1.5;
                }
                for (int i = 0; i < 12; i++)
                {
                    ip.reset();
                    scale /= 1.5;
                    ip.scale(scale, scale);
                    updateScreen(imp);
                }
                ip.reset();
                updateScreen(imp);
            }
            finally
            {
                try { Thread.CurrentThread.Priority = prevPriority; } catch { }
            }
        }

        public int getCounter() => counter;

        private void updateScreen(ImagePlus? image)
        {
            if (showUpdates && image != null && image.getWindow() != null)
                image.updateAndDraw();
            IJ.ShowStatus((counter++) + "/72");
        }
    }
}
