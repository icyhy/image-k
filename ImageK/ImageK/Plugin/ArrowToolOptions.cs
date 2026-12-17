using System;
using System.Drawing;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Arrow Tool command. */
    public class ArrowToolOptions : PlugIn, DialogListener
    {
        private string colorName;
        private static GenericDialog gd;
        private const string LOC_KEY = "arrows.loc";

        public void run(string arg)
        {
            if (gd != null && !gd.IsDisposed && gd.Visible && !IJ.isMacro())
                gd.BringToFront();
            else
                arrowToolOptions();
        }

        private void arrowToolOptions()
        {
            if (!"arrow".Equals(ToolBar.getToolName()))
                IJ.setTool("arrow");
            double width = Arrow.getDefaultWidth();
            double headSize = Arrow.getDefaultHeadSize();
            Color color = ToolBar.getForegroundColor();
            colorName = Colors.colorToString2(color);
            int style = Arrow.getDefaultStyle();
            gd = GUI.newNonBlockingDialog("Arrow Tool");
            gd.addSlider("Width:", 1, 50, (int)width);
            gd.addSlider("Size:", 0, 50, headSize);
            gd.addChoice("Color:", Colors.getColors(colorName), colorName);
            gd.addChoice("Style:", Arrow.styles, Arrow.styles[style]);
            gd.addCheckbox("Outline", Arrow.getDefaultOutline());
            gd.addCheckbox("Double head", Arrow.getDefaultDoubleHeaded());
            gd.addCheckbox("Keep after adding to overlay", Prefs.keepArrowSelections);
            gd.addDialogListener(this);
            Point? loc = Prefs.getLocation(LOC_KEY);
            if (loc.HasValue && IJ.GetInstance() != null)
            {
                gd.centerDialog(false);
                gd.Location = loc.Value;
            }
            gd.showDialog();
            if (!gd.IsDisposed && IJ.GetInstance() != null)
                Prefs.saveLocation(LOC_KEY, gd.Location);
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            double width2 = gd.getNextNumber();
            double headSize2 = gd.getNextNumber();
            string colorName2 = gd.getNextChoice();
            int style2 = gd.getNextChoiceIndex();
            bool outline2 = gd.getNextBoolean();
            bool doubleHeaded2 = gd.getNextBoolean();
            Prefs.keepArrowSelections = gd.getNextBoolean();
            if (colorName != null && !colorName2.Equals(colorName))
            {
                Color color = Colors.decode(colorName2, Color.Empty);
                if (!color.IsEmpty)
                    ToolBar.setForegroundColor(color);
            }
            colorName = colorName2;
            Arrow.setDefaultWidth(width2);
            Arrow.setDefaultHeadSize(headSize2);
            Arrow.setDefaultStyle(style2);
            Arrow.setDefaultOutline(outline2);
            Arrow.setDefaultDoubleHeaded(doubleHeaded2);
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
            {
                Roi roi = imp.getRoi();
                if (roi is Arrow arrow)
                {
                    roi.setStrokeWidth((float)width2);
                    arrow.setHeadSize(headSize2);
                    arrow.setStyle(style2);
                    arrow.setOutline(outline2);
                    arrow.setDoubleHeaded(doubleHeaded2);
                    imp.draw();
                }
            }
            Prefs.set(Arrow.STYLE_KEY, style2);
            Prefs.set(Arrow.WIDTH_KEY, width2);
            Prefs.set(Arrow.SIZE_KEY, headSize2);
            Prefs.set(Arrow.OUTLINE_KEY, outline2);
            Prefs.set(Arrow.DOUBLE_HEADED_KEY, doubleHeaded2);
            return true;
        }
    }
}
