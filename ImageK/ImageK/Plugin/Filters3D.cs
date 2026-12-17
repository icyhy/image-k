using System;
using System.Threading;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /*
     * This plugin implements most of the 3D filters in the Process/Filters submenu.
     * @author Thomas Boudier
     */
    public class Filters3D : PlugIn
    {
        public const int MEAN = 10, MEDIAN = 11, MIN = 12, MAX = 13, VAR = 14, MAXLOCAL = 15;
        private static float xradius = 2, yradius = 2, zradius = 2;

        public void run(string arg)
        {
            if (arg == null)
                return;
            string name;
            int filterType;
            if (arg.Equals("mean"))
            {
                name = "3D Mean";
                filterType = MEAN;
            }
            else if (arg.Equals("median"))
            {
                name = "3D Median";
                filterType = MEDIAN;
            }
            else if (arg.Equals("min"))
            {
                name = "3D Minimum";
                filterType = MIN;
            }
            else if (arg.Equals("max"))
            {
                name = "3D Maximum";
                filterType = MAX;
            }
            else if (arg.Equals("var"))
            {
                name = "3D Variance";
                filterType = VAR;
            }
            else
                return;

            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            if (imp.isComposite() && imp.getNChannels() == imp.getStackSize())
            {
                IJ.error(name, "Composite color images not supported");
                return;
            }
            if (!showDialog(name))
                return;
            imp.startTiming();
            run(imp, filterType, xradius, yradius, zradius);
            IJ.ShowTime(imp, imp.getStartTime(), "", imp.getStackSize());
        }

        private static bool showDialog(string name)
        {
            GenericDialog gd = new GenericDialog(name);
            gd.addNumericField("X radius:", xradius, 1);
            gd.addNumericField("Y radius:", yradius, 1);
            gd.addNumericField("Z radius:", zradius, 1);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            xradius = (float)gd.getNextNumber();
            yradius = (float)gd.getNextNumber();
            zradius = (float)gd.getNextNumber();
            return true;
        }

        private static void run(ImagePlus imp, int filterType, float radX, float radY, float radZ)
        {
            if (imp.isHyperStack())
            {
                filterHyperstack(imp, filterType, radX, radY, radZ);
                return;
            }
            ImageStack res = filter(imp.getStack(), filterType, radX, radY, radZ);
            imp.setStack(res);
        }

        public static ImageStack filter(ImageStack stackorig, int filterType, float vx, float vy, float vz)
        {
            if (stackorig.getBitDepth() == 24)
                return filterRGB(stackorig, filterType, vx, vy, vz);

            ImageStack stack = stackorig;
            int width = stack.getWidth();
            int height = stack.getHeight();
            int depth = stack.size();
            ImageStack res = null;

            if (filterType == MEAN || filterType == MEDIAN || filterType == MIN || filterType == MAX || filterType == VAR)
            {
                res = filterType == VAR
                    ? ImageStack.create(width, height, depth, 32)
                    : ImageStack.create(width, height, depth, stackorig.getBitDepth());
                IJ.ShowStatus("3D filtering...");
                ImageStack outStack = res;
                int nCpus = Math.Max(1, Math.Min(depth, Prefs.getThreads()));
                int dec = (int)Math.Ceiling((double)depth / nCpus);
                int nextChunk = -1;
                Thread[] threads = new Thread[nCpus];
                for (int ithread = 0; ithread < threads.Length; ithread++)
                {
                    threads[ithread] = new Thread(() =>
                    {
                        StackProcessor processor = new StackProcessor(stack);
                        while (true)
                        {
                            int k = Interlocked.Increment(ref nextChunk);
                            if (k >= nCpus)
                                break;
                            processor.filter3D(outStack, vx, vy, vz, dec * k, dec * (k + 1), filterType);
                        }
                    });
                    threads[ithread].Start();
                }
                for (int ithread = 0; ithread < threads.Length; ithread++)
                    threads[ithread].Join();
            }
            return res;
        }

        private static void filterHyperstack(ImagePlus imp, int filterType, float vx, float vy, float vz)
        {
            if (imp.getNDimensions() > 4)
            {
                IJ.error("5D hyperstacks are currently not supported");
                return;
            }
            if (imp.getNChannels() == 1)
            {
                ImageStack stack = filter(imp.getStack(), filterType, vx, vy, vz);
                imp.setStack(stack);
                return;
            }
            ImagePlus[] channels = ChannelSplitter.split(imp);
            for (int i = 0; i < channels.Length; i++)
            {
                ImageStack stack = filter(channels[i].getStack(), filterType, vx, vy, vz);
                channels[i].setStack(stack);
            }
            ImagePlus imp2 = RGBStackMerge.mergeChannels(channels, false);
            imp.setImage(imp2);
            imp.setC(1);
        }

        private static ImageStack filterRGB(ImageStack rgbIn, int filterType, float vx, float vy, float vz)
        {
            ImageStack[] channels = ChannelSplitter.splitRGB(rgbIn, false);
            ImageStack red = filter(channels[0], filterType, vx, vy, vz);
            ImageStack green = filter(channels[1], filterType, vx, vy, vz);
            ImageStack blue = filter(channels[2], filterType, vx, vy, vz);
            return new RGBStackMerge().mergeStacks(rgbIn.getWidth(), rgbIn.getHeight(), rgbIn.size(), red, green, blue, false);
        }
    }
}
