using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /** Implements the Analyze/Set Scale command. */
    public class ScaleDialog : BasePlugInFilter
    {
        private const string NO_SCALE = "<no scale>";
        private ImagePlus imp;
        private bool scaleChanged;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            double measured = 0.0;
            double known = 0.0;
            double aspectRatio = 1.0;
            string unit = "pixel";
            bool global1 = imp.getGlobalCalibration() != null;
            bool global2;
            Calibration cal = imp.getCalibration();
            Calibration calOrig = cal.copy();
            bool isCalibrated = cal.scaled();
            string length = "0.00";
            string scale = NO_SCALE;
            int digits = 2;
            scaleChanged = false;

            Roi roi = imp.getRoi();
            if (roi != null)
            {
                if (roi is Line ln)
                {
                    FloatPolygon fp = ln.getFloatPoints();
                    if (fp != null && fp.npoints >= 2)
                    {
                        double dx = fp.xpoints[1] - fp.xpoints[0];
                        double dy = fp.ypoints[1] - fp.ypoints[0];
                        measured = Math.Sqrt(dx * dx + dy * dy);
                    }
                    length = IJ.d2s(measured, 2);
                }
                else if (roi.getType() == Roi.RECTANGLE)
                {
                    RectangleF r = roi.getFloatBounds();
                    measured = Math.Max(r.Width, r.Height);
                    length = IJ.d2s(measured, 2);
                }
            }

            if (isCalibrated)
            {
                if (measured != 0.0)
                    known = measured * cal.pixelWidth;
                else
                {
                    measured = 1.0 / cal.pixelWidth;
                    known = 1.0;
                }
                double dscale = measured / known;
                digits = Tools.getDecimalPlaces(dscale);
                unit = cal.getUnit();
                scale = IJ.d2s(dscale, digits) + " pixels/" + unit;
                aspectRatio = cal.pixelHeight / cal.pixelWidth;
            }

            double measuredOrig = measured;
            double knownOrig = known;
            digits = Tools.getDecimalPlaces(measured);
            int asDigits = aspectRatio == 1.0 ? 1 : 3;

            GenericDialog gd = new GenericDialog("Set Scale");
            gd.addNumericField("Distance in pixels:", measured, digits, 8, null);
            gd.addNumericField("Known distance:", known, 2, 8, null);
            gd.addNumericField("Pixel aspect ratio:", aspectRatio, asDigits, 8, null);
            gd.addStringField("Unit of length:", unit);
            gd.addCheckbox("Global", global1);
            gd.addMessage("Scale: " + scale);

            if (!IJ.isMacro())
            {
                ArrayList nfields = gd.getNumericFields();
                ArrayList sfields = gd.getStringFields();
                Control labelCtrl = gd.getMessage() as Control;
                if (nfields != null && nfields.Count >= 3 && sfields != null && sfields.Count >= 1)
                {
                    TextBox distField = nfields[0] as TextBox;
                    TextBox knownField = nfields[1] as TextBox;
                    TextBox unitField = sfields[0] as TextBox;
                    EventHandler onChanged = (sender, _) =>
                    {
                        if (sender == distField || sender == knownField)
                            scaleChanged = true;
                        if (distField == null || knownField == null || unitField == null || labelCtrl == null)
                            return;
                        double m = Tools.parseDouble(distField.Text, double.NaN);
                        double k = Tools.parseDouble(knownField.Text, double.NaN);
                        if (double.IsNaN(m) || double.IsNaN(k))
                        {
                            labelCtrl.Text = "Scale: " + NO_SCALE;
                            return;
                        }
                        string u = unitField.Text ?? "";
                        bool noUnit = u.StartsWith("pixel", StringComparison.OrdinalIgnoreCase) || u.Length == 0;
                        if (k > 0.0 && noUnit && sender == knownField)
                        {
                            u = "unit";
                            unitField.Text = u;
                            noUnit = false;
                        }
                        if (m <= 0.0 || k <= 0.0 || noUnit)
                            labelCtrl.Text = "Scale: " + NO_SCALE;
                        else
                        {
                            double sc = m / k;
                            int dg = Tools.getDecimalPlaces(sc);
                            labelCtrl.Text = "Scale: " + IJ.d2s(sc, dg) + (sc == 1.0 ? " pixel/" : " pixels/") + u;
                        }
                    };
                    if (distField != null) distField.TextChanged += onChanged;
                    if (knownField != null) knownField.TextChanged += onChanged;
                    if (unitField != null) unitField.TextChanged += onChanged;
                }
            }

            gd.showDialog();
            if (gd.wasCanceled())
                return;

            measured = gd.getNextNumber();
            known = gd.getNextNumber();
            aspectRatio = gd.getNextNumber();
            unit = gd.getNextString();
            if (unit == "A")
                unit = "" + IJ.angstromSymbol;
            global2 = gd.getNextBoolean();
            if (measured == known && unit == "unit")
                unit = "pixel";
            if (measured <= 0.0 || known <= 0.0 || unit.StartsWith("pixel", StringComparison.OrdinalIgnoreCase) || unit.Length == 0)
            {
                cal.pixelWidth = 1.0;
                cal.pixelHeight = 1.0;
                cal.pixelDepth = 1.0;
                cal.setUnit("pixel");
            }
            else
            {
                if (scaleChanged || measured != measuredOrig || known != knownOrig || IJ.isMacro())
                {
                    cal.pixelWidth = known / measured;
                    if (cal.pixelDepth == 1.0)
                        cal.pixelDepth = cal.pixelWidth;
                }
                if (aspectRatio != 0.0)
                    cal.pixelHeight = cal.pixelWidth * aspectRatio;
                else
                    cal.pixelHeight = cal.pixelWidth;
                cal.setUnit(unit);
            }
            if (!cal.equals(calOrig))
            {
                imp.setCalibration(cal);
                imp.changes = true;
            }
            imp.setGlobalCalibration(global2 ? cal : null);
            imp.repaintWindow();
            if (global2 && global2 != global1)
                FileOpener.setShowConflictMessage(true);
        }
    }
}
