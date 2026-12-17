using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /** This plugin implements the Image/Stacks/Label command. */
    public class StackLabeler : BasePlugInFilter, ExtendedPlugInFilter, DialogListener
    {
        private static readonly string[] formats = { "0", "0000", "00:00", "00:00:00", "Text", "Label" };
        private const int NUMBER = 0, ZERO_PADDED_NUMBER = 1, MIN_SEC = 2, HOUR_MIN_SEC = 3, TEXT = 4, LABEL = 5;
        private static int format = (int)Prefs.get("label.format", NUMBER);
        private int flags = DOES_ALL;
        private ImagePlus imp;
        private static int x = 5;
        private static int y = 20;
        private static int fontSize = 18;
        private int maxWidth;
        private Font font;
        private static double start = 0;
        private static double interval = 1;
        private static string text = "";
        private static int decimalPlaces = 0;
        private static bool useOverlay;
        private static bool useTextToolFont;
        private int fieldWidth;
        private Color color = Color.Empty;
        private bool colorSet;
        private int firstFrame, lastFrame, defaultLastFrame;
        private Overlay overlay;
        private Overlay baseOverlay;
        private bool previewing;
        private bool virtualStack;
        private int yoffset;

        public override int setup(string arg, ImagePlus imp)
        {
            if (imp != null)
            {
                virtualStack = imp.getStack().isVirtual();
                if (virtualStack) useOverlay = true;
                baseOverlay = imp.getOverlay();
                flags += virtualStack ? 0 : DOES_STACKS;
                firstFrame = 1;
                lastFrame = defaultLastFrame = imp.getStackSize();
            }
            this.imp = imp;
            return flags;
        }

        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr)
        {
            ImageProcessor ip = imp.getProcessor();
            Rectangle roi = ip.getRoi();
            if (roi.Width < ip.getWidth() || roi.Height < ip.getHeight())
            {
                x = roi.X;
                y = roi.Y + roi.Height;
                fontSize = (int)((roi.Height - 1.10526) / 0.934211);
                if (fontSize < 7) fontSize = 7;
                if (fontSize > 80) fontSize = 80;
            }
            if (IJ.isMacro())
            {
                format = NUMBER;
                decimalPlaces = 0;
                interval = 1;
                text = "";
                start = 0;
                useOverlay = false;
                useTextToolFont = false;
                string options = Macro.GetOptions();
                if (options != null)
                {
                    if (options.Contains("interval=0") && !options.Contains("format="))
                        format = TEXT;
                    if (options.Contains(" slice="))
                        Macro.setOptions(options.Replace(" slice=", " range="));
                }
            }
            if (format < 0 || format > LABEL) format = NUMBER;
            defaultLastFrame = imp.getStackSize();
            if (imp.isHyperStack())
            {
                if (imp.getNFrames() > 1)
                    defaultLastFrame = imp.getNFrames();
                else if (imp.getNSlices() > 1)
                    defaultLastFrame = imp.getNSlices();
            }
            GenericDialog gd = new GenericDialog("Label Stacks");
            gd.setInsets(2, 5, 0);
            gd.addChoice("Format:", formats, formats[format]);
            gd.addStringField("Starting value:", IJ.d2s(start, decimalPlaces));
            gd.addStringField("Interval:", "" + IJ.d2s(interval, decimalPlaces));
            gd.addNumericField("X location:", x, 0);
            gd.addNumericField("Y location:", y, 0);
            gd.addNumericField("Font size:", fontSize, 0);
            gd.addStringField("Text:", text, 10);
            addRange(gd, "Range:", 1, defaultLastFrame);
            gd.setInsets(10, 20, 0);
            gd.addCheckbox(" Use overlay", useOverlay);
            gd.addCheckbox(" Use_text tool font", useTextToolFont);
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            previewing = true;
            gd.showDialog();
            previewing = false;
            return gd.wasCanceled() ? DONE : flags;
        }

        void addRange(GenericDialog gd, string label, int startVal, int endVal)
        {
            gd.addStringField(label, startVal + "-" + endVal);
        }

        double[] getRange(GenericDialog gd, int startVal, int endVal)
        {
            string raw = gd.getNextString() ?? "";
            string[] range = raw.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            double d1 = range.Length >= 1 ? Tools.parseDouble(range[0]) : double.NaN;
            double d2 = range.Length >= 2 ? Tools.parseDouble(range[1]) : double.NaN;
            double[] result = new double[2];
            result[0] = double.IsNaN(d1) ? 1 : (int)d1;
            result[1] = double.IsNaN(d2) ? endVal : (int)d2;
            if (result[0] < startVal) result[0] = startVal;
            if (result[1] > endVal) result[1] = endVal;
            if (result[0] > result[1])
            {
                result[0] = startVal;
                result[1] = endVal;
            }
            return result;
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            format = gd.getNextChoiceIndex();
            if (format < 0) format = NUMBER;
            start = Tools.parseDouble(gd.getNextString(), 0);
            string str = gd.getNextString() ?? "1";
            interval = Tools.parseDouble(str, 1);
            x = (int)gd.getNextNumber();
            y = (int)gd.getNextNumber();
            fontSize = (int)gd.getNextNumber();
            if (fontSize < 1) fontSize = 12;
            text = gd.getNextString() ?? "";
            double[] range = getRange(gd, 1, defaultLastFrame);
            useOverlay = gd.getNextBoolean();
            useTextToolFont = gd.getNextBoolean();
            if (virtualStack) useOverlay = true;
            firstFrame = (int)range[0];
            lastFrame = (int)range[1];
            int index = str.IndexOf('.');
            decimalPlaces = index != -1 ? str.Length - index - 1 : 0;
            if (gd.invalidNumber()) return false;
            font = useTextToolFont
                ? new Font(TextRoi.getDefaultFontName(), fontSize, TextRoi.getDefaultFontStyle())
                : new Font("SansSerif", fontSize, FontStyle.Regular);
            if (y < fontSize) y = fontSize + 5;
            ImageProcessor ip = imp.getProcessor();
            ip.setFont(font);
            int size = defaultLastFrame;
            maxWidth = ip.getStringWidth(getString(size, interval, format));
            fieldWidth = 1;
            if (size >= 10) fieldWidth = 2;
            if (size >= 100) fieldWidth = 3;
            if (size >= 1000) fieldWidth = 4;
            if (size >= 10000) fieldWidth = 5;
            Prefs.set("label.format", format);
            return true;
        }

        public override void run(ImageProcessor ip)
        {
            int image = Math.Max(1, ip.getSliceNumber());
            int n = image - 1;
            if (imp.isHyperStack()) n = updateIndex(n);
            if (virtualStack)
            {
                int nSlices = previewing ? 1 : imp.getStackSize();
                for (int i = 1; i <= nSlices; i++)
                {
                    image = i;
                    n = i - 1;
                    if (imp.isHyperStack()) n = updateIndex(n);
                    drawLabel(ip, image, n);
                }
            }
            else
            {
                if (previewing && overlay != null)
                {
                    imp.setOverlay(baseOverlay);
                    overlay = null;
                }
                drawLabel(ip, image, n);
            }
        }

        int updateIndex(int n)
        {
            if (imp.getNFrames() > 1)
                return (int)(n * ((double)imp.getNFrames() / imp.getStackSize()));
            if (imp.getNSlices() > 1)
                return (int)(n * ((double)imp.getNSlices() / imp.getStackSize()));
            return n;
        }

        void drawLabel(ImageProcessor ip, int image, int n)
        {
            string s = getString(n, interval, format);
            ip.setFont(font);
            int textWidth = ip.getStringWidth(s);
            if (!colorSet)
            {
                color = ToolBar.getForegroundColor();
                if ((color.ToArgb() & 0xffffff) == 0)
                {
                    ip.setRoi(x, Math.Max(0, y - fontSize), Math.Max(1, maxWidth + textWidth), fontSize);
                    double mean = ImageStatistics.getStatistics(ip, Measurements.MEAN, null).mean;
                    if (mean < 50.0 && !ip.isInvertedLut())
                        color = Color.White;
                    ip.resetRoi();
                }
                colorSet = true;
            }
            int frame = image;
            int[] pos = { 0, 0, 0 };
            if (imp.isHyperStack())
            {
                pos = imp.convertIndexToPosition(image);
                if (imp.getNFrames() > 1)
                    frame = pos[2];
                else if (imp.getNSlices() > 1)
                    frame = pos[1];
            }
            if (useOverlay)
            {
                if (image == 1 || overlay == null)
                {
                    overlay = new Overlay();
                    if (baseOverlay != null)
                    {
                        for (int i = 0; i < baseOverlay.size(); i++)
                            overlay.add(baseOverlay.get(i));
                    }
                    Roi curRoi = imp.getRoi();
                    yoffset = curRoi != null ? curRoi.getBounds().Height : fontSize;
                }
                if (frame >= firstFrame && frame <= lastFrame)
                {
                    int xloc = format == LABEL ? x : x + maxWidth - textWidth;
                    Roi roi = new TextRoi(xloc, y - yoffset, s, font);
                    roi.setStrokeColor(color);
                    roi.setNonScalable(true);
                    if (imp.isHyperStack())
                        roi.setPosition(pos[0], pos[1], pos[2]);
                    else
                        roi.setPosition(image);
                    overlay.add(roi);
                }
                if (image == imp.getStackSize() || previewing)
                    imp.setOverlay(overlay);
            }
            else if (frame >= firstFrame && frame <= lastFrame)
            {
                ip.setColor(color);
                ip.setAntialiasedText(fontSize >= 18);
                int xloc = format == LABEL ? x : x + maxWidth - textWidth;
                ip.moveTo(xloc, y);
                ip.drawString(s);
            }
        }

        string getString(int index, double interval, int format)
        {
            double time = start + (index + 1 - firstFrame) * interval;
            int itime = (int)Math.Floor(time);
            int sign = 1;
            if (itime < 0) sign = -1;
            itime *= sign;
            string str = "";
            switch (format)
            {
                case NUMBER:
                    str = IJ.d2s(time, decimalPlaces) + (string.IsNullOrEmpty(text) ? "" : " " + text);
                    break;
                case ZERO_PADDED_NUMBER:
                    str = decimalPlaces == 0 ? zeroFill((int)time) : IJ.d2s(time, decimalPlaces);
                    if (!string.IsNullOrEmpty(text))
                        str = text + " " + str;
                    break;
                case MIN_SEC:
                    str = pad((itime / 60) % 60) + ":" + pad(itime % 60) + (string.IsNullOrEmpty(text) ? "" : " " + text);
                    if (sign == -1) str = "-" + str;
                    break;
                case HOUR_MIN_SEC:
                    str = pad(itime / 3600) + ":" + pad((itime / 60) % 60) + ":" + pad(itime % 60) + (string.IsNullOrEmpty(text) ? "" : " " + text);
                    if (sign == -1) str = "-" + str;
                    break;
                case TEXT:
                    str = text;
                    break;
                case LABEL:
                    if (0 <= index && index < imp.getStackSize())
                    {
                        str = imp.getStack().getShortSliceLabel(index + 1);
                        if (str == null) str = "null slice label (" + (index + 1) + ")";
                    }
                    else
                    {
                        str = "void";
                    }
                    break;
            }
            return str;
        }

        static string pad(int n)
        {
            string str = "" + n;
            return str.Length == 1 ? "0" + str : str;
        }

        string zeroFill(int n)
        {
            string str = "" + n;
            while (str.Length < fieldWidth)
                str = "0" + str;
            return str;
        }

        public void setNPasses(int nPasses)
        {
        }
    }
}
