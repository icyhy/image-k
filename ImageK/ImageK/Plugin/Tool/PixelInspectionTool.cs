using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Tool
{
    public class PixelInspectionTool : PlugInTool
    {
        public const int GRAY_RAW = 0, GRAY_CALIBRATED = 1, GRAY_HEX = 2;
        public const int RGB_RGB = 0, RGB_GRAY = 1, RGB_HEX = 2;
        public const int COPY_PLAIN = 0, COPY_HEADER = 1, COPY_XY = 2;
        public const int MAX_RADIUS = 17;

        public static readonly string[] GRAY_DISPLAY_TYPES = { "Raw", "Calibrated", "Hex" };
        public static readonly string[] RGB_DISPLAY_TYPES = { "R,G,B", "Gray Value", "Hex" };
        public static readonly string[] COPY_TYPES = { "Data only", "With headers", "With center X,Y" };

        private int radius = Math.Clamp(Prefs.getInt("pixelInspector.radius", 3), 1, MAX_RADIUS);
        private int grayDisplayType = Prefs.getInt("pixelInspector.grayType", GRAY_RAW);
        private int rgbDisplayType = Prefs.getInt("pixelInspector.rgbType", RGB_RGB);
        private int copyType = Prefs.getInt("pixelInspector.copyType", COPY_PLAIN);

        private Roi? outlineRoi;
        private Form? inspectorForm;
        private Label[]? labels;
        private TableLayoutPanel? grid;
        private ImagePlus? lastImp;
        private int lastX, lastY;

        public override string getToolName()
        {
            return "Pixel Inspector";
        }

        public override string getToolIcon()
        {
            return "C037R0044R4044R8044R0444R4444R8444R0844R4844R8844";
        }

        public int getRadius() => radius;
        public void setRadius(int r) => radius = Math.Clamp(r, 1, MAX_RADIUS);
        public void setGrayDisplayType(int type) => grayDisplayType = Math.Clamp(type, GRAY_RAW, GRAY_HEX);
        public void setRgbDisplayType(int type) => rgbDisplayType = Math.Clamp(type, RGB_RGB, RGB_HEX);
        public void setCopyType(int type) => copyType = Math.Clamp(type, COPY_PLAIN, COPY_XY);

        public static string int2hex(int value, int digits)
        {
            bool addHexSign = digits < 6;
            char[] buf = new char[addHexSign ? digits + 1 : digits];
            uint u = (uint)value;
            for (int pos = buf.Length - 1; pos >= buf.Length - digits; pos--)
            {
                buf[pos] = Tools.hexDigits[u & 0xf];
                u >>= 4;
                if (addHexSign) buf[0] = 'x';
            }
            return new string(buf);
        }

        public static string stringOf(float v, int digits, bool expMode)
        {
            if (expMode && v != 0f)
            {
                int exp = (int)Math.Floor(Math.Log10(Math.Abs(v)));
                double mant = v / Math.Pow(10, exp);
                digits = (exp > 0 && exp < 10) ? 5 : 4;
                if (v < 0) digits--;
                return IJ.d2s(mant, digits) + "e" + exp;
            }
            return IJ.d2s(v, digits);
        }

        public string[,] inspectPixels(ImagePlus imp, int x0, int y0)
        {
            int size = 2 * radius + 1;
            string[,] table = new string[size + 1, size + 1];
            for (int r = 0; r <= size; r++)
                for (int c = 0; c <= size; c++)
                    table[r, c] = " ";

            if (imp == null) return table;
            ImageProcessor ip = imp.getProcessor();
            if (ip == null) return table;

            Calibration cal = imp.getCalibration();
            float[]? cTable = cal == null || cal.getFunction() == Calibration.NONE ? null : cal.getCTable();
            ip.setCalibrationTable(cTable);

            int digits = 2;
            bool expMode = false;
            if (ip is FloatProcessor || cTable != null)
            {
                float[] data = ip is FloatProcessor ? (float[])ip.getPixels() : cTable!;
                double[] minmax = Tools.getMinMax(data);
                double maxDataValue = Math.Max(Math.Abs(minmax[0]), Math.Abs(minmax[1]));
                digits = maxDataValue == 0.0 ? 6 : (int)(6 - Math.Log10(maxDataValue));
                expMode = digits < -1 || digits > 7;
                if (Math.Min(minmax[0], minmax[1]) < 0) digits--;
            }

            int width = ip.getWidth();
            int height = ip.getHeight();
            int col = 1;
            for (int x = x0 - radius; x <= x0 + radius; x++, col++)
                table[0, col] = (x >= 0 && x < width) ? x.ToString() : " ";

            int row = 1;
            for (int y = y0 - radius; y <= y0 + radius; y++, row++)
            {
                bool yInside = y >= 0 && y < height;
                int yDisplay = (Analyzer.getMeasurements() & Measurements.INVERT_Y) != 0 ? height - y - 1 : y;
                table[row, 0] = yInside ? yDisplay.ToString() : " ";
                col = 1;
                for (int x = x0 - radius; x <= x0 + radius; x++, col++)
                {
                    if (x >= 0 && x < width && yInside)
                    {
                        if (ip is ColorProcessor && rgbDisplayType == RGB_RGB)
                        {
                            int c = ip.getPixel(x, y);
                            int r = (c & 0xff0000) >> 16;
                            int g = (c & 0xff00) >> 8;
                            int b = c & 0xff;
                            table[row, col] = $"{r},{g},{b}";
                        }
                        else if (ip is ColorProcessor && rgbDisplayType == RGB_HEX)
                            table[row, col] = int2hex(ip.getPixel(x, y), 6);
                        else if ((ip is ByteProcessor || ip is ShortProcessor) && grayDisplayType == GRAY_RAW)
                            table[row, col] = ip.getPixel(x, y).ToString();
                        else if ((ip is ByteProcessor || ip is ShortProcessor) && grayDisplayType == GRAY_HEX)
                            table[row, col] = int2hex(ip.getPixel(x, y), ip is ByteProcessor ? 2 : 4);
                        else
                            table[row, col] = stringOf(ip.getPixelValue(x, y), digits, expMode);
                    }
                }
            }
            return table;
        }

        public string formatInspectionTable(ImagePlus imp, int x0, int y0)
        {
            string[,] table = inspectPixels(imp, x0, y0);
            int size = 2 * radius + 1;
            StringBuilder sb = new();
            if (copyType == COPY_XY)
                sb.Append(table[0, radius + 1]).Append('\t').Append(table[radius + 1, 0]).Append('\n');
            else if (copyType == COPY_HEADER)
            {
                for (int c = 1; c <= size; c++)
                    sb.Append('\t').Append(table[0, c]);
                sb.Append('\n');
            }
            for (int r = 1; r <= size; r++)
            {
                if (copyType == COPY_HEADER)
                    sb.Append(table[r, 0]).Append('\t');
                for (int c = 1; c <= size; c++)
                {
                    if (c > 1) sb.Append('\t');
                    sb.Append(table[r, c]);
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private void updateOutline(ImagePlus imp, int x0, int y0)
        {
            Overlay overlay = imp.getOverlay() ?? new Overlay();
            if (outlineRoi != null) overlay.remove(outlineRoi);
            int size = 2 * radius + 1;
            outlineRoi = new Roi(x0 - radius, y0 - radius, size, size);
            outlineRoi.setStrokeColor(Color.Red);
            overlay.add(outlineRoi);
            imp.setOverlay(overlay);
            imp.draw();
        }

        private void ensureWindowAndUpdate(ImagePlus imp, int x0, int y0)
        {
            lastImp = imp;
            lastX = x0;
            lastY = y0;
            updateOutline(imp, x0, y0);

            int size = 2 * radius + 1;
            int total = (size + 1) * (size + 1);
            if (inspectorForm == null || inspectorForm.IsDisposed || labels == null || labels.Length != total)
            {
                inspectorForm?.Dispose();
                inspectorForm = new Form
                {
                    Text = "Pixel Inspector",
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    KeyPreview = true
                };
                grid = new TableLayoutPanel
                {
                    RowCount = size + 1,
                    ColumnCount = size + 1,
                    AutoSize = true
                };
                labels = new Label[total];
                Color bg = Color.FromArgb(0xcc, 0xcc, 0xcc);
                for (int i = 0; i < total; i++)
                {
                    int r = i / (size + 1);
                    int c = i % (size + 1);
                    Label lbl = new()
                    {
                        TextAlign = ContentAlignment.MiddleRight,
                        AutoSize = true,
                        Margin = new Padding(2),
                        Font = new Font(FontFamily.GenericMonospace, 9f)
                    };
                    if ((r == 0 && c > 0) || (c == 0 && r > 0))
                        lbl.BackColor = bg;
                    if ((r == 0 && c == radius + 1) || (c == 0 && r == radius + 1) || (r == radius + 1 && c == radius + 1))
                        lbl.ForeColor = Color.Red;
                    labels[i] = lbl;
                    grid.Controls.Add(lbl, c, r);
                }
                inspectorForm.Controls.Add(grid);
                inspectorForm.KeyDown += (_, ke) =>
                {
                    if (ke.KeyCode == Keys.C && lastImp != null)
                        System.Windows.Forms.Clipboard.SetText(formatInspectionTable(lastImp, lastX, lastY));
                };
                inspectorForm.Show();
            }

            string[,] data = inspectPixels(imp, x0, y0);
            for (int r = 0; r <= size; r++)
                for (int c = 0; c <= size; c++)
                    labels[r * (size + 1) + c].Text = data[r, c];
        }

        public override void mousePressed(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            ensureWindowAndUpdate(imp, ic.offScreenX(e.X), ic.offScreenY(e.Y));
        }

        public override void mouseDragged(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            ensureWindowAndUpdate(imp, ic.offScreenX(e.X), ic.offScreenY(e.Y));
        }

        public override void showOptionsDialog()
        {
            GenericDialog gd = new GenericDialog("Pixel Inspector Prefs...");
            gd.addNumericField("Radius:", radius, 0);
            gd.addChoice("Grayscale readout:", GRAY_DISPLAY_TYPES, GRAY_DISPLAY_TYPES[grayDisplayType]);
            gd.addChoice("RGB readout:", RGB_DISPLAY_TYPES, RGB_DISPLAY_TYPES[rgbDisplayType]);
            gd.addChoice("Copy to clipboard:", COPY_TYPES, COPY_TYPES[copyType]);
            gd.showDialog();
            if (gd.wasCanceled()) return;
            setRadius((int)gd.getNextNumber());
            setGrayDisplayType(gd.getNextChoiceIndex());
            setRgbDisplayType(gd.getNextChoiceIndex());
            setCopyType(gd.getNextChoiceIndex());
            Prefs.set("pixelInspector.radius", radius);
            Prefs.set("pixelInspector.grayType", grayDisplayType);
            Prefs.set("pixelInspector.rgbType", rgbDisplayType);
            Prefs.set("pixelInspector.copyType", copyType);
            if (lastImp != null)
                ensureWindowAndUpdate(lastImp, lastX, lastY);
        }
    }
}
