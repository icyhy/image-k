using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** This plugin implements ImageJ's Process/Math submenu. */
    public class ImageMath : BasePlugInFilter, ExtendedPlugInFilter, DialogListener
    {
        public const string MACRO_KEY = "math.macro";
        private int flags = DOES_ALL | SUPPORTS_MASKING | ExtendedPlugInFilter.Constants.KEEP_PREVIEW | PARALLELIZE_STACKS;
        private string arg;
        private ImagePlus imp;
        private bool canceled;
        private double lower = -1.0, upper = -1.0;
        private string macro2;
        private PlugInFilterRunner pfr;
        private GenericDialog gd;

        private static double defaultAddValue = 25;
        private static double defaultMulValue = 1.25;
        private static double defaultMinValue = 0;
        private static double defaultMaxValue = 255;
        private static string defaultAndValue = "11110000";
        private static double defaultGammaValue = 0.5;
        private static string defaultMacro = "v=v+50*sin(d/10)";

        private static double lastAddValue = defaultAddValue;
        private static double lastMulValue = defaultMulValue;
        private static double lastMinValue = defaultMinValue;
        private static double lastMaxValue = defaultMaxValue;
        private static string lastAndValue = defaultAndValue;
        private static double lastGammaValue = defaultGammaValue;
        private static string lastMacro = defaultMacro;

        private double addValue = defaultAddValue;
        private double mulValue = defaultMulValue;
        private double minValue = defaultMinValue;
        private double maxValue = defaultMaxValue;
        private string andValue = defaultAndValue;
        private double gammaValue = defaultGammaValue;
        private string macro = defaultMacro;

        public override int setup(string arg, ImagePlus imp)
        {
            this.arg = arg;
            this.imp = imp;
            IJ.register(typeof(ImageMath));
            return flags;
        }

        public override void run(ImageProcessor ip)
        {
            if (canceled)
                return;
            if (arg.Equals("add"))
            {
                ip.add(addValue);
            }
            else if (arg.Equals("sub"))
            {
                ip.subtract(addValue);
            }
            else if (arg.Equals("mul"))
            {
                ip.multiply(mulValue);
            }
            else if (arg.Equals("div"))
            {
                if (mulValue == 0.0 && imp.getBitDepth() != 32)
                    return;
                else
                    ip.multiply(1.0 / mulValue);
            }
            else if (arg.Equals("and"))
            {
                try
                {
                    ip.and(Convert.ToInt32(andValue, 2));
                }
                catch (Exception)
                {
                    andValue = defaultAndValue;
                    IJ.error("Binary number required");
                }
            }
            else if (arg.Equals("or"))
            {
                try
                {
                    ip.or(Convert.ToInt32(andValue, 2));
                }
                catch (Exception)
                {
                    andValue = defaultAndValue;
                    IJ.error("Binary number required");
                }
            }
            else if (arg.Equals("xor"))
            {
                try
                {
                    ip.xor(Convert.ToInt32(andValue, 2));
                }
                catch (Exception)
                {
                    andValue = defaultAndValue;
                    IJ.error("Binary number required");
                }
            }
            else if (arg.Equals("min"))
            {
                ip.min(minValue);
                if (!(ip is ByteProcessor))
                    ip.resetMinAndMax();
            }
            else if (arg.Equals("max"))
            {
                ip.max(maxValue);
                if (!(ip is ByteProcessor))
                    ip.resetMinAndMax();
            }
            else if (arg.Equals("gamma"))
            {
                if (gammaValue < 0.05 || gammaValue > 5.0)
                {
                    if (!previewing() && !canceled)
                    {
                        canceled = true;
                        IJ.error("Gamma must be between 0.05 and 5.0");
                    }
                    gammaValue = defaultGammaValue;
                }
                else
                    ip.gamma(gammaValue);
            }
            else if (arg.Equals("set"))
            {
                ip.set(addValue);
            }
            else if (arg.Equals("log"))
            {
                ip.log();
            }
            else if (arg.Equals("exp"))
            {
                ip.exp();
            }
            else if (arg.Equals("sqr"))
            {
                ip.sqr();
            }
            else if (arg.Equals("sqrt"))
            {
                ip.sqrt();
            }
            else if (arg.Equals("reciprocal"))
            {
                if (ip.getBitDepth() != 32)
                {
                    canceled = true;
                    return;
                }
                Rectangle roi = ip.getRoi();
                for (int y = roi.Y; y < (roi.Y + roi.Height); y++)
                {
                    for (int x = roi.X; x < (roi.X + roi.Width); x++)
                    {
                        float value = ip.getf(x, y);
                        ip.setf(x, y, value == 0f ? float.NaN : 1f / value);
                    }
                }
            }
            else if (arg.Equals("nan"))
            {
                setBackgroundToNaN(ip);
            }
            else if (arg.Equals("abs"))
            {
                if ((ip is FloatProcessor) || imp.getCalibration().isSigned16Bit())
                {
                    ip.abs();
                    ip.resetMinAndMax();
                }
                else
                    canceled = true;
            }
            else if (arg.Equals("macro"))
            {
                applyMacro(ip);
            }
        }

        private void applyMacro(ImageProcessor ip)
        {
            if (macro2 == null)
                return;
            macro = macro2;
            int sliceNumber = pfr != null ? pfr.getSliceNumber() : 1;
            ip.setSliceNumber(sliceNumber);
            bool showProgress = sliceNumber == 1 && !Interpreter.isBatchMode();
            applyMacro(ip, macro, showProgress);
            if (sliceNumber == 1)
                ip.resetMinAndMax();
        }

        public static void applyMacro(ImageProcessor ip, string macro, bool showProgress)
        {
            if (ip == null || string.IsNullOrEmpty(macro))
                return;
            if (!macro.Contains("="))
                macro = "v=" + macro;
            ImagePlus temp = WindowManager.getTempCurrentImage();
            WindowManager.setTempCurrentImage(new ImagePlus("", ip));
            bool prevBatch = Interpreter.isBatchMode();
            try
            {
                const int PCStart = 23;
                Macros.Program pgm = new Tokenizer().tokenize(macro);
                bool hasX = pgm.hasWord("x");
                bool hasA = pgm.hasWord("a");
                bool hasD = pgm.hasWord("d");
                bool hasGetPixel = pgm.hasWord("getPixel");
                int w = ip.getWidth();
                int h = ip.getHeight();
                int w2 = w / 2;
                int h2 = h / 2;
                string code =
                    "var v,x,y,z,w,h,d,a;\n" +
                    "function dummy() {}\n" +
                    macro + ";\n";
                Interpreter interp = new Interpreter();
                lock (typeof(ImageMath))
                {
                    interp.run(code, null);
                }
                if (interp.wasError)
                    return;
                Prefs.set(MACRO_KEY, macro);
                interp.setVariable("w", w);
                interp.setVariable("h", h);
                interp.setVariable("z", ip.getSliceNumber() - 1);
                int bitDepth = ip.getBitDepth();
                Rectangle r = ip.getRoi();
                int inc = r.Height / 50;
                if (inc < 1) inc = 1;
                double v;
                int index, v2;
                if (bitDepth == 8)
                {
                    byte[] pixels1 = (byte[])ip.getPixels();
                    byte[] pixels2 = hasGetPixel ? new byte[w * h] : pixels1;
                    if (hasGetPixel)
                        Array.Copy(pixels1, pixels2, pixels1.Length);
                    for (int y = r.Y; y < (r.Y + r.Height); y++)
                    {
                        if (showProgress && y % inc == 0)
                            IJ.showProgress(y - r.Y, r.Height);
                        interp.setVariable("y", y);
                        for (int x = r.X; x < (r.X + r.Width); x++)
                        {
                            index = y * w + x;
                            v = pixels1[index] & 255;
                            interp.setVariable("v", v);
                            if (hasX) interp.setVariable("x", x);
                            if (hasA) interp.setVariable("a", getA((h - y - 1) - h2, x - w2));
                            if (hasD) interp.setVariable("d", getD(x - w2, y - h2));
                            interp.run(PCStart);
                            v2 = (int)interp.getVariable("v");
                            if (v2 < 0) v2 = 0;
                            if (v2 > 255) v2 = 255;
                            pixels2[index] = (byte)v2;
                        }
                    }
                    if (hasGetPixel)
                        Array.Copy(pixels2, 0, pixels1, 0, w * h);
                }
                else if (bitDepth == 24)
                {
                    int rgb, red, green, blue;
                    int[] pixels1 = (int[])ip.getPixels();
                    int[] pixels2 = hasGetPixel ? new int[w * h] : pixels1;
                    if (hasGetPixel)
                        Array.Copy(pixels1, pixels2, pixels1.Length);
                    for (int y = r.Y; y < (r.Y + r.Height); y++)
                    {
                        if (showProgress && y % inc == 0)
                            IJ.showProgress(y - r.Y, r.Height);
                        interp.setVariable("y", y);
                        for (int x = r.X; x < (r.X + r.Width); x++)
                        {
                            if (hasX) interp.setVariable("x", x);
                            if (hasA) interp.setVariable("a", getA((h - y - 1) - h2, x - w2));
                            if (hasD) interp.setVariable("d", getD(x - w2, y - h2));
                            index = y * w + x;
                            rgb = pixels1[index];
                            if (hasGetPixel)
                            {
                                interp.setVariable("v", rgb);
                                interp.run(PCStart);
                                rgb = (int)interp.getVariable("v");
                            }
                            else
                            {
                                red = (rgb & 0xff0000) >> 16;
                                green = (rgb & 0xff00) >> 8;
                                blue = rgb & 0xff;
                                interp.setVariable("v", red);
                                interp.run(PCStart);
                                red = (int)interp.getVariable("v");
                                if (red < 0) red = 0; if (red > 255) red = 255;
                                interp.setVariable("v", green);
                                interp.run(PCStart);
                                green = (int)interp.getVariable("v");
                                if (green < 0) green = 0; if (green > 255) green = 255;
                                interp.setVariable("v", blue);
                                interp.run(PCStart);
                                blue = (int)interp.getVariable("v");
                                if (blue < 0) blue = 0; if (blue > 255) blue = 255;
                                rgb = unchecked((int)0xff000000) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff);
                            }
                            pixels2[index] = rgb;
                        }
                    }
                    if (hasGetPixel)
                        Array.Copy(pixels2, 0, pixels1, 0, w * h);
                }
                else if (ip.isSigned16Bit())
                {
                    for (int y = r.Y; y < (r.Y + r.Height); y++)
                    {
                        if (showProgress && y % inc == 0)
                            IJ.showProgress(y - r.Y, r.Height);
                        interp.setVariable("y", y);
                        for (int x = r.X; x < (r.X + r.Width); x++)
                        {
                            v = ip.getPixelValue(x, y);
                            interp.setVariable("v", v);
                            if (hasX) interp.setVariable("x", x);
                            if (hasA) interp.setVariable("a", getA((h - y - 1) - h2, x - w2));
                            if (hasD) interp.setVariable("d", getD(x - w2, y - h2));
                            interp.run(PCStart);
                            ip.putPixelValue(x, y, interp.getVariable("v"));
                        }
                    }
                }
                else if (bitDepth == 16)
                {
                    short[] pixels1 = (short[])ip.getPixels();
                    short[] pixels2 = hasGetPixel ? new short[w * h] : pixels1;
                    if (hasGetPixel)
                        Array.Copy(pixels1, pixels2, pixels1.Length);
                    for (int y = r.Y; y < (r.Y + r.Height); y++)
                    {
                        if (showProgress && y % inc == 0)
                            IJ.showProgress(y - r.Y, r.Height);
                        interp.setVariable("y", y);
                        for (int x = r.X; x < (r.X + r.Width); x++)
                        {
                            index = y * w + x;
                            v = pixels1[index] & 65535;
                            interp.setVariable("v", v);
                            if (hasX) interp.setVariable("x", x);
                            if (hasA) interp.setVariable("a", getA((h - y - 1) - h2, x - w2));
                            if (hasD) interp.setVariable("d", getD(x - w2, y - h2));
                            interp.run(PCStart);
                            v2 = (int)interp.getVariable("v");
                            if (v2 < 0) v2 = 0;
                            if (v2 > 65535) v2 = 65535;
                            pixels2[index] = (short)v2;
                        }
                    }
                    if (hasGetPixel)
                        Array.Copy(pixels2, 0, pixels1, 0, w * h);
                }
                else // 32-bit
                {
                    float[] pixels1 = (float[])ip.getPixels();
                    float[] pixels2 = hasGetPixel ? new float[w * h] : pixels1;
                    if (hasGetPixel)
                        Array.Copy(pixels1, pixels2, pixels1.Length);
                    for (int y = r.Y; y < (r.Y + r.Height); y++)
                    {
                        if (showProgress && y % inc == 0)
                            IJ.showProgress(y - r.Y, r.Height);
                        interp.setVariable("y", y);
                        for (int x = r.X; x < (r.X + r.Width); x++)
                        {
                            index = y * w + x;
                            v = pixels1[index];
                            interp.setVariable("v", v);
                            if (hasX) interp.setVariable("x", x);
                            if (hasA) interp.setVariable("a", getA((h - y - 1) - h2, x - w2));
                            if (hasD) interp.setVariable("d", getD(x - w2, y - h2));
                            interp.run(PCStart);
                            pixels2[index] = (float)interp.getVariable("v");
                        }
                    }
                    if (hasGetPixel)
                        Array.Copy(pixels2, 0, pixels1, 0, w * h);
                }
                if (showProgress)
                    IJ.showProgress(1.0);
            }
            finally
            {
                if (!prevBatch)
                    Interpreter.setBatchMode(false);
                WindowManager.setTempCurrentImage(temp);
            }
        }

        private static double getD(int dx, int dy) => Math.Sqrt(dx * dx + dy * dy);

        private static double getA(int y, int x)
        {
            double angle = Math.Atan2(y, x);
            if (angle < 0) angle += 2.0 * Math.PI;
            return angle;
        }

        bool previewing()
        {
            return gd != null && gd.isPreviewActive();
        }

        void getValue(string title, string prompt, double defaultValue, int digits)
        {
            int places = Analyzer.getPrecision();
            if (places > 7) places = 7;
            if (digits > 0 || (int)defaultValue != defaultValue)
                digits = Math.Max(places, 1);
            gd = GUI.newNonBlockingDialog(title, imp);
            gd.addNumericField(prompt, defaultValue, digits, 12, null);
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        void getBinaryValue(string title, string prompt, string defaultValue)
        {
            gd = GUI.newNonBlockingDialog(title, imp);
            gd.addStringField(prompt, defaultValue);
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        void getGammaValue(double defaultValue)
        {
            gd = GUI.newNonBlockingDialog("Gamma", imp);
            gd.addNumericField("Value:", defaultValue, 2);
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        /** Set non-thresholded pixels in a float image to NaN. */
        void setBackgroundToNaN(ImageProcessor ip)
        {
            if (lower == -1.0 && upper == -1.0)
            {
                lower = ip.getMinThreshold();
                upper = ip.getMaxThreshold();
                if (lower == ImageProcessor.NO_THRESHOLD || !(ip is FloatProcessor))
                {
                    string title = imp != null ? "\n\"" + imp.getTitle() + "\"" : "";
                    IJ.error("NaN Backround", "Thresholded 32-bit float image required:" + title);
                    canceled = true;
                    return;
                }
            }
            if (!(ip is FloatProcessor))
                return;
            float[] pixels = (float[])ip.getPixels();
            int width = ip.getWidth();
            int height = ip.getHeight();
            double v;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    v = pixels[y * width + x];
                    if (v < lower || v > upper)
                        pixels[y * width + x] = float.NaN;
                }
            }
            ip.resetMinAndMax();
        }

        void getMacro(string macro)
        {
            string options = Macro.GetOptions();
            if (options != null && options.StartsWith("v="))
                Macro.setOptions("code=" + options);
            gd = GUI.newNonBlockingDialog("Expression Evaluator", imp);
            gd.addStringField("Code:", macro, 42);
            gd.setInsets(0, 40, 0);
            gd.addMessage("v=pixel value, x,y&z=pixel coordinates, w=image width,\nh=image height, a=angle, d=distance from center\n");
            gd.setInsets(5, 40, 0);
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr)
        {
            this.pfr = pfr;
            bool interactive = Macro.GetOptions() == null;
            if (interactive)
            {
                addValue = lastAddValue;
                mulValue = lastMulValue;
                minValue = lastMinValue;
                maxValue = lastMaxValue;
                andValue = lastAndValue;
                gammaValue = lastGammaValue;
                macro = lastMacro;
            }
            if (arg.Equals("macro"))
                getMacro(macro);
            else if (arg.Equals("add"))
                getValue("Add", "Value: ", addValue, 0);
            else if (arg.Equals("sub"))
                getValue("Subtract", "Value: ", addValue, 0);
            else if (arg.Equals("mul"))
                getValue("Multiply", "Value: ", mulValue, 2);
            else if (arg.Equals("div"))
                getValue("Divide", "Value: ", mulValue, 2);
            else if (arg.Equals("and"))
                getBinaryValue("AND", "Value (binary): ", andValue);
            else if (arg.Equals("or"))
                getBinaryValue("OR", "Value (binary): ", andValue);
            else if (arg.Equals("xor"))
                getBinaryValue("XOR", "Value (binary): ", andValue);
            else if (arg.Equals("min"))
                getValue("Min", "Value: ", minValue, 0);
            else if (arg.Equals("max"))
                getValue("Max", "Value: ", maxValue, 0);
            else if (arg.Equals("gamma"))
                getGammaValue(gammaValue);
            else if (arg.Equals("set"))
            {
                bool rgb = imp.getBitDepth() == 24;
                string prompt = rgb ? "Value (0-255): " : "Value: ";
                getValue("Set", prompt, addValue, 0);
            }
            if (gd != null && gd.wasCanceled())
                return DONE;
            else
            {
                if (interactive)
                {
                    lastAddValue = addValue;
                    lastMulValue = mulValue;
                    lastMinValue = minValue;
                    lastMaxValue = maxValue;
                    lastAndValue = andValue;
                    lastGammaValue = gammaValue;
                    lastMacro = macro2;
                }
                return IJ.setupDialog(imp, flags);
            }
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (arg.Equals("macro"))
            {
                string str = gd.getNextString();
                if (previewing() && macro2 != null && !str.Equals(macro2))
                    gd.getPreviewCheckbox().Checked = false;
                macro2 = str;
            }
            else if (arg.Equals("add") || arg.Equals("sub") || arg.Equals("set"))
                addValue = gd.getNextNumber();
            else if (arg.Equals("mul") || arg.Equals("div"))
                mulValue = gd.getNextNumber();
            else if (arg.Equals("and") || arg.Equals("or") || arg.Equals("xor"))
                andValue = gd.getNextString();
            else if (arg.Equals("min"))
                minValue = gd.getNextNumber();
            else if (arg.Equals("max"))
                maxValue = gd.getNextNumber();
            else if (arg.Equals("gamma"))
            {
                gammaValue = gd.getNextNumber();
                if (gammaValue < 0.05 || gammaValue > 5.0)
                {
                    if (previewing())
                    {
                        IJ.ShowStatus("Gamma must be between 0.05 and 5.0");
                        gammaValue = defaultGammaValue;
                        return false;
                    }
                }
            }
            canceled = gd.invalidNumber();
            if (gd.wasOKed() && canceled)
            {
                IJ.error("Value is invalid.");
                return false;
            }
            return true;
        }

        public void setNPasses(int nPasses)
        {
        }
    }
}
