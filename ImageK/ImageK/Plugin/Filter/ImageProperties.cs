using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /** Implements the Image/Properties command. */
    public class ImageProperties : BasePlugInFilter
    {
        private const string SAME = "-";
        private const int NANOMETER = 0, MICROMETER = 1, MILLIMETER = 2, CENTIMETER = 3,
            METER = 4, KILOMETER = 5, INCH = 6, FOOT = 7, MILE = 8, PIXEL = 9, OTHER_UNIT = 10;

        private ImagePlus imp;
        private int oldUnitIndex;
        private double oldUnitsPerCm;
        private ArrayList nfields, sfields;
        private bool duplicatePixelWidth = true;
        private string calUnit;
        private double calPixelWidth, calPixelHeight, calPixelDepth;
        private TextBox pixelWidthField, pixelHeightField, pixelDepthField;
        private int textChangedCount;
        private bool updatingFields;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            showDialog(imp);
        }

        private void showDialog(ImagePlus imp)
        {
            string options = Macro.GetOptions();
            bool legacyMacro = false;
            if (options != null)
            {
                string options2 = options.Replace(" depth=", " slices=").Replace(" interval=", " frame=");
                Macro.setOptions(options2);
                if (options.Contains("unit="))
                    legacyMacro = true;
            }
            Calibration cal = imp.getCalibration();
            Calibration calOrig = cal.copy();
            oldUnitIndex = getUnitIndex(cal.getUnit());
            oldUnitsPerCm = getUnitsPerCm(oldUnitIndex);
            int stackSize = imp.getImageStackSize();
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            bool global1 = imp.getGlobalCalibration() != null;
            bool global2;
            int digits = cal.pixelWidth < 1.0 || cal.pixelHeight < 1.0 || cal.pixelDepth < 1.0 ? 7 : 4;
            string xunit = cal.getXUnit();
            string yunit = cal.getYUnit();
            string zunit = cal.getZUnit();

            GenericDialog gd = new GenericDialog(imp.getTitle());
            gd.addNumericField("Channels (c):", channels, 0);
            gd.addNumericField("Slices (z):", slices, 0);
            gd.addNumericField("Frames (t):", frames, 0);
            gd.setInsets(0, 5, 0);
            gd.addMessage("Note: c*z*t must equal " + stackSize, null, Color.DarkGray);
            gd.setInsets(15, 0, 0);
            if (legacyMacro)
                gd.addStringField("Unit of length:", cal.getUnit());
            int fieldWidth = 9;
            gd.addNumericField("Pixel_width:", cal.pixelWidth, digits, fieldWidth, null);
            gd.addToSameRow();
            gd.addStringField("_", xunit, 5);
            gd.addNumericField("Pixel_height:", cal.pixelHeight, digits, fieldWidth, null);
            gd.addToSameRow();
            gd.addStringField("_", yunit.Equals(xunit) ? SAME : yunit, 5);
            gd.addNumericField("Voxel_depth:", cal.pixelDepth, digits, fieldWidth, null);
            gd.addToSameRow();
            gd.addStringField("_", zunit.Equals(xunit) ? SAME : zunit, 5);
            gd.setInsets(10, 0, 5);
            double interval = cal.frameInterval;
            string intervalStr = IJ.d2s(interval, (int)interval == interval ? 0 : 2) + " " + cal.getTimeUnit();
            gd.addStringField("Frame interval:", intervalStr);
            string xo = cal.xOrigin == (int)cal.xOrigin ? IJ.d2s(cal.xOrigin, 0) : IJ.d2s(cal.xOrigin, 2);
            string yo = cal.yOrigin == (int)cal.yOrigin ? IJ.d2s(cal.yOrigin, 0) : IJ.d2s(cal.yOrigin, 2);
            string zo = "";
            if (imp.getNSlices() > 1)
            {
                zo = cal.zOrigin == (int)cal.zOrigin ? IJ.d2s(cal.zOrigin, 0) : IJ.d2s(cal.zOrigin, 2);
                zo = "," + zo;
            }
            gd.addStringField("Origin (pixels):", xo + "," + yo + zo);
            gd.setInsets(5, 20, 0);
            gd.addCheckbox("Invert Y coordinates", cal.getInvertY());
            gd.addCheckbox("Global", global1);

            calUnit = cal.getUnit();
            calPixelWidth = cal.pixelWidth;
            calPixelHeight = cal.pixelHeight;
            calPixelDepth = cal.pixelDepth;

            if (!IJ.isMacro())
            {
                nfields = gd.getNumericFields();
                sfields = gd.getStringFields();
                if (nfields != null && nfields.Count >= 6)
                {
                    pixelWidthField = nfields[3] as TextBox;
                    pixelHeightField = nfields[4] as TextBox;
                    pixelDepthField = nfields[5] as TextBox;
                    for (int i = 0; i < nfields.Count; i++)
                    {
                        if (nfields[i] is TextBox tb)
                            tb.TextChanged += onFieldTextChanged;
                    }
                }
                if (sfields != null)
                {
                    for (int i = 0; i < sfields.Count; i++)
                    {
                        if (sfields[i] is TextBox tb)
                            tb.TextChanged += onFieldTextChanged;
                    }
                }
            }

            gd.showDialog();
            if (gd.wasCanceled())
                return;

            channels = (int)gd.getNextNumber();
            if (channels < 1) channels = 1;
            slices = (int)gd.getNextNumber();
            if (slices < 1) slices = 1;
            frames = (int)gd.getNextNumber();
            if (frames < 1) frames = 1;
            if (channels * slices * frames == stackSize)
            {
                imp.setDimensions(channels, slices, frames);
                if ((channels > 1 && (slices > 1 || frames > 1)) || (slices > 1 && frames > 1))
                    imp.setOpenAsHyperStack(true);
            }
            else
            {
                IJ.error("Properties", "The product of channels (" + channels + "), slices (" + slices
                    + ")\n and frames (" + frames + ") must equal the stack size (" + stackSize + ").");
            }

            string unit = "";
            if (legacyMacro)
                unit = gd.getNextString();
            double pixelWidth = gd.getNextNumber();
            string xunit2 = gd.getNextString();
            double pixelHeight = gd.getNextNumber();
            string yunit2 = gd.getNextString();
            double pixelDepth = gd.getNextNumber();
            string zunit2 = gd.getNextString();
            if (legacyMacro)
            {
                if (!unit.Equals(cal.getUnit()))
                {
                    cal.setYUnit(null);
                    cal.setZUnit(null);
                }
                cal.setUnit(unit);
            }
            else
            {
                if (!xunit2.Equals(xunit))
                    cal.setXUnit(xunit2);
                if (!yunit2.Equals(yunit) && !yunit2.Equals(SAME))
                    cal.setYUnit(yunit2);
                if (!zunit2.Equals(zunit) && !zunit2.Equals(SAME))
                    cal.setZUnit(zunit2);
                unit = xunit2;
            }
            if (string.IsNullOrEmpty(unit) || unit.Equals("none", StringComparison.OrdinalIgnoreCase) || pixelWidth == 0.0)
            {
                cal.setUnit(null);
                cal.pixelWidth = 1.0;
                cal.pixelHeight = 1.0;
                cal.pixelDepth = 1.0;
            }
            else
            {
                cal.pixelWidth = pixelWidth;
                cal.pixelHeight = pixelHeight;
                cal.pixelDepth = pixelDepth;
            }

            string frameInterval = validateInterval(gd.getNextString() ?? "");
            string[] intAndUnit = Tools.split(frameInterval, " -");
            interval = intAndUnit.Length >= 1 ? Tools.parseDouble(intAndUnit[0]) : double.NaN;
            cal.frameInterval = double.IsNaN(interval) ? 0.0 : interval;
            string timeUnit = intAndUnit.Length >= 2 ? intAndUnit[1] : "sec";
            if (timeUnit == "sec" && cal.frameInterval <= 2.0 && cal.frameInterval >= 1.0 / 30.0)
                cal.fps = 1.0 / cal.frameInterval;
            if (timeUnit == "usec")
                timeUnit = IJ.micronSymbol + "sec";
            cal.setTimeUnit(timeUnit);

            string[] origin = Tools.split(gd.getNextString() ?? "", " ,");
            double x = origin.Length >= 1 ? Tools.parseDouble(origin[0]) : double.NaN;
            double y = origin.Length >= 2 ? Tools.parseDouble(origin[1]) : double.NaN;
            double z = origin.Length >= 3 ? Tools.parseDouble(origin[2]) : double.NaN;
            cal.xOrigin = double.IsNaN(x) ? 0.0 : x;
            cal.yOrigin = double.IsNaN(y) ? cal.xOrigin : y;
            cal.zOrigin = double.IsNaN(z) ? 0.0 : z;

            cal.setInvertY(gd.getNextBoolean());
            global2 = gd.getNextBoolean();
            if (!cal.equals(calOrig))
                imp.setCalibration(cal);
            imp.setGlobalCalibration(global2 ? cal : null);
            imp.repaintWindow();
            if (global2 && global2 != global1)
                FileOpener.setShowConflictMessage(true);
        }

        private static string validateInterval(string interval)
        {
            if (interval.IndexOf(' ') != -1)
                return interval;
            int firstLetter = -1;
            for (int i = 0; i < interval.Length; i++)
            {
                if (char.IsLetter(interval[i]))
                {
                    firstLetter = i;
                    break;
                }
            }
            if (firstLetter > 0 && firstLetter <= interval.Length - 1)
                interval = interval.Substring(0, firstLetter) + " " + interval.Substring(firstLetter);
            return interval;
        }

        private double getNewScale(string newUnit, double oldScale)
        {
            if (oldUnitsPerCm == 0.0) return 0.0;
            double newScale = 0.0;
            int newUnitIndex = getUnitIndex(newUnit);
            if (newUnitIndex != oldUnitIndex)
            {
                double newUnitsPerCm = getUnitsPerCm(newUnitIndex);
                if (oldUnitsPerCm != 0.0 && newUnitsPerCm != 0.0)
                    newScale = oldScale * (oldUnitsPerCm / newUnitsPerCm);
            }
            return newScale;
        }

        private static int getUnitIndex(string unit)
        {
            if (unit == null)
                return OTHER_UNIT;
            unit = unit.ToLowerInvariant();
            if (unit == "cm" || unit.StartsWith("cent"))
                return CENTIMETER;
            if (unit == "mm" || unit.StartsWith("milli"))
                return MILLIMETER;
            if (unit.StartsWith("inch"))
                return INCH;
            if (unit.StartsWith("" + IJ.micronSymbol) || unit.StartsWith("u") || unit.StartsWith("micro"))
                return MICROMETER;
            if (unit == "nm" || unit.StartsWith("nano"))
                return NANOMETER;
            if (unit == "m" || unit.StartsWith("meter"))
                return METER;
            if (unit == "km" || unit.StartsWith("kilo"))
                return KILOMETER;
            if (unit == "ft" || unit == "foot" || unit == "feet")
                return FOOT;
            if (unit == "mi" || unit.StartsWith("mile"))
                return MILE;
            return OTHER_UNIT;
        }

        private static double getUnitsPerCm(int unitIndex)
        {
            switch (unitIndex)
            {
                case NANOMETER: return 10000000.0;
                case MICROMETER: return 10000.0;
                case MILLIMETER: return 10.0;
                case CENTIMETER: return 1.0;
                case METER: return 0.01;
                case KILOMETER: return 0.00001;
                case INCH: return 0.3937;
                case FOOT: return 0.0328083;
                case MILE: return 0.000006213;
                default: return 0.0;
            }
        }

        private void onFieldTextChanged(object sender, EventArgs e)
        {
            if (updatingFields || pixelWidthField == null || pixelHeightField == null || pixelDepthField == null || sfields == null || sfields.Count == 0)
                return;
            updatingFields = true;
            try
            {
                textChangedCount++;
                double newPixelWidth = calPixelWidth;
                string newWidthText = pixelWidthField.Text;
                if (sender == pixelWidthField)
                    newPixelWidth = Tools.parseDouble(newWidthText, -99);
                double newPixelHeight = calPixelHeight;
                if (sender == pixelHeightField)
                {
                    string newHeightText = pixelHeightField.Text;
                    newPixelHeight = Tools.parseDouble(newHeightText, -99);
                    if (!newHeightText.Equals(newWidthText))
                        duplicatePixelWidth = false;
                }
                double newPixelDepth = calPixelDepth;
                if (sender == pixelDepthField)
                {
                    string newDepthText = pixelDepthField.Text;
                    newPixelDepth = Tools.parseDouble(newDepthText, -99);
                    if (!newDepthText.Equals(newWidthText))
                        duplicatePixelWidth = false;
                }
                if (textChangedCount == 1 && (calPixelHeight != 1.0 || calPixelDepth != 1.0))
                    duplicatePixelWidth = false;
                if (sender == pixelWidthField && newPixelWidth != -99 && duplicatePixelWidth)
                {
                    pixelHeightField.Text = newWidthText;
                    pixelDepthField.Text = newWidthText;
                    calPixelHeight = calPixelWidth;
                    calPixelDepth = calPixelWidth;
                }
                calPixelWidth = newPixelWidth;
                calPixelHeight = newPixelHeight;
                calPixelDepth = newPixelDepth;
                if (sfields[0] is TextBox unitField)
                {
                    string newUnit = unitField.Text;
                    if (!newUnit.Equals(calUnit))
                    {
                        double oldXScale = newPixelWidth != 0 ? 1.0 / newPixelWidth : 0;
                        double oldYScale = newPixelHeight != 0 ? 1.0 / newPixelHeight : 0;
                        double oldZScale = newPixelDepth != 0 ? 1.0 / newPixelDepth : 0;
                        double newXScale = getNewScale(newUnit, oldXScale);
                        double newYScale = getNewScale(newUnit, oldYScale);
                        double newZScale = getNewScale(newUnit, oldZScale);
                        if (newXScale != 0.0)
                        {
                            double w = 1.0 / newXScale;
                            double h = 1.0 / newYScale;
                            double d = 1.0 / newZScale;
                            int digits = w < 1.0 || h < 1.0 || d < 1.0 ? 7 : 4;
                            pixelWidthField.Text = IJ.d2s(w, digits);
                            pixelHeightField.Text = IJ.d2s(h, digits);
                            pixelDepthField.Text = IJ.d2s(d, digits);
                            calPixelWidth = w;
                            calPixelHeight = h;
                            calPixelDepth = d;
                            oldUnitIndex = getUnitIndex(newUnit);
                            oldUnitsPerCm = getUnitsPerCm(oldUnitIndex);
                        }
                        calUnit = newUnit;
                    }
                }
            }
            finally
            {
                updatingFields = false;
            }
        }
    }
}
