using System;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements the "Stack to HyperStack", "RGB to HyperStack"
        and "HyperStack to Stack" commands. */
    public class HyperStackConverter : PlugIn
    {
        public const int CZT = 0, CTZ = 1, ZCT = 2, ZTC = 3, TCZ = 4, TZC = 5;
        const int C = 0, Z = 1, T = 2;
        static readonly string[] orders = { "xyczt(default)", "xyctz", "xyzct", "xyztc", "xytcz", "xytzc" };
        static int ordering = CZT;
        static bool splitRGB = true;

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("new"))
            {
                new HyperStackMaker().run("");
                return;
            }
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            if (arg.Equals("stacktohs"))
                convertStackToHS(imp);
            else if (arg.Equals("hstostack"))
                convertHSToStack(imp);
        }

        public static ImagePlus toHyperStack(ImagePlus imp, int c, int z, int t)
        {
            return toHyperStack(imp, c, z, t, null, null);
        }

        public static ImagePlus toHyperStack(ImagePlus imp, int c, int z, int t, string mode)
        {
            return toHyperStack(imp, c, z, t, null, mode);
        }

        public static ImagePlus toHyperStack(ImagePlus imp, int c, int z, int t, string order, string mode)
        {
            int n = imp.getStackSize();
            if (n == 1)
                throw new ArgumentException("Stack required");
            if (imp.getBitDepth() == 24 && "composite".Equals(mode, StringComparison.OrdinalIgnoreCase))
                mode = "color";
            if (c * z * t != n)
                throw new ArgumentException("C*Z*T not equal stack size");
            imp.setDimensions(c, z, t);
            if (order == null || order.Equals("default") || order.Equals("xyczt"))
                order = orders[0];
            int intOrder = CZT;
            for (int i = 0; i < orders.Length; i++)
            {
                if (order.Equals(orders[i], StringComparison.OrdinalIgnoreCase) ||
                    orders[i].IndexOf(order, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    intOrder = i;
                    break;
                }
            }
            if (intOrder != CZT && imp.getStack().isVirtual())
                reorderVirtualStack(imp, intOrder);
            else
                new HyperStackConverter().shuffle(imp, intOrder);
            ImagePlus imp2 = imp;
            int intMode = IJ.COMPOSITE;
            if (mode != null)
            {
                if (mode.Equals("color", StringComparison.OrdinalIgnoreCase))
                    intMode = IJ.COLOR;
                else if (mode.Equals("grayscale", StringComparison.OrdinalIgnoreCase))
                    intMode = IJ.GRAYSCALE;
            }
            if (c > 1)
            {
                LUT[] luts = imp.getLuts();
                if (luts != null && luts.Length < c)
                    luts = null;
                imp2 = new CompositeImage(imp, intMode);
                if (luts != null)
                    ((CompositeImage)imp2).setLuts(luts);
            }
            imp2.setOpenAsHyperStack(true);
            imp2.setOverlay(imp.getOverlay());
            return imp2;
        }

        public static void toStack(ImagePlus imp)
        {
            if (imp.isHyperStack() || imp.isComposite())
            {
                imp.setDimensions(1, imp.getStackSize(), 1);
                imp.setOpenAsHyperStack(false);
                imp.draw();
            }
        }

        private static void reorderVirtualStack(ImagePlus imp, int order)
        {
            if (!(imp.getStack() is VirtualStack vstack))
                return;
            int[] indexes = shuffleVirtual(imp, order);
            vstack.setIndexes(indexes);
        }

        private static int[] shuffleVirtual(ImagePlus imp, int order)
        {
            int n = imp.getStackSize();
            int nChannels = imp.getNChannels();
            int nSlices = imp.getNSlices();
            int nFrames = imp.getNFrames();
            int first = C, middle = Z, last = T;
            int nFirst = nChannels, nMiddle = nSlices, nLast = nFrames;
            switch (order)
            {
                case CTZ: first = C; middle = T; last = Z; nFirst = nChannels; nMiddle = nFrames; nLast = nSlices; break;
                case ZCT: first = Z; middle = C; last = T; nFirst = nSlices; nMiddle = nChannels; nLast = nFrames; break;
                case ZTC: first = Z; middle = T; last = C; nFirst = nSlices; nMiddle = nFrames; nLast = nChannels; break;
                case TCZ: first = T; middle = C; last = Z; nFirst = nFrames; nMiddle = nChannels; nLast = nSlices; break;
                case TZC: first = T; middle = Z; last = C; nFirst = nFrames; nMiddle = nSlices; nLast = nChannels; break;
            }
            int[] indexes1 = new int[n];
            int[] indexes2 = new int[n];
            for (int i = 0; i < n; i++)
            {
                indexes1[i] = i;
                indexes2[i] = i;
            }
            int[] index = new int[3];
            for (index[2] = 0; index[2] < nFrames; ++index[2])
            {
                for (index[1] = 0; index[1] < nSlices; ++index[1])
                {
                    for (index[0] = 0; index[0] < nChannels; ++index[0])
                    {
                        int dstIndex = index[0] + index[1] * nChannels + index[2] * nChannels * nSlices;
                        int srcIndex = index[first] + index[middle] * nFirst + index[last] * nFirst * nMiddle;
                        indexes1[dstIndex] = indexes2[srcIndex];
                    }
                }
            }
            return indexes1;
        }

        void convertStackToHS(ImagePlus imp)
        {
            int nChannels = imp.getNChannels();
            int nSlices = imp.getNSlices();
            int nFrames = imp.getNFrames();
            int stackSize = imp.getImageStackSize();
            if (stackSize == 1 && imp.getBitDepth() != 24)
            {
                IJ.error("Stack to HyperStack", "Stack required");
                return;
            }
            bool rgb = imp.getBitDepth() == 24;
            string[] modes = { "Composite", "Color", "Grayscale" };
            GenericDialog gd = new GenericDialog("Convert to HyperStack");
            gd.addChoice("Order:", orders, orders[ordering]);
            gd.addNumericField("Channels (c):", nChannels, 0);
            gd.addNumericField("Slices (z):", nSlices, 0);
            gd.addNumericField("Frames (t):", nFrames, 0);
            gd.addChoice("Display Mode:", modes, modes[1]);
            if (rgb)
            {
                gd.setInsets(15, 0, 0);
                gd.addCheckbox("Convert RGB to 3 Channel Hyperstack", splitRGB);
            }
            gd.showDialog();
            if (gd.wasCanceled()) return;
            ordering = gd.getNextChoiceIndex();
            if (ordering < 0) ordering = CZT;
            nChannels = (int)gd.getNextNumber();
            nSlices = (int)gd.getNextNumber();
            nFrames = (int)gd.getNextNumber();
            int mode = gd.getNextChoiceIndex();
            if (rgb)
                splitRGB = gd.getNextBoolean();
            if (rgb && splitRGB)
            {
                new Process.ImageConverter(imp).convertToRGBStack();
                imp.setOpenAsHyperStack(true);
                return;
            }
            if (rgb && nChannels > 1)
            {
                IJ.error("HyperStack Converter", "RGB stacks are limited to one channel");
                return;
            }
            if (nChannels * nSlices * nFrames != stackSize)
            {
                IJ.error("HyperStack Converter", "channels x slices x frames <> stack size");
                return;
            }
            imp.setDimensions(nChannels, nSlices, nFrames);
            if (ordering != CZT && imp.getStack().isVirtual())
                reorderVirtualStack(imp, ordering);
            else
                shuffle(imp, ordering);
            imp.setOpenAsHyperStack(true);
            if (imp.getWindow() != null)
            {
                if (Interpreter.isBatchMode())
                    imp.Show();
                else
                    new StackWindow(imp);
            }
        }

        public void shuffle(ImagePlus imp, int order)
        {
            int nChannels = imp.getNChannels();
            int nSlices = imp.getNSlices();
            int nFrames = imp.getNFrames();
            int first = C, middle = Z, last = T;
            int nFirst = nChannels, nMiddle = nSlices, nLast = nFrames;
            switch (order)
            {
                case CTZ: first = C; middle = T; last = Z; nFirst = nChannels; nMiddle = nFrames; nLast = nSlices; break;
                case ZCT: first = Z; middle = C; last = T; nFirst = nSlices; nMiddle = nChannels; nLast = nFrames; break;
                case ZTC: first = Z; middle = T; last = C; nFirst = nSlices; nMiddle = nFrames; nLast = nChannels; break;
                case TCZ: first = T; middle = C; last = Z; nFirst = nFrames; nMiddle = nChannels; nLast = nSlices; break;
                case TZC: first = T; middle = Z; last = C; nFirst = nFrames; nMiddle = nSlices; nLast = nChannels; break;
            }
            if (order != CZT)
            {
                ImageStack stack = imp.getImageStack();
                object[] images1 = stack.getImageArray();
                int total = nChannels * nSlices * nFrames;
                object[] images2 = new object[images1.Length];
                Array.Copy(images1, 0, images2, 0, images1.Length);
                string[] labels1 = stack.getSliceLabels();
                string[] labels2 = null;
                if (labels1 != null)
                {
                    labels2 = new string[labels1.Length];
                    Array.Copy(labels1, 0, labels2, 0, labels1.Length);
                }
                int[] index = new int[3];
                for (index[2] = 0; index[2] < nFrames; ++index[2])
                {
                    for (index[1] = 0; index[1] < nSlices; ++index[1])
                    {
                        for (index[0] = 0; index[0] < nChannels; ++index[0])
                        {
                            int dstIndex = index[0] + index[1] * nChannels + index[2] * nChannels * nSlices;
                            int srcIndex = index[first] + index[middle] * nFirst + index[last] * nFirst * nMiddle;
                            if (dstIndex < total && srcIndex < total)
                            {
                                images1[dstIndex] = images2[srcIndex];
                                stack.setPixels(images2[srcIndex], dstIndex + 1);
                                if (labels1 != null && dstIndex < labels1.Length && srcIndex < labels2.Length)
                                {
                                    labels1[dstIndex] = labels2[srcIndex];
                                    stack.setSliceLabel(labels2[srcIndex], dstIndex + 1);
                                }
                            }
                        }
                    }
                }
            }
        }

        void convertHSToStack(ImagePlus imp)
        {
            if (!(imp.isHyperStack() || imp.isComposite()))
                return;
            imp.setDimensions(1, imp.getStackSize(), 1);
            imp.setOpenAsHyperStack(false);
            if (imp.getWindow() != null)
                new StackWindow(imp);
        }
    }
}
