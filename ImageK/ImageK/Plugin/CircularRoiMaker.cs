using System;
using ImageK.Gui;
using ImageK.Measure;

namespace ImageK.Plugin
{
    /** This class implements the Process/FFT/Make Circular Selection command. */
    public class CircularRoiMaker : PlugIn, DialogListener
    {
        private static double saveRadius;
        private double xcenter, ycenter, radius;
        private ImagePlus imp;
        private Calibration cal;

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null)
                return;
            cal = imp.getCalibration();
            int width = imp.getWidth();
            int height = imp.getHeight();
            xcenter = width / 2.0;
            ycenter = height / 2.0;
            bool isMacro = Macro.GetOptions() != null;
            radius = !isMacro && saveRadius != 0.0 ? saveRadius : width / 4.0;
            if (radius > width / 2.0)
                radius = width / 2.0;
            if (radius > height / 2.0)
                radius = height / 2.0;
            showDialog();
            if (!isMacro)
                saveRadius = radius;
        }

        private void showDialog()
        {
            Roi roi = imp.getRoi();
            drawRoi();
            GenericDialog gd = new GenericDialog("Circular ROI");
            gd.addSlider("Radius:", 0, imp.getWidth() / 2.0, radius);
            gd.addDialogListener(this);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                if (roi == null)
                    imp.deleteRoi();
                else
                    imp.setRoi(roi);
            }
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            radius = gd.getNextNumber();
            if (gd.invalidNumber())
                return false;
            drawRoi();
            return true;
        }

        private void drawRoi()
        {
            double x = xcenter - radius;
            double y = ycenter - radius;
            Roi roi = new OvalRoi(x, y, radius * 2.0, radius * 2.0);
            imp.setRoi(roi);
            showRadius();
        }

        private void showRadius()
        {
            string units = cal.getUnits();
            string s = " radius = ";
            if (imp.getProperty("FHT") != null)
            {
                int width = imp.getWidth();
                if (radius < 1.0)
                    s += "Infinity/c";
                else if (cal.scaled())
                    s += IJ.d2s((width / radius) * cal.pixelWidth, 2) + " " + units + "/c";
                else
                    s += IJ.d2s(width / radius, 2) + " p/c";
            }
            else
            {
                int digits = cal.pixelWidth == 1.0 ? 0 : 2;
                s += IJ.d2s(radius * cal.pixelWidth, digits) + " " + units;
            }
            IJ.ShowStatus(s);
        }
    }
}
