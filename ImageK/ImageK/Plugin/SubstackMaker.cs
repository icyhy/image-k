using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Stacks/Tools/Make Substack command. */
    public class SubstackMaker : PlugIn
    {
        private static bool staticDelete;
        private bool delete;
        private static bool staticNoCreate;
        private bool noCreate;
        private bool methodCall;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            if (imp.isHyperStack() || imp.isComposite())
            {
                new SubHyperstackMaker().run("");
                return;
            }
            ImageStack stack = imp.getStack();
            int size1 = stack.size();
            string userInput = showDialog();
            if (userInput == null)
                return;
            ImagePlus imp2 = makeSubstack(imp, userInput);
            if (imp2 != null && !noCreate)
                imp2.Show();
            if (delete && stack.isVirtual() && stack.size() == size1)
                IJ.log("This virtual stack does not support delete: " + stack.GetType().Name);
        }

        public static ImagePlus run(ImagePlus imp, string rangeOrList)
        {
            SubstackMaker sm = new SubstackMaker();
            sm.delete = rangeOrList.Contains("delete ");
            sm.noCreate = rangeOrList.Contains("do_not ");
            if (sm.delete)
                rangeOrList = rangeOrList.Replace("delete ", "");
            if (sm.noCreate)
            {
                rangeOrList = rangeOrList.Replace("do_not ", "");
                sm.delete = true;
            }
            sm.methodCall = true;
            ImagePlus imp2 = sm.makeSubstack(imp, rangeOrList);
            return sm.delete ? imp : imp2;
        }

        public ImagePlus makeSubstack(ImagePlus imp, string userInput)
        {
            bool hasFrames = imp.getNFrames() == imp.getStackSize();
            string stackTitle = "Substack (" + userInput + ")";
            if (stackTitle.Length > 25)
            {
                int idxA = stackTitle.IndexOf(",", 18, StringComparison.Ordinal);
                int idxB = stackTitle.LastIndexOf(",", StringComparison.Ordinal);
                if (idxA >= 1 && idxB >= 1)
                    stackTitle = stackTitle.Substring(0, idxA) + ", ... " + stackTitle.Substring(idxB + 1);
            }
            ImagePlus imp2 = null;
            try
            {
                int idx1 = userInput.IndexOf('-');
                if (idx1 >= 1)
                {
                    string rngStart = userInput.Substring(0, idx1).Trim();
                    string rngEnd = userInput.Substring(idx1 + 1).Trim();
                    int first = int.Parse(rngStart);
                    int inc = 1;
                    int idx2 = rngEnd.IndexOf('-');
                    if (idx2 >= 1)
                    {
                        string rngEndAndInc = rngEnd;
                        rngEnd = rngEndAndInc.Substring(0, idx2).Trim();
                        string rngInc = rngEndAndInc.Substring(idx2 + 1).Trim();
                        inc = int.Parse(rngInc);
                    }
                    int last = int.Parse(rngEnd);
                    imp2 = stackRange(imp, first, last, inc, stackTitle);
                }
                else
                {
                    string[] parts = userInput.Split(',');
                    int count = parts.Length;
                    int[] numList = new int[count];
                    for (int i = 0; i < count; i++)
                        numList[i] = int.Parse(parts[i].Trim());
                    imp2 = stackList(imp, count, numList, stackTitle);
                }
            }
            catch (Exception)
            {
                IJ.showProgress(1, 1);
                IJ.error("Substack Maker", "Invalid input string:  \n \n  \"" + userInput + "\"");
            }
            if (hasFrames && imp2 != null)
                imp2.setDimensions(1, 1, imp2.getStackSize());
            return imp2;
        }

        string showDialog()
        {
            string options = Macro.GetOptions();
            bool isMacro = options != null;
            if (options != null && !options.Contains("slices="))
            {
                options = options.Replace("channels=", "slices=").Replace("frames=", "slices=");
                Macro.setOptions(options);
            }
            if (!isMacro)
            {
                delete = staticDelete;
                noCreate = staticNoCreate;
            }
            GenericDialog gd = new GenericDialog("Substack Maker");
            gd.setInsets(10, 45, 0);
            gd.addMessage("Enter a range (e.g. 2-14), a range with increment\n(e.g. 1-100-2) or a list (e.g. 7,9,25,27)", null, Color.DarkGray);
            gd.addStringField("Slices:", "", 40);
            gd.addCheckbox("Delete slices from original stack", delete);
            gd.addCheckbox("Do_not create substack", noCreate);
            gd.showDialog();
            if (gd.wasCanceled())
                return null;
            string userInput = gd.getNextString();
            delete = gd.getNextBoolean();
            noCreate = gd.getNextBoolean();
            if (noCreate)
                staticDelete = delete = true;
            if (!isMacro)
            {
                staticDelete = delete;
                staticNoCreate = noCreate;
            }
            return userInput;
        }

        ImagePlus stackList(ImagePlus imp, int count, int[] numList, string stackTitle)
        {
            ImageStack stack = imp.getStack();
            ImageStack stack2 = null;
            bool virtualStack = stack.isVirtual();
            double min = imp.getDisplayRangeMin();
            double max = imp.getDisplayRangeMax();
            Roi roi = imp.getRoi();
            bool dup = imp.getWindow() != null && !delete;
            for (int i = 0, j = 0; i < count; i++)
            {
                int currSlice = numList[i] - j;
                if (!noCreate)
                {
                    ImageProcessor ip2 = stack.getProcessor(currSlice);
                    ip2.setRoi(roi);
                    if (!methodCall || !delete)
                        ip2 = ip2.crop();
                    if (stack2 == null)
                        stack2 = new ImageStack(ip2.getWidth(), ip2.getHeight());
                    stack2.addSlice(stack.getSliceLabel(currSlice), dup ? ip2.duplicate() : ip2);
                }
                if (delete)
                {
                    stack.deleteSlice(currSlice);
                    j++;
                }
            }
            if (delete)
            {
                imp.setStack(stack);
                if (imp.getWindow() is StackWindow swin)
                    swin.updateSliceSelector();
            }
            if (stack2 == null)
                return null;
            ImagePlus impSubstack = imp.createImagePlus();
            impSubstack.setStack(stackTitle, stack2);
            if (virtualStack)
                impSubstack.setDisplayRange(min, max);
            return impSubstack;
        }

        ImagePlus stackRange(ImagePlus imp, int first, int last, int inc, string title)
        {
            ImageStack stack = imp.getStack();
            ImageStack stack2 = null;
            bool virtualStack = stack.isVirtual();
            double min = imp.getDisplayRangeMin();
            double max = imp.getDisplayRangeMax();
            Roi roi = imp.getRoi();
            bool showProgress = stack.size() > 400 || stack.isVirtual();
            bool dup = imp.getWindow() != null && !delete;
            for (int i = first, j = 0; i <= last; i += inc)
            {
                if (showProgress) IJ.showProgress(i, last);
                int currSlice = i - j;
                if (!noCreate)
                {
                    ImageProcessor ip2 = stack.getProcessor(currSlice);
                    ip2.setRoi(roi);
                    ip2 = ip2.crop();
                    if (stack2 == null)
                        stack2 = new ImageStack(ip2.getWidth(), ip2.getHeight());
                    stack2.addSlice(stack.getSliceLabel(currSlice), dup ? ip2.duplicate() : ip2);
                }
                if (delete)
                {
                    stack.deleteSlice(currSlice);
                    j++;
                }
            }
            if (delete)
            {
                imp.setStack(stack);
                if (imp.getWindow() is StackWindow swin)
                    swin.updateSliceSelector();
            }
            if (stack2 == null)
                return null;
            ImagePlus substack = imp.createImagePlus();
            substack.setStack(title, stack2);
            substack.setCalibration(imp.getCalibration());
            if (virtualStack)
                substack.setDisplayRange(min, max);
            return substack;
        }
    }
}
