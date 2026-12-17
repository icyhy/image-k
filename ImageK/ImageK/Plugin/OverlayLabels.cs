using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Plugin.Filter;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Overlay/Labels command. */
    public class OverlayLabels : PlugIn, DialogListener
    {
        private static readonly string[] fontSizes = { "7", "8", "9", "10", "12", "14", "18", "24", "28", "36", "48", "72" };
        private static readonly Overlay defaultOverlay = new Overlay();
        private ImagePlus imp;
        private Overlay overlay;
        private GenericDialog gd;
        private bool showLabels;
        private bool showNames;
        private bool drawBackgrounds;
        private string colorName;
        private int fontSize;
        private bool bold;
        private bool listenerCalled;

        public void run(string arg)
        {
            imp = WindowManager.getCurrentImage();
            overlay = null;
            if (imp != null)
            {
                ImageCanvas ic = imp.getCanvas();
                if (ic != null)
                    overlay = ic.getShowAllList();
                if (overlay == null)
                    overlay = imp.getOverlay();
            }
            if (overlay == null)
                overlay = defaultOverlay;
            showDialog();
            if (!gd.wasCanceled())
            {
                if (!listenerCalled)
                    dialogItemChanged(gd, null);
                defaultOverlay.drawLabels(overlay.getDrawLabels());
                defaultOverlay.drawNames(overlay.getDrawNames());
                defaultOverlay.drawBackgrounds(overlay.getDrawBackgrounds());
                defaultOverlay.setLabelColor(overlay.getLabelColor());
                defaultOverlay.setLabelFont(overlay.getLabelFont());
            }
        }

        public void showDialog()
        {
            listenerCalled = false;
            showLabels = overlay.getDrawLabels();
            showNames = overlay.getDrawNames();
            drawBackgrounds = overlay.getDrawBackgrounds();
            colorName = Colors.getColorName(overlay.getLabelColor(), "white");
            fontSize = 12;
            Font font = overlay.getLabelFont();
            if (font != null)
            {
                fontSize = (int)Math.Round(font.Size);
                bold = (font.Style & FontStyle.Bold) != 0;
            }
            gd = new GenericDialog("Labels");
            gd.addChoice("Color:", Colors.colors, colorName);
            gd.addChoice("Font size:", fontSizes, "" + fontSize);
            gd.addCheckbox("Show labels", showLabels);
            gd.addCheckbox("Use names as labels", showNames);
            gd.addCheckbox("Draw backgrounds", drawBackgrounds);
            gd.addCheckbox("Bold", bold);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            listenerCalled = true;
            if (gd.wasCanceled())
                return false;
            string colorName2 = colorName;
            bool showLabels2 = showLabels;
            bool showNames2 = showNames;
            bool drawBackgrounds2 = drawBackgrounds;
            bool bold2 = bold;
            int fontSize2 = fontSize;
            colorName = gd.getNextChoice();
            fontSize = (int)Tools.parseDouble(gd.getNextChoice(), 12);
            showLabels = gd.getNextBoolean();
            showNames = gd.getNextBoolean();
            drawBackgrounds = gd.getNextBoolean();
            bold = gd.getNextBoolean();
            bool colorChanged = !string.Equals(colorName, colorName2, StringComparison.Ordinal);
            bool sizeChanged = fontSize != fontSize2;
            bool changes = showLabels != showLabels2 || showNames != showNames2
                || drawBackgrounds != drawBackgrounds2 || colorChanged || sizeChanged
                || bold != bold2 || IJ.isMacro();
            if (changes)
            {
                if (!IJ.isMacro() && ((showNames && !showNames2) || colorChanged || sizeChanged))
                {
                    showLabels = true;
                    ArrayList checkboxes = gd.getCheckboxes();
                    if (checkboxes != null && checkboxes.Count > 0 && checkboxes[0] is CheckBox cb)
                        cb.Checked = true;
                }
                overlay.drawLabels(showLabels);
                Analyzer.drawLabels(showLabels);
                overlay.drawNames(showNames);
                overlay.drawBackgrounds(drawBackgrounds);
                Color color = Colors.getColor(colorName, Color.White);
                overlay.setLabelColor(color);
                if (sizeChanged || bold || bold != bold2 || overlay.getLabelFont() == null)
                    overlay.setLabelFont(new Font("SansSerif", fontSize, bold ? FontStyle.Bold : FontStyle.Regular));
                if (imp != null)
                {
                    Overlay o = imp.getOverlay();
                    if (o == null)
                    {
                        ImageCanvas ic = imp.getCanvas();
                        if (ic != null)
                            o = ic.getShowAllList();
                    }
                    if (o != null)
                        imp.draw();
                }
            }
            return true;
        }

        /** Creates an empty Overlay that has the current label settings. */
        public static Overlay createOverlay()
        {
            return defaultOverlay.duplicate();
        }
    }
}
