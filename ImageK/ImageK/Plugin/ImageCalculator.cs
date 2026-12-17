using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Process/Image Calculator command. */
    public class ImageCalculator : PlugIn
    {
        private static string[] operators = { "Add", "Subtract", "Multiply", "Divide", "AND", "OR", "XOR", "Min", "Max", "Average", "Difference", "Copy", "Transparent-zero" };
        private static string[] lcOperators = { "add", "sub", "mul", "div", "and", "or", "xor", "min", "max", "ave", "diff", "copy", "zero" };
        private static int _operator;
        private static string title1 = "";
        private static string title2 = "";
        private static bool createWindow = true;
        private static bool floatResult;
        private bool processStack;
        private bool macroCall;

        public void run(string arg)
        {
            int[] wList = WindowManager.getIDList();
            if (wList == null)
            {
                IJ.noImage();
                return;
            }
            IJ.register(typeof(ImageCalculator));
            string[] titles = new string[wList.Length];
            for (int i = 0; i < wList.Length; i++)
            {
                ImagePlus imp = WindowManager.getImage(wList[i]);
                titles[i] = imp != null ? imp.getTitle() : "";
            }
            GenericDialog gd = new GenericDialog("Image Calculator");
            string defaultItem = string.IsNullOrEmpty(title1) ? titles[0] : title1;
            gd.addChoice("Image1:", titles, defaultItem);
            gd.addChoice("Operation:", operators, operators[_operator]);
            defaultItem = string.IsNullOrEmpty(title2) ? titles[0] : title2;
            gd.addChoice("Image2:", titles, defaultItem);
            gd.addCheckbox("Create new window", createWindow);
            gd.addCheckbox("32-bit (float) result", floatResult);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            int index1 = gd.getNextChoiceIndex();
            if (index1 < 0 || index1 >= wList.Length) index1 = 0;
            title1 = titles[index1];
            _operator = gd.getNextChoiceIndex();
            if (_operator < 0) _operator = 0;
            int index2 = gd.getNextChoiceIndex();
            if (index2 < 0 || index2 >= wList.Length) index2 = 0;
            createWindow = gd.getNextBoolean();
            floatResult = gd.getNextBoolean();
            title2 = titles[index2];
            ImagePlus img1 = WindowManager.getImage(wList[index1]);
            ImagePlus img2 = WindowManager.getImage(wList[index2]);
            ImagePlus img3 = calculate(img1, img2, false);
            if (img3 != null) img3.Show();
        }

        /** Performs arithmetic operations on two images and returns the result. */
        public static ImagePlus run(ImagePlus img1, ImagePlus img2, string operation)
        {
            ImageCalculator ic = new ImageCalculator();
            return ic.run(operation, img1, img2);
        }

        public ImagePlus run(string operation, ImagePlus img1, ImagePlus img2)
        {
            if (img1 == null || img2 == null || operation == null) return null;
            _operator = getOperator(operation);
            if (_operator == -1)
                throw new ArgumentException("No valid operator");
            createWindow = operation.IndexOf("create", StringComparison.OrdinalIgnoreCase) != -1;
            floatResult = operation.IndexOf("32", StringComparison.OrdinalIgnoreCase) != -1 || operation.IndexOf("float", StringComparison.OrdinalIgnoreCase) != -1;
            processStack = operation.IndexOf("stack", StringComparison.OrdinalIgnoreCase) != -1;
            return calculate(img1, img2, true);
        }

        public void calculate(string operation, ImagePlus img1, ImagePlus img2)
        {
            if (img1 == null || img2 == null || operation == null) return;
            _operator = getOperator(operation);
            if (_operator == -1)
            {
                IJ.error("Image Calculator", "No valid operator");
                return;
            }
            createWindow = operation.IndexOf("create", StringComparison.OrdinalIgnoreCase) != -1;
            floatResult = operation.IndexOf("32", StringComparison.OrdinalIgnoreCase) != -1 || operation.IndexOf("float", StringComparison.OrdinalIgnoreCase) != -1;
            processStack = operation.IndexOf("stack", StringComparison.OrdinalIgnoreCase) != -1;
            macroCall = true;
            ImagePlus img3 = calculate(img1, img2, true);
            if (img3 != null) img3.Show();
        }

        int getOperator(string options)
        {
            options = options.ToLowerInvariant();
            int op = -1;
            if (options.IndexOf("xor") != -1)
                op = 6;
            if (op == -1)
            {
                for (int i = 0; i < lcOperators.Length; i++)
                {
                    if (options.IndexOf(lcOperators[i]) != -1)
                    {
                        op = i;
                        break;
                    }
                }
            }
            return op;
        }

        ImagePlus calculate(ImagePlus img1, ImagePlus img2, bool apiCall)
        {
            ImagePlus img3 = null;
            if (img1.getCalibration().isSigned16Bit() || img2.getCalibration().isSigned16Bit())
                floatResult = true;
            if (floatResult && !(img1.getBitDepth() == 32 && img2.getBitDepth() == 32))
                createWindow = true;
            int size1 = img1.getStackSize();
            int size2 = img2.getStackSize();
            if (apiCall)
            {
                if (processStack && (size1 > 1 || size2 > 1))
                    img3 = doStackOperation(img1, img2);
                else
                    img3 = doOperation(img1, img2);
                if (img3 == null && !macroCall && img1.getWindow() == null)
                    img3 = img1;
                return img3;
            }
            if (size1 > 1)
            {
                int result = IJ.setupDialog(img1, BasePlugInFilter.NO_CHANGES);
                if (result == BasePlugInFilter.DONE)
                    return null;
                processStack = (result & BasePlugInFilter.DOES_STACKS) != 0;
                if (processStack)
                {
                    if (img1.getStack().isVirtual())
                        createWindow = true;
                    img3 = doStackOperation(img1, img2);
                }
                else
                    img3 = doOperation(img1, img2);
            }
            else
                img3 = doOperation(img1, img2);
            return img3;
        }

        ImagePlus doStackOperation(ImagePlus img1, ImagePlus img2)
        {
            ImagePlus img3 = null;
            int size1 = img1.getStackSize();
            int size2 = img2.getStackSize();
            if (size1 > 1 && size2 > 1 && size1 != size2)
            {
                IJ.error("Image Calculator", "'Image1' and 'image2' must be stacks with the same\nnumber of slices, or 'image2' must be a single image.");
                return null;
            }
            if (createWindow)
            {
                img1 = duplicateStack(img1);
                if (img1 == null)
                {
                    IJ.error("Calculator", "Out of memory");
                    return null;
                }
                img3 = img1;
            }
            int mode = getBlitterMode();
            ImageWindow win = img1.getWindow();
            if (win != null)
                WindowManager.setCurrentWindow(win);
            Undo.reset();
            ImageStack stack1 = img1.getStack();
            StackProcessor sp = new StackProcessor(stack1, img1.getProcessor());
            try
            {
                if (size2 == 1)
                {
                    ImageProcessor ip2 = img2.getProcessor();
                    if (floatResult && !(ip2 is ColorProcessor))
                        ip2 = ip2.convertToFloat();
                    sp.copyBits(ip2, 0, 0, mode);
                }
                else
                {
                    ImageStack stack2 = img2.getStack();
                    if (floatResult && img2.getBitDepth() != 32 && img2.getBitDepth() != 24)
                    {
                        ImagePlus dup2 = duplicateStack(img2);
                        stack2 = dup2.getStack();
                    }
                    sp.copyBits(stack2, 0, 0, mode);
                }
            }
            catch (ArgumentException e)
            {
                IJ.error("\"" + img1.getTitle() + "\": " + e.Message);
                return null;
            }
            img1.setStack(null, stack1);
            if (img1.getType() != ImagePlus.GRAY8)
                img1.getProcessor().resetMinAndMax();
            if (img3 == null)
                img1.updateAndDraw();
            return img3;
        }

        ImagePlus doOperation(ImagePlus img1, ImagePlus img2)
        {
            ImagePlus img3 = null;
            int mode = getBlitterMode();
            ImageProcessor ip1 = img1.getProcessor();
            ImageProcessor ip2 = img2.getProcessor();
            Calibration cal1 = img1.getCalibration();
            if (createWindow)
                ip1 = createNewImage(ip1, ip2);
            else
            {
                ImageWindow win = img1.getWindow();
                if (win != null)
                    WindowManager.setCurrentWindow(win);
                ip1.snapshot();
                Undo.setup(Undo.FILTER, img1);
            }
            bool rgb = ip2 is ColorProcessor;
            if (floatResult && !rgb)
                ip2 = ip2.convertToFloat();
            try
            {
                ip1.copyBits(ip2, 0, 0, mode);
            }
            catch (ArgumentException e)
            {
                IJ.error("\"" + img1.getTitle() + "\": " + e.Message);
                return null;
            }
            if (floatResult && rgb)
                ip1 = ip1.convertToFloat();
            if (!(ip1 is ByteProcessor))
                ip1.resetMinAndMax();
            if (createWindow)
            {
                img3 = new ImagePlus("Result of " + img1.getTitle(), ip1);
                img3.setCalibration(cal1);
            }
            else
                img1.updateAndDraw();
            return img3;
        }

        ImageProcessor createNewImage(ImageProcessor ip1, ImageProcessor ip2)
        {
            int width = Math.Min(ip1.getWidth(), ip2.getWidth());
            int height = Math.Min(ip1.getHeight(), ip2.getHeight());
            ImageProcessor ip3 = ip1.createProcessor(width, height);
            if (floatResult && !(ip1 is ColorProcessor))
            {
                ip1 = ip1.convertToFloat();
                ip3 = ip3.convertToFloat();
            }
            ip3.insert(ip1, 0, 0);
            return ip3;
        }

        private int getBlitterMode()
        {
            switch (_operator)
            {
                case 0: return Blitter.ADD;
                case 1: return Blitter.SUBTRACT;
                case 2: return Blitter.MULTIPLY;
                case 3: return Blitter.DIVIDE;
                case 4: return Blitter.AND;
                case 5: return Blitter.OR;
                case 6: return Blitter.XOR;
                case 7: return Blitter.MIN;
                case 8: return Blitter.MAX;
                case 9: return Blitter.AVERAGE;
                case 10: return Blitter.DIFFERENCE;
                case 11: return Blitter.COPY;
                case 12: return Blitter.COPY_ZERO_TRANSPARENT;
                default: return Blitter.ADD;
            }
        }

        ImagePlus duplicateStack(ImagePlus img1)
        {
            Calibration cal = img1.getCalibration();
            ImageStack stack1 = img1.getStack();
            int n = stack1.getSize();
            ImageStack stack2 = img1.createEmptyStack();
            try
            {
                for (int i = 1; i <= n; i++)
                {
                    ImageProcessor ip1 = stack1.getProcessor(i);
                    ip1.resetRoi();
                    ImageProcessor ip2 = ip1.crop();
                    if (floatResult)
                    {
                        ip2.setCalibrationTable(cal.getCTable());
                        ip2 = ip2.convertToFloat();
                    }
                    stack2.addSlice(stack1.getSliceLabel(i), ip2);
                }
            }
            catch (OutOfMemoryException)
            {
                stack2.trim();
                return null;
            }
            ImagePlus img3 = new ImagePlus("Result of " + img1.getTitle(), stack2);
            img3.setCalibration(cal);
            if (img3.getStackSize() == n)
            {
                int[] dim = img1.getDimensions();
                img3.setDimensions(dim[2], dim[3], dim[4]);
                if (img1.isHyperStack())
                    img3.setOpenAsHyperStack(true);
            }
            return img3;
        }
    }
}
