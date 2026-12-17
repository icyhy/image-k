using System;
using System.Drawing;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This plugin implements the rounded rectangle tool dialog box. */
    public class RectToolOptions : PlugIn, DialogListener
    {
        private static GenericDialog gd;
        private static double defaultStrokeWidth = 0.0;
        private static Color defaultStrokeColor = Color.Empty;

        public void run(string arg)
        {
            if (gd != null && !gd.IsDisposed && gd.Visible && !IJ.isMacro())
                gd.BringToFront();
            else
                rectToolOptions();
        }

        private void rectToolOptions()
        {
            if (defaultStrokeColor.IsEmpty)
                defaultStrokeColor = Roi.getColor();
            Color strokeColor = defaultStrokeColor;
            Color fillColor = Color.Empty;
            if (defaultStrokeWidth == 0.0)
                defaultStrokeWidth = 1.0;
            double strokeWidth = defaultStrokeWidth;
            int cornerDiameter = (int)Prefs.get(ToolBar.CORNER_DIAMETER, 20);
            ImagePlus imp = WindowManager.getCurrentImage();
            Roi roi = imp != null ? imp.getRoi() : null;
            if (roi != null && roi.getType() == Roi.RECTANGLE)
            {
                strokeColor = roi.getStrokeColor();
                if (strokeColor.IsEmpty)
                    strokeColor = Roi.getColor();
                fillColor = roi.getFillColor();
                strokeWidth = roi.getStrokeWidth();
                cornerDiameter = roi.getCornerDiameter();
            }
            string strokec = Colors.colorToString(strokeColor);
            string fillc = Colors.colorToString(fillColor);

            gd = GUI.newNonBlockingDialog("Rounded Rectangle Tool");
            gd.addSlider("Stroke width:", 1, 25, (int)strokeWidth);
            gd.addSlider("Corner diameter:", 0, 200, cornerDiameter);
            gd.addStringField("Color: ", strokec);
            gd.addStringField("Fill color: ", fillc);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            double strokeWidth2 = gd.getNextNumber();
            int cornerDiameter2 = (int)gd.getNextNumber();
            string strokec2 = gd.getNextString();
            string fillc2 = gd.getNextString();
            ImagePlus imp = WindowManager.getCurrentImage();
            Roi roi = imp != null ? imp.getRoi() : null;
            Color strokeColor2 = Colors.decode(strokec2, defaultStrokeColor);
            if (roi != null && roi.getType() == Roi.RECTANGLE)
            {
                roi.setStrokeWidth((float)strokeWidth2);
                roi.setCornerDiameter(cornerDiameter2);
                Color existingStroke = roi.getStrokeColor();
                strokeColor2 = Colors.decode(strokec2, existingStroke.IsEmpty ? defaultStrokeColor : existingStroke);
                Color fillColor = Colors.decode(fillc2, Color.Empty);
                roi.setStrokeColor(strokeColor2);
                roi.setFillColor(fillColor);
                imp.draw();
            }
            defaultStrokeWidth = strokeWidth2;
            defaultStrokeColor = strokeColor2;
            ToolBar.setRoundRectArcSize(cornerDiameter2);
            if (cornerDiameter2 > 0)
            {
                if (!"roundrect".Equals(ToolBar.getToolName()))
                    IJ.setTool("roundrect");
            }
            return true;
        }

        public static Color getDefaultStrokeColor()
        {
            return defaultStrokeColor;
        }

        public static float getDefaultStrokeWidth()
        {
            return (float)defaultStrokeWidth;
        }
    }
}
