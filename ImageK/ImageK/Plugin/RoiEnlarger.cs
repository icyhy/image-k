using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;
using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;

namespace ImageK.Plugin
{
    /** This plugin, which enlarges or shrinks selections, implements the Edit/Selection/Enlarge command. */
    public class RoiEnlarger : PlugIn, DialogListener {
	    private const string DISTANCE_KEY = "enlarger.distance";
	    private const string USE_PIXELS_KEY = "enlarger.pixels";
	    private double defaultDistance = Prefs.get(DISTANCE_KEY, 15); // pixels
        private bool defaultUsePixels = Prefs.get(USE_PIXELS_KEY, false);
        private Calibration cal;
        private Label unitsLabel;
        private bool lastUsePixels;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            Roi roi = imp.getRoi();
            if (roi==null || roi.isLine())
            {
                IJ.error("Enlarge", "This command requires an area selection");
                return;
            }
            if (!imp.okToDeleteRoi())
                return;
            double n = showDialog(imp, defaultDistance);
            if (double.IsNaN(n))
                return;
            Prefs.set(DISTANCE_KEY, defaultDistance);
            Prefs.set(USE_PIXELS_KEY, defaultUsePixels);
            Roi roi2 = Math.Abs(n)<256 ? enlarge255(roi, n) : enlarge(roi, n);
            if (roi2!=null)
            {
                imp.setRoi(roi2);
                Roi.setPreviousRoi(roi);
                defaultDistance = n;
            }
            int pixels = (int)Math.Round(n);
            Recorder.recordCall("RoiEnlarger.enlarge(imp, "+pixels+");");
        }

        public static void enlarge(ImagePlus imp, int pixels)
        {
            Roi roi = imp.getRoi();
            if (roi==null || roi.isLine() || (roi is PointRoi))
                return;
            Roi roi2 = Math.Abs(pixels)<256 ? enlarge255(roi, pixels) : enlarge(roi, pixels);
            if (roi2!=null)
                imp.setRoi(roi2);
        }

        public double showDialog(ImagePlus imp, double pixels)
        {
            cal = imp.getCalibration();
            bool scaled = cal.scaled();
            double pixelWidth = cal.pixelWidth;
            bool xyScaleDifferent = scaled && cal.pixelWidth != cal.pixelHeight;
            bool usePixels = defaultUsePixels;
            double n = pixels;
            int decimalPlaces = 0;
            if (scaled && !usePixels)
            {
                n *= pixelWidth;
                decimalPlaces = getDecimalPlaces(pixelWidth, n);
            }
            GenericDialog gd = new GenericDialog("Enlarge Selection");
            gd.addNumericField("Enlarge by", n, decimalPlaces);
            string units = scaled && !usePixels ? cal.getUnits()+"       " : "pixels ";
            gd.addToSameRow();
            gd.addMessage(units.Replace('\n', ' ')); //just in case of a newline character, which would make it a MultiLineLabel
            unitsLabel = (Label)gd.getMessage();
            if (scaled)
            {
                gd.setInsets(0, 20, 0);     //top left bottom
                gd.addCheckbox("Pixel units", usePixels);
            }
            gd.setInsets(10, 0, 0);
            gd.addMessage("Enter negative number to shrink", null, Color.DarkGray);
            if (xyScaleDifferent)
            {
                gd.setInsets(5, 0, 0);
                gd.addMessage(" \n ", null, Color.Red);
            }
            gd.addDialogListener(this);
            lastUsePixels = usePixels;
            if (xyScaleDifferent && Macro.GetOptions()==null)
                updateWarning(gd); //in interactive mode only
            gd.showDialog();
            if (gd.wasCanceled())
                return Double.NaN;
            n = gd.getNextNumber();
            if (scaled)
                usePixels = gd.getNextBoolean();
            pixels = usePixels ? n : n/pixelWidth;
            defaultDistance = pixels;
            defaultUsePixels = usePixels;
            return pixels;
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            ArrayList checkboxes = gd.getCheckboxes();
            CheckBox usePixelsCbx = checkboxes == null || checkboxes.Count == 0 ? null : (CheckBox)checkboxes[0];
            double n = gd.getNextNumber();
            bool usePixels = cal.scaled() ? gd.getNextBoolean() : true;
            if (e != null && usePixelsCbx != null && usePixels != lastUsePixels)
            {
                lastUsePixels = usePixels;
                double pixelWidth = cal.pixelWidth;
                int decimalPlaces = 0;
                if (usePixels)
                {
                    n /= pixelWidth;
                }
                else
                {
                    n *= pixelWidth;
                    decimalPlaces = getDecimalPlaces(pixelWidth, n);
                }
                TextBox numberField = (TextBox)gd.getNumericFields()[0];
                numberField.Text = IJ.d2s(n, decimalPlaces);
                if (unitsLabel != null) unitsLabel.Text = usePixels ? "pixels" : cal.getUnits();
                bool xyScaleDifferent = cal.scaled() && cal.pixelWidth != cal.pixelHeight;
                if (xyScaleDifferent && usePixelsCbx != null) updateWarning(gd);
            }
            return !gd.invalidNumber();
        }

        private void updateWarning(GenericDialog gd)
        {
            CheckBox usePixelsCbx = (CheckBox)gd.getCheckboxes()[0];
            MultiLineLabel warningLabel = (MultiLineLabel)gd.getMessage();
            bool showWarning = !usePixelsCbx.Checked; //warn if not pixels units
            warningLabel.setText(showWarning ? "WARNING: x & y scales differ\nConversion to pixels uses x scale" : " \n ");
        }

        //decimal places for displaying the scaled enlarge/shrink value
        private static int getDecimalPlaces(double pixelWidth, double number)
        {
            if (number == (int)number || pixelWidth == 1) return 0;
            int decimalPlaces = (int)(-Math.Log10(pixelWidth)+1.9);
            if (decimalPlaces < 0) decimalPlaces = 0;
            if (decimalPlaces >9) decimalPlaces = 9;
            return decimalPlaces;
        }

            public static Roi enlarge(Roi roi, double pixels)
            {
                if (pixels==0)
                    return roi;
                int type = roi.getType();
                int n = (int)Math.Round(pixels);
                if (type==Roi.RECTANGLE || type==Roi.OVAL)
                    return enlargeRectOrOval(roi, n);
                if (n<0)
                    return shrink(roi, -n);
                Rectangle bounds = roi.getBounds();
                int width = bounds.Width;
                int height = bounds.Height;
                width += 2*n + 2;
                height += 2*n + 2;
                ImageProcessor ip = new ByteProcessor(width, height);
                ip.invert();
                roi.setLocation(n+1, n+1);
                ip.setColor(0);
                ip.fill(roi);
                ip.setThreshold(0, 0, ImageProcessor.NO_LUT_UPDATE);
                Roi roi2 = (new ThresholdToSelection()).convert(ip);
                Rectangle bounds2 = roi2.getBounds();
                int xoffset = bounds2.X - (n+1);
                int yoffset = bounds2.Y - (n+1);
                roi.setLocation(bounds.X, bounds.Y);
                FloatProcessor edm = new EDM().makeFloatEDM(ip, 0, false);
                edm.setThreshold(0, n, ImageProcessor.NO_LUT_UPDATE);
                roi2 = (new ThresholdToSelection()).convert(edm);
                if (roi2==null)
                    return roi;
                roi2.copyAttributes(roi);
                roi2.setLocation(bounds.X-n+xoffset, bounds.Y-n+yoffset);
                if (roi.getStroke()!=null)
                    roi2.setStroke(roi.getStroke());
                return roi2;
            }

            private static Roi enlargeRectOrOval(Roi roi, int n)
            {
                Rectangle bounds = roi.getBounds();
                bounds.X -= n;
                bounds.Y -= n;
                bounds.Width += 2*n;
                bounds.Height += 2*n;
                if (bounds.Width<=0 || bounds.Height<=0)
                    return roi;
                Roi roi2 = null;
                if (roi.getType()==Roi.RECTANGLE)
                    roi2 = new Roi(bounds.X, bounds.Y, bounds.Width, bounds.Height);
                else
                    roi2 = new OvalRoi(bounds.X, bounds.Y, bounds.Width, bounds.Height);
                roi2.copyAttributes(roi);
                return roi2;
            }

        private static Roi shrink(Roi roi, int n)
        {
            Rectangle bounds = roi.getBounds();
            int width = bounds.Width + 2;
            int height = bounds.Height + 2;
            ImageProcessor ip = new ByteProcessor(width, height);
            roi.setLocation(1, 1);
            ip.setColor(255);
            ip.fill(roi);
            roi.setLocation(bounds.X, bounds.Y);
            FloatProcessor edm = new EDM().makeFloatEDM(ip, 0, false);
            edm.setThreshold(n+1, float.MaxValue, ImageProcessor.NO_LUT_UPDATE);
            Roi roi2 = (new ThresholdToSelection()).convert(edm);
            if (roi2==null)
                return roi;
            Rectangle bounds2 = roi2.getBounds();
            if (bounds2.Width<=0 && bounds2.Height<=0)
                return roi;
            roi2.copyAttributes(roi);
            roi2.setLocation(bounds.X+bounds2.X-1, bounds.Y+bounds2.Y-1);
            return roi2;
        }

        public static Roi enlarge255(Roi roi, double pixels)
        {
            if (pixels==0)
                return roi;
            int type = roi.getType();
            int n = (int)Math.Round(pixels);
            if (type==Roi.RECTANGLE || type==Roi.OVAL)
                return enlargeRectOrOval(roi, n);
            if (n<0)
                return shrink255(roi, -n);
            Rectangle bounds = roi.getBounds();
            int width = bounds.Width;
            int height = bounds.Height;
            width += 2*n + 2;
            height += 2*n + 2;
            ImageProcessor ip = new ByteProcessor(width, height);
            ip.invert();
            roi.setLocation(n+1, n+1);
            ip.setColor(0);
            ip.fill(roi);
            ip.setThreshold(0, 0, ImageProcessor.NO_LUT_UPDATE);
            Roi roi2 = (new ThresholdToSelection()).convert(ip);
            Rectangle bounds2 = roi2.getBounds();
            int xoffset = bounds2.X - (n+1);
            int yoffset = bounds2.Y - (n+1);
            roi.setLocation(bounds.X, bounds.Y);
            bool bb = Prefs.blackBackground;
            Prefs.blackBackground = true;
            new EDM().toEDM(ip);
            Prefs.blackBackground = bb;
            ip.setThreshold(0, n, ImageProcessor.NO_LUT_UPDATE);
            roi2 = (new ThresholdToSelection()).convert(ip);
            if (roi2==null)
                return roi;
            roi2.copyAttributes(roi);
            roi2.setLocation(bounds.X-n+xoffset, bounds.Y-n+yoffset);
            if (roi.getStroke()!=null)
                roi2.setStroke(roi.getStroke());
            return roi2;
        }

        private static Roi shrink255(Roi roi, int n)
        {
            Rectangle bounds = roi.getBounds();
            int width = bounds.Width + 2;
            int height = bounds.Height + 2;
            ImageProcessor ip = new ByteProcessor(width, height);
            roi.setLocation(1, 1);
            ip.setColor(255);
            ip.fill(roi);
            roi.setLocation(bounds.X, bounds.Y);
            bool bb = Prefs.blackBackground;
            Prefs.blackBackground = true;
            new EDM().toEDM(ip);
            Prefs.blackBackground = bb;
            ip.setThreshold(n+1, 255, ImageProcessor.NO_LUT_UPDATE);
            Roi roi2 = (new ThresholdToSelection()).convert(ip);
            if (roi2==null)
                return roi;
            Rectangle bounds2 = roi2.getBounds();
            if (bounds2.Width<=0 && bounds2.Height<=0)
                return roi;
            roi2.copyAttributes(roi);
            roi2.setLocation(bounds.X+bounds2.X-1, bounds.Y+bounds2.Y-1);
            return roi2;
        }
    //
    }

}
