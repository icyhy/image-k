using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Stacks/Combine command. */
    public class StackCombiner : PlugIn
    {
        ImagePlus imp1;
        ImagePlus imp2;
        static bool vertical;

        public void run(string arg)
        {
            if (!showDialog())
                return;
            if (imp1 == null || imp2 == null || imp1.getBitDepth() != imp2.getBitDepth())
            {
                error();
                return;
            }
            if (lutsDiffer(imp1, imp2))
            {
                new Process.ImageConverter(imp1).convertToRGB();
                new Process.ImageConverter(imp2).convertToRGB();
            }
            int[] dim1 = imp1.getDimensions();
            int[] dim2 = imp2.getDimensions();
            bool isHyperStack1 = imp1.isHyperStack() || imp1.isComposite();
            if (imp1.isHyperStack() || imp2.isHyperStack())
            {
                if (dim1[2] != dim2[2] || dim1[3] != dim2[3] || dim1[4] != dim2[4])
                {
                    IJ.error("StackCombiner", "Hyperstacks must have identical CZT dimensions");
                    return;
                }
            }
            ImageStack stack1 = imp1.getStack();
            ImageStack stack2 = imp2.getStack();
            ImageStack stack3 = vertical ? combineVertically(stack1, stack2) : combineHorizontally(stack1, stack2);
            imp1.changes = false;
            imp1.close();
            imp2.changes = false;
            imp2.close();
            ImagePlus imp3 = imp1.createImagePlus();
            imp3.setStack(stack3);
            if (isHyperStack1)
                imp3.setDimensions(dim1[2], dim1[3], dim1[4]);
            imp3.setTitle("Combined Stacks");
            imp3.Show();
        }

        private static bool lutsDiffer(ImagePlus imp1, ImagePlus imp2)
        {
            if (imp1.getBitDepth() == 24 || imp2.getBitDepth() == 24)
                return false;
            return imp1.isInvertedLut() != imp2.isInvertedLut() || imp1.getType() != imp2.getType();
        }

        public ImageStack combineHorizontally(ImageStack stack1, ImageStack stack2)
        {
            int d1 = stack1.getSize();
            int d2 = stack2.getSize();
            int d3 = Math.Max(d1, d2);
            int w1 = stack1.getWidth();
            int h1 = stack1.getHeight();
            int w2 = stack2.getWidth();
            int h2 = stack2.getHeight();
            int w3 = w1 + w2;
            int h3 = Math.Max(h1, h2);
            ImageStack stack3 = new ImageStack(w3, h3, stack1.getColorModel());
            ImageProcessor ip = stack1.getProcessor(1);
            Color background = ToolBar.getBackgroundColor();
            for (int i = 1; i <= d3; i++)
            {
                IJ.showProgress((double)i / d3);
                ImageProcessor ip3 = ip.createProcessor(w3, h3);
                if (h1 != h2)
                {
                    ip3.setColor(background);
                    ip3.fill();
                }
                if (i <= d1)
                {
                    ip3.insert(stack1.getProcessor(1), 0, 0);
                    if (stack2 != stack1)
                        stack1.deleteSlice(1);
                }
                if (i <= d2)
                {
                    ip3.insert(stack2.getProcessor(1), w1, 0);
                    stack2.deleteSlice(1);
                }
                stack3.addSlice(null, ip3);
            }
            return stack3;
        }

        public ImageStack combineVertically(ImageStack stack1, ImageStack stack2)
        {
            int d1 = stack1.getSize();
            int d2 = stack2.getSize();
            int d3 = Math.Max(d1, d2);
            int w1 = stack1.getWidth();
            int h1 = stack1.getHeight();
            int w2 = stack2.getWidth();
            int h2 = stack2.getHeight();
            int w3 = Math.Max(w1, w2);
            int h3 = h1 + h2;
            ImageStack stack3 = new ImageStack(w3, h3, stack1.getColorModel());
            ImageProcessor ip = stack1.getProcessor(1);
            Color background = ToolBar.getBackgroundColor();
            for (int i = 1; i <= d3; i++)
            {
                IJ.showProgress((double)i / d3);
                ImageProcessor ip3 = ip.createProcessor(w3, h3);
                if (w1 != w2)
                {
                    ip3.setColor(background);
                    ip3.fill();
                }
                if (i <= d1)
                {
                    ip3.insert(stack1.getProcessor(1), 0, 0);
                    if (stack2 != stack1)
                        stack1.deleteSlice(1);
                }
                if (i <= d2)
                {
                    ip3.insert(stack2.getProcessor(1), 0, h1);
                    stack2.deleteSlice(1);
                }
                stack3.addSlice(null, ip3);
            }
            return stack3;
        }

        bool showDialog()
        {
            int[] wList = WindowManager.getIDList();
            if (wList == null || wList.Length < 2)
            {
                error();
                return false;
            }
            string[] titles = new string[wList.Length];
            for (int i = 0; i < wList.Length; i++)
            {
                ImagePlus imp = WindowManager.getImage(wList[i]);
                titles[i] = imp != null ? imp.getTitle() : "";
            }
            GenericDialog gd = new GenericDialog("Combiner");
            gd.addChoice("Stack1:", titles, titles[0]);
            gd.addChoice("Stack2:", titles, titles[1]);
            gd.addCheckbox("Combine vertically", false);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            int index1 = gd.getNextChoiceIndex();
            int index2 = gd.getNextChoiceIndex();
            if (index1 < 0 || index2 < 0) return false;
            imp1 = WindowManager.getImage(wList[index1]);
            imp2 = WindowManager.getImage(wList[index2]);
            vertical = gd.getNextBoolean();
            return true;
        }

        void error()
        {
            IJ.error("StackCombiner", "This command requires two stacks\nthat are the same data type.");
        }
    }
}
