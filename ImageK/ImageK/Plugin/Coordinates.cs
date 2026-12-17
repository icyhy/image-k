using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin.Frame;

namespace ImageK.Plugin
{
    /**
     * Implements the Image/Adjust/Coordinates command.
     */
    public class Coordinates : PlugIn, DialogListener
    {
        private const string SAME_AS_X = "<same as x unit>";
        private const int IMAGE = 0, ROI_BOUNDS = 1, POINT = 2;
        private int mode = IMAGE;
        private bool isStack;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            int imageHeight = imp.getHeight();
            Calibration cal = imp.getCalibration();
            Roi roi = imp.getRoi();
            RectangleF bounds;
            int numSlices = imp.getNSlices();
            int currSlice = imp.getCurrentSlice();
            isStack = numSlices > 1;
            if (roi != null)
            {
                bounds = roi.getFloatBounds();
                if (bounds.Width == 0 && bounds.Height == 0)
                    mode = POINT;
                else
                    mode = ROI_BOUNDS;
            }
            else
            {
                bounds = new RectangleF(0, 0, imp.getWidth(), imp.getHeight());
            }

            string title = (mode == IMAGE ? "Image" : "Selection") + " Coordinates";
            if (mode == POINT)
                title = "Point Coordinates";

            GenericDialog gd = new GenericDialog(title);
            if (mode == POINT)
            {
                gd.addNumericField("X:", cal.getX(bounds.X), 2, 8, "");
                gd.addNumericField("Y:", cal.getY(bounds.Y, imageHeight), 2, 8, "");
                if (isStack)
                    gd.addNumericField("Z:", cal.getZ(currSlice - 1), 2, 8, "");
            }
            else
            {
                gd.addNumericField("Left:", cal.getX(bounds.X), 2, 8, "");
                gd.addNumericField("Right:", cal.getX(bounds.X + bounds.Width), 2, 8, "");
                gd.addNumericField("Top:", cal.getY(bounds.Y, imageHeight), 2, 8, "");
                gd.addNumericField("Bottom:", cal.getY(bounds.Y + bounds.Height, imageHeight), 2, 8, "");
                if (isStack)
                {
                    gd.addNumericField("Front:", cal.getZ(0), 2, 8, "");
                    gd.addNumericField("Back:", cal.getZ(numSlices), 2, 8, "");
                }
            }

            string xUnit = cal.getUnit();
            string yUnit = cal.getYUnit();
            string zUnit = cal.getZUnit();
            gd.addStringField("X_unit:", xUnit, 18);
            gd.addStringField("Y_unit:", yUnit.Equals(xUnit) ? SAME_AS_X : yUnit, 18);
            if (isStack)
                gd.addStringField("Z_unit:", zUnit.Equals(xUnit) ? SAME_AS_X : zUnit, 18);
            gd.addDialogListener(this);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            if (mode == POINT)
            {
                double x = gd.getNextNumber();
                double y = gd.getNextNumber();
                if (gd.invalidNumber())
                {
                    IJ.error("Invalid number");
                    return;
                }
                cal.xOrigin = coordinate2offset(x, bounds.X, cal.pixelWidth);
                cal.yOrigin = coordinate2offset(y, bounds.Y, cal.getInvertY() ? -cal.pixelHeight : cal.pixelHeight);
                if (isStack)
                {
                    double z = gd.getNextNumber();
                    if (gd.invalidNumber())
                    {
                        IJ.error("Invalid number");
                        return;
                    }
                    cal.zOrigin = coordinate2offset(z, currSlice - 1, cal.pixelDepth);
                }
            }
            else
            {
                double xl = gd.getNextNumber();
                double xr = gd.getNextNumber();
                double yt = gd.getNextNumber();
                double yb = gd.getNextNumber();
                if (gd.invalidNumber())
                {
                    IJ.error("Invalid number");
                    return;
                }
                cal.pixelWidth = (xr - xl) / bounds.Width;
                cal.pixelHeight = (yb - yt) / bounds.Height;
                cal.xOrigin = coordinate2offset(xl, bounds.X, cal.pixelWidth);
                cal.yOrigin = coordinate2offset(yt, bounds.Y, cal.pixelHeight);
                cal.setInvertY(cal.pixelHeight < 0);
                if (isStack)
                {
                    double zf = gd.getNextNumber();
                    double zl = gd.getNextNumber();
                    cal.pixelDepth = (zl - zf) / numSlices;
                    cal.zOrigin = coordinate2offset(zf, 0, cal.pixelDepth);
                }
                if (cal.pixelHeight < 0)
                    cal.pixelHeight = -cal.pixelHeight;
            }

            string xUnit2 = gd.getNextString();
            bool xUnitChanged = !xUnit2.Equals(xUnit);
            if (xUnitChanged)
                cal.setXUnit(xUnit2);
            string yUnit2 = gd.getNextString();
            bool yUnitChanged = !yUnit2.Equals(yUnit) && !yUnit2.Equals(SAME_AS_X);
            if (yUnitChanged)
                cal.setYUnit(yUnit2);
            string zUnit2 = null;
            bool zUnitChanged = false;
            if (isStack)
            {
                zUnit2 = gd.getNextString();
                zUnitChanged = !zUnit2.Equals(zUnit) && !zUnit2.Equals(SAME_AS_X);
                if (zUnitChanged)
                    cal.setZUnit(zUnit2);
            }

            imp.repaintWindow();
            if (IJ.recording())
            {
                if (Recorder.scriptMode())
                {
                    if (xUnitChanged)
                        Recorder.recordCall("imp.getCalibration().setXUnit(\"" + xUnit2 + "\");", true);
                    if (yUnitChanged)
                        Recorder.recordCall("imp.getCalibration().setYUnit(\"" + yUnit2 + "\");", true);
                    if (zUnitChanged)
                        Recorder.recordCall("imp.getCalibration().setZUnit(\"" + zUnit2 + "\");", true);
                }
                else
                {
                    if (xUnitChanged)
                        Recorder.record("Stack.setXUnit", xUnit2);
                    if (yUnitChanged)
                        Recorder.record("Stack.setYUnit", yUnit2);
                    if (zUnitChanged)
                        Recorder.record("Stack.setZUnit", zUnit2);
                }
            }
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (mode == POINT)
            {
                gd.getNextNumber();
                gd.getNextNumber();
                if (isStack)
                    gd.getNextNumber();
                return !gd.invalidNumber();
            }
            double xl = gd.getNextNumber();
            double xr = gd.getNextNumber();
            double yt = gd.getNextNumber();
            double yb = gd.getNextNumber();
            if (isStack)
            {
                double zf = gd.getNextNumber();
                double zl = gd.getNextNumber();
                return !gd.invalidNumber() && (xr > xl) && (yt != yb) && (zl > zf);
            }
            return !gd.invalidNumber() && xr > xl && yt != yb;
        }

        private static double coordinate2offset(double coordinate, double pixelPos, double pixelSize)
        {
            return pixelPos - coordinate / pixelSize;
        }
    }
}
