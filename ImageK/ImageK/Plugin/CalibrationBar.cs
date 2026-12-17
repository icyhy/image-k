using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Analyze/Tools/Calibration Bar command. */
    public class CalibrationBar : PlugIn
    {
        public const double STROKE_WIDTH = 1.0001;
        private const int BAR_LENGTH = 128;
        private const int BAR_THICKNESS = 12;
        private const int XMARGIN = 10;
        private const int YMARGIN = 10;
        private const int WIN_HEIGHT = BAR_LENGTH;
        private const string CALIBRATION_BAR = "|CB|";
        private static int nBins = 256;
        private static readonly string[] colors = { "White", "Light Gray", "Dark Gray", "Black", "Red", "Green", "Blue", "Yellow", "None" };
        private static readonly string[] locations = { "Upper Right", "Lower Right", "Lower Left", "Upper Left", "At Selection", "Separate Image" };
        private const int UPPER_RIGHT = 0, LOWER_RIGHT = 1, LOWER_LEFT = 2, UPPER_LEFT = 3, AT_SELECTION = 4, SEPARATE_IMAGE = 5;

        private static string sFillColor = colors[0];
        private static string sTextColor = colors[3];
        private static string sLocation = locations[UPPER_RIGHT];
        private static double sZoom = 1.0;
        private static int sNumLabels = 5;
        private static int sFontSize = 12;
        private static int sDecimalPlaces = 0;
        private static bool sFlatten;
        private static bool sBoldText;

        private string fillColor = sFillColor;
        private string textColor = sTextColor;
        private string location = sLocation;
        private double zoom = sZoom;
        private int numLabels = sNumLabels;
        private int fontSize = sFontSize;
        private int decimalPlaces = sDecimalPlaces;
        private bool flatten = sFlatten;
        private bool boldText = sBoldText;

        private ImagePlus imp;
        private ImageStatistics stats;
        private Calibration cal;
        private int winWidth;
        private int fontHeight;
        private bool showUnit;
        private readonly string boxOutlineColor = colors[8];
        private readonly string barOutlineColor = colors[3];
        private int insetPad;
        private bool decimalPlacesChanged;

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null)
                return;
            if (imp.getBitDepth() == 24 || imp.getCompositeMode() == IJ.COMPOSITE)
            {
                IJ.error("Calibration Bar", "RGB and composite images are not supported");
                return;
            }
            if (imp.getRoi() != null && imp.getRoi().isArea())
                location = locations[AT_SELECTION];
            else if (location.Equals(locations[AT_SELECTION]))
                location = locations[UPPER_RIGHT];

            ImageCanvas ic = imp.getCanvas();
            double mag = ic != null ? ic.getMagnification() : 1.0;
            if (zoom <= 1 && mag < 1)
                zoom = 1.0 / mag;
            insetPad = (imp.getWidth() + imp.getHeight()) / 100;
            if (insetPad < 4)
                insetPad = 4;
            updateColorBar();

            if (IJ.isMacro())
            {
                flatten = true;
                fillColor = colors[0];
                textColor = colors[3];
                location = locations[UPPER_RIGHT];
                zoom = 1;
                numLabels = 5;
                fontSize = 12;
                decimalPlaces = 0;
            }

            if (!showDialog())
            {
                Overlay ov = imp.getOverlay();
                if (ov != null)
                {
                    ov.remove(CALIBRATION_BAR);
                    ov.setIsCalibrationBar(false);
                    imp.draw();
                }
                return;
            }

            updateColorBar();
            bool separate = location.Equals(locations[SEPARATE_IMAGE]);
            if (flatten || separate)
            {
                imp.deleteRoi();
                if (IJ.GetInstance() != null)
                    IJ.wait(100);
                ImagePlus imp2 = null;
                if (!separate)
                {
                    imp2 = imp.flatten();
                    imp2.setTitle(imp.getTitle() + " with bar");
                }
                Overlay overlay = imp.getOverlay();
                if (overlay != null)
                {
                    if (separate)
                    {
                        Overlay overlaySep = overlay.duplicate();
                        overlay.setIsCalibrationBar(false);
                        for (int jj = overlaySep.size() - 1; jj >= 0; jj--)
                        {
                            Roi r0 = overlaySep.get(jj);
                            if (r0.getName() == null || !r0.getName().Equals(CALIBRATION_BAR))
                                overlaySep.remove(r0);
                        }
                        if (overlaySep.size() > 0)
                        {
                            Rectangle r = overlaySep.get(0).getBounds();
                            overlaySep.translate(-r.X, -r.Y);
                            ImagePlus impSep = IJ.createImage("CBar", "RGB", Math.Max(1, r.Width), Math.Max(1, r.Height), 1);
                            impSep.setOverlay(overlaySep);
                            impSep = impSep.flatten();
                            impSep.setTitle("CBar");
                            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                                impSep.Show();
                            else
                                WindowManager.setTempCurrentImage(impSep);
                        }
                    }
                    overlay.remove(CALIBRATION_BAR);
                    imp.draw();
                }
                if (imp2 != null)
                {
                    if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                        imp2.Show();
                    else
                        WindowManager.setTempCurrentImage(imp2);
                }
            }
        }

        private void updateColorBar()
        {
            Roi roi = imp.getRoi();
            if (roi != null && location.Equals(locations[AT_SELECTION]))
            {
                Rectangle r = roi.getBounds();
                drawBarAsOverlay(imp, r.X, r.Y);
            }
            else if (location.Equals(locations[UPPER_LEFT]))
            {
                drawBarAsOverlay(imp, insetPad, insetPad);
            }
            else if (location.Equals(locations[UPPER_RIGHT]))
            {
                calculateWidth();
                drawBarAsOverlay(imp, imp.getWidth() - insetPad - winWidth, insetPad);
            }
            else if (location.Equals(locations[LOWER_LEFT]))
            {
                drawBarAsOverlay(imp, insetPad, imp.getHeight() - (int)(WIN_HEIGHT * zoom + 2 * (int)(YMARGIN * zoom)) - (int)(insetPad * zoom));
            }
            else if (location.Equals(locations[LOWER_RIGHT]))
            {
                calculateWidth();
                drawBarAsOverlay(imp, imp.getWidth() - winWidth - insetPad,
                    imp.getHeight() - (int)(WIN_HEIGHT * zoom + 2 * (int)(YMARGIN * zoom)) - insetPad);
            }
            else if (location.Equals(locations[SEPARATE_IMAGE]))
            {
                drawBarAsOverlay(imp, insetPad, insetPad);
            }
            imp.updateAndDraw();
        }

        private bool showDialog()
        {
            var gd = new LiveDialog(this, "Calibration Bar");
            gd.addChoice("Location:", locations, location);
            gd.addChoice("Fill color: ", colors, fillColor);
            gd.addChoice("Label color: ", colors, textColor);
            gd.addNumericField("Number of labels:", numLabels, 0);
            gd.addNumericField("Decimal places:", decimalPlaces, 0);
            gd.addNumericField("Font size:", fontSize, 0);
            gd.addNumericField("Zoom factor:", zoom, 1);
            string[] labels = { "Bold text", "Overlay", "Show unit" };
            bool[] states = { boldText, !flatten, showUnit };
            gd.setInsets(10, 30, 0);
            gd.addCheckboxGroup(2, 2, labels, states);
            var checkboxes = gd.getCheckboxes();
            if (checkboxes != null && checkboxes.Count > 1 && checkboxes[1] is CheckBox overlayBox)
            {
                if (location.Equals(locations[SEPARATE_IMAGE]))
                    overlayBox.Enabled = false;
            }
            gd.AttachLiveHandlers();
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            location = gd.getNextChoice();
            fillColor = gd.getNextChoice();
            textColor = gd.getNextChoice();
            numLabels = (int)gd.getNextNumber();
            decimalPlaces = (int)gd.getNextNumber();
            fontSize = (int)gd.getNextNumber();
            zoom = gd.getNextNumber();
            boldText = gd.getNextBoolean();
            flatten = !gd.getNextBoolean();
            showUnit = gd.getNextBoolean();
            if (!IJ.isMacro())
            {
                sFlatten = flatten;
                sFillColor = fillColor;
                sTextColor = textColor;
                sLocation = location;
                sZoom = zoom;
                sNumLabels = numLabels;
                sFontSize = fontSize;
                sDecimalPlaces = decimalPlaces;
                sBoldText = boldText;
            }
            return true;
        }

        private void drawBarAsOverlay(ImagePlus imp, int x, int y)
        {
            Roi roi = imp.getRoi();
            if (roi != null)
                imp.deleteRoi();
            stats = imp.getStatistics(Measurements.MIN_MAX, nBins);
            if (roi != null)
                imp.setRoi(roi);
            cal = imp.getCalibration();
            Overlay overlay = imp.getOverlay();
            if (overlay == null)
                overlay = new Overlay();
            else
                overlay.remove(CALIBRATION_BAR);

            int maxTextWidth = addText(null, 0, 0);
            winWidth = (int)(XMARGIN * zoom) + 5 + (int)(BAR_THICKNESS * zoom) + maxTextWidth + (int)((XMARGIN / 2.0) * zoom);
            if (x == -1 && y == -1)
                return;

            Color c = getColor(fillColor);
            if (!c.IsEmpty)
            {
                Roi r = new Roi(x, y, winWidth, (int)(WIN_HEIGHT * zoom + 2 * (int)(YMARGIN * zoom)));
                r.setFillColor(c);
                overlay.add(r, CALIBRATION_BAR);
            }
            int xOffset = x;
            int yOffset = y;
            if (decimalPlaces == -1)
                decimalPlaces = Analyzer.getPrecision();
            x = (int)(XMARGIN * zoom) + xOffset;
            y = (int)(YMARGIN * zoom) + yOffset;
            addVerticalColorBar(overlay, x, y, (int)(BAR_THICKNESS * zoom), (int)(BAR_LENGTH * zoom));
            addText(overlay, x + (int)(BAR_THICKNESS * zoom), y);
            _ = getColor(boxOutlineColor);
            overlay.setIsCalibrationBar(true);
            if (imp.getCompositeMode() > 0)
            {
                for (int i = 0; i < overlay.size(); i++)
                    overlay.get(i).setPosition(imp.getC(), 0, 0);
            }
            imp.setOverlay(overlay);
        }

        private void addVerticalColorBar(Overlay overlay, int x, int y, int thickness, int length)
        {
            int width = thickness;
            int height = length;
            byte[] rLUT, gLUT, bLUT;
            int mapSize;
            ColorModel cm = imp.getProcessor().getCurrentColorModel();
            if (cm is IndexColorModel m)
            {
                mapSize = m.getMapSize();
                rLUT = new byte[mapSize];
                gLUT = new byte[mapSize];
                bLUT = new byte[mapSize];
                m.getReds(rLUT);
                m.getGreens(gLUT);
                m.getBlues(bLUT);
            }
            else
            {
                mapSize = 256;
                rLUT = new byte[mapSize];
                gLUT = new byte[mapSize];
                bLUT = new byte[mapSize];
                for (int i = 0; i < mapSize; i++)
                {
                    rLUT[i] = (byte)i;
                    gLUT[i] = (byte)i;
                    bLUT[i] = (byte)i;
                }
            }
            double nColors = mapSize;
            int start = 0;
            ImageProcessor ipOrig = imp.getProcessor();
            if (ipOrig is ByteProcessor)
            {
                int min = (int)ipOrig.getMin();
                if (min < 0) min = 0;
                int max = (int)ipOrig.getMax();
                if (max > 255) max = 255;
                nColors = max - min + 1;
                start = min;
            }
            int barPx = Math.Max(1, (int)(BAR_LENGTH * zoom));
            for (int i = 0; i < barPx; i++)
            {
                int iMap = start + (int)Math.Round((i * nColors) / barPx);
                if (iMap >= mapSize) iMap = mapSize - 1;
                if (iMap < 0) iMap = 0;
                int j = barPx - i - 1;
                Line line = new Line(x, j + y, thickness + x, j + y);
                line.setStrokeColor(Color.FromArgb(rLUT[iMap] & 0xff, gLUT[iMap] & 0xff, bLUT[iMap] & 0xff));
                line.setStrokeWidth(STROKE_WIDTH);
                overlay.add(line, CALIBRATION_BAR);
            }

            Color c = getColor(barOutlineColor);
            if (!c.IsEmpty)
            {
                Roi r = new Roi(x, y, width, height);
                r.setStrokeColor(c);
                r.setStrokeWidth(1.0);
                overlay.add(r, CALIBRATION_BAR);
            }
        }

        private int addText(Overlay overlay, int x, int y)
        {
            Color c = getColor(textColor);
            if (c.IsEmpty || numLabels <= 0)
                return 0;
            double barStep = BAR_LENGTH * zoom;
            if (numLabels > 2)
                barStep /= (numLabels - 1);
            else if (numLabels == 2)
                barStep = BAR_LENGTH * zoom;

            FontStyle fontStyle = boldText ? FontStyle.Bold : FontStyle.Regular;
            Font font = new Font("SansSerif", fontSize < 9 ? 9f : (float)(fontSize * zoom), fontStyle);
            int maxLength = 0;
            using Bitmap bi = new Bitmap(1, 1);
            using Graphics g = Graphics.FromImage(bi);
            FontMetrics metrics = new FontMetrics(g, font);
            fontHeight = metrics.getHeight();

            for (int i = 0; i < numLabels; i++)
            {
                int yLabel = (int)Math.Round(y + BAR_LENGTH * zoom - i * barStep - 1);
                Calibration curCal = imp.getCalibration();
                string s = showUnit ? curCal.getValueUnit() : "";
                ImageProcessor ipOrig = imp.getProcessor();
                double min = ipOrig.getMin();
                double max = ipOrig.getMax();
                if (ipOrig is ByteProcessor)
                {
                    if (min < 0) min = 0;
                    if (max > 255) max = 255;
                }
                double denom = numLabels > 1 ? (numLabels - 1) : 1.0;
                double grayLabel = min + ((max - min) / denom) * i;
                if (curCal.calibrated())
                {
                    grayLabel = curCal.getCValue(grayLabel);
                    double cmin = curCal.getCValue(min);
                    double cmax = curCal.getCValue(max);
                    if (!decimalPlacesChanged && decimalPlaces == 0 && ((int)cmax != cmax || (int)cmin != cmin))
                        decimalPlaces = 2;
                }
                string todisplay = d2s(grayLabel) + " " + s;
                if (overlay != null)
                {
                    TextRoi label = new TextRoi(todisplay, x + 5, yLabel + fontHeight / 2.0, font);
                    label.setStrokeColor(c);
                    overlay.add(label, CALIBRATION_BAR);
                }
                int iLength = (int)Math.Ceiling(metrics.StringWidth(todisplay));
                if (iLength > maxLength)
                    maxLength = iLength + 5;
            }
            return maxLength;
        }

        private string d2s(double d) => IJ.d2s(d, decimalPlaces);

        private static Color getColor(string colorName)
        {
            if (colorName.Equals(colors[0])) return Color.White;
            if (colorName.Equals(colors[1])) return Color.LightGray;
            if (colorName.Equals(colors[2])) return Color.DarkGray;
            if (colorName.Equals(colors[3])) return Color.Black;
            if (colorName.Equals(colors[4])) return Color.Red;
            if (colorName.Equals(colors[5])) return Color.Green;
            if (colorName.Equals(colors[6])) return Color.Blue;
            if (colorName.Equals(colors[7])) return Color.Yellow;
            if (colorName.Equals(colors[8])) return Color.Empty;
            return Color.White;
        }

        private void calculateWidth()
        {
            drawBarAsOverlay(imp, -1, -1);
        }

        private sealed class LiveDialog : GenericDialog
        {
            private readonly CalibrationBar owner;

            public LiveDialog(CalibrationBar owner, string title)
                : base(title)
            {
                this.owner = owner;
            }

            public void AttachLiveHandlers()
            {
                if (numberField != null)
                {
                    for (int idx = 0; idx < numberField.Count; idx++)
                    {
                        if (numberField[idx] is TextBox tb)
                        {
                            int fieldIdx = idx;
                            tb.TextChanged += (_, _) => OnNumberChanged(fieldIdx, tb.Text);
                        }
                    }
                }
                if (choice != null)
                {
                    foreach (object obj in choice)
                    {
                        if (obj is ComboBox cb)
                            cb.SelectedIndexChanged += (_, _) => OnChoiceOrCheckChanged();
                    }
                }
                if (checkbox != null)
                {
                    foreach (object obj in checkbox)
                    {
                        if (obj is CheckBox chk)
                            chk.CheckedChanged += (_, _) => OnChoiceOrCheckChanged();
                    }
                }
            }

            private void OnNumberChanged(int fieldIdx, string text)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;
                double val = Tools.parseDouble(text, double.NaN);
                if (double.IsNaN(val))
                    return;
                bool needsRefresh = false;
                if (fieldIdx == 0)
                {
                    int i = (int)val;
                    if (i >= 1)
                    {
                        owner.numLabels = i;
                        needsRefresh = true;
                    }
                }
                else if (fieldIdx == 1)
                {
                    int i = (int)val;
                    if (i >= 0)
                    {
                        owner.decimalPlaces = i;
                        owner.decimalPlacesChanged = true;
                        needsRefresh = true;
                    }
                }
                else if (fieldIdx == 2)
                {
                    int i = (int)val;
                    if (i >= 1)
                    {
                        owner.fontSize = i;
                        needsRefresh = true;
                    }
                }
                else if (fieldIdx == 3)
                {
                    if (val > 0)
                    {
                        owner.zoom = val;
                        needsRefresh = true;
                    }
                }
                if (needsRefresh)
                    owner.updateColorBar();
            }

            private void OnChoiceOrCheckChanged()
            {
                if (choice != null && choice.Count >= 3)
                {
                    owner.location = (choice[0] as ComboBox)?.SelectedItem?.ToString() ?? owner.location;
                    owner.fillColor = (choice[1] as ComboBox)?.SelectedItem?.ToString() ?? owner.fillColor;
                    owner.textColor = (choice[2] as ComboBox)?.SelectedItem?.ToString() ?? owner.textColor;
                }
                if (checkbox != null && checkbox.Count >= 3)
                {
                    owner.boldText = (checkbox[0] as CheckBox)?.Checked ?? owner.boldText;
                    bool overlayOn = (checkbox[1] as CheckBox)?.Checked ?? !owner.flatten;
                    owner.flatten = !overlayOn;
                    owner.showUnit = (checkbox[2] as CheckBox)?.Checked ?? owner.showUnit;
                    if (checkbox[1] is CheckBox overlayBox)
                        overlayBox.Enabled = !owner.location.Equals(locations[SEPARATE_IMAGE]);
                }
                owner.updateColorBar();
            }
        }
    }
}
