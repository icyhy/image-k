using System;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Wand Tool command. */
    public class WandToolOptions : PlugIn, DialogListener
    {
        private static readonly string[] modes = { "Legacy", "4-connected", "8-connected" };
        private static string mode = modes[0];
        private static double tolerance;
        private ImagePlus imp;
        private bool showCheckbox;
        private static int startx, starty;
        private static int ID;

        public void run(string arg)
        {
            imp = WindowManager.getCurrentImage();
            Roi roi = imp != null ? imp.getRoi() : null;
            bool selection = roi != null && (roi.getType() == Roi.TRACED_ROI || roi.getType() == Roi.POLYGON);
            if (imp == null || (ID != 0 && imp.getID() != ID) || !selection)
                startx = starty = 0;
            ID = imp != null ? imp.getID() : 0;
            double sliderMax = 255;
            int depth = imp != null ? imp.getBitDepth() : 0;
            if (depth == 16 || depth == 32)
            {
                sliderMax = imp.getProcessor().getMax();
                if (depth == 32) sliderMax += 0.0000000001;
            }
            showCheckbox = imp != null && depth != 24 && WindowManager.getFrame("Threshold") == null && !imp.isThreshold();
            GenericDialog gd = new GenericDialog("Wand Tool");
            gd.addSlider("Tolerance: ", 0, sliderMax, tolerance);
            gd.addChoice("Mode:", modes, mode);
            if (showCheckbox)
                gd.addCheckbox("Enable Thresholding", false);
            gd.addCheckbox("Smooth if thresholded", Prefs.smoothWand);
            if (showCheckbox)
            {
                gd.setInsets(2, 0, 0);
                gd.addMessage("Thresholded objects are traced and \"Tolerance\"\nis ignored when thresholding is enabled.");
            }
            gd.addDialogListener(this);
            gd.showDialog();
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (gd.wasCanceled())
                return false;
            tolerance = gd.getNextNumber();
            mode = gd.getNextChoice();
            if (showCheckbox)
            {
                if (gd.getNextBoolean() && imp != null)
                {
                    imp.deleteRoi();
                    IJ.run("Threshold...");
                }
            }
            Prefs.smoothWand = gd.getNextBoolean();
            if (startx > 0 || starty > 0)
                IJ.doWand(startx, starty, tolerance, mode + (Prefs.smoothWand ? " smooth" : ""));
            return true;
        }

        public static string getMode()
        {
            return mode;
        }

        public static double getTolerance()
        {
            return tolerance;
        }

        public static void setStart(int x, int y)
        {
            startx = x;
            starty = y;
        }
    }
}
