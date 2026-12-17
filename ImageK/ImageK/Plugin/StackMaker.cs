using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements the Image/Stacks/Tools/Montage to Stack command. */
    public class StackMaker : PlugIn
    {
        private int rows;
        private int columns;
        private int border;

        public void run(string arg)
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            if (imp.getStackSize() > 1)
            {
                IJ.error("This command requires a montage");
                return;
            }
            string options = Macro.GetOptions();
            if (options != null)
            {
                options = options.Replace("images_per_row=", "columns=").Replace("images_per_column=", "rows=");
                Macro.setOptions(options);
            }
            columns = info("xMontage", imp, 2);
            rows = info("yMontage", imp, 2);
            string montageHeight = imp.getProperty("yMontage") as string;
            if (montageHeight != null && int.TryParse(montageHeight, out int parsedRows))
                rows = parsedRows;

            GenericDialog gd = new GenericDialog("Stack Maker");
            gd.addNumericField("Columns: ", columns, 0);
            gd.addNumericField("Rows: ", rows, 0);
            gd.addNumericField("Border width: ", border, 0);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            columns = (int)gd.getNextNumber();
            rows = (int)gd.getNextNumber();
            border = (int)gd.getNextNumber();
            if (rows <= 0 || columns <= 0)
                return;
            ImageStack stack = makeStack(imp.getProcessor(), rows, columns, border);
            ImagePlus outImp = new ImagePlus("Stack", stack);
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                outImp.Show();
            else
                WindowManager.setTempCurrentImage(outImp);
        }

        private static int info(string key, ImagePlus imp, int value)
        {
            string svalue = imp.getStringProperty(key);
            if (svalue != null && int.TryParse(svalue, out int parsed))
                value = parsed;
            return value;
        }

        public ImageStack makeStack(ImageProcessor ip, int rows, int columns, int border)
        {
            int width = ip.getWidth() / columns;
            int height = ip.getHeight() / rows;
            ImageStack stack = new ImageStack(width, height);
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    ip.setRoi(x * width, y * height, width, height);
                    stack.addSlice(null, ip.crop());
                }
            }
            if (border > 0)
            {
                int cropwidth = width - border - border / 2;
                int cropheight = height - border - border / 2;
                StackProcessor sp = new StackProcessor(stack, ip);
                stack = sp.crop(border, border, cropwidth, cropheight);
            }
            return stack;
        }
    }
}
