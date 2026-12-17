using System;
using System.Collections.Generic;
using System.Drawing;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Fonts command and
        the dialog displayed when you double click on the text tool. */
    public class Text : PlugIn, DialogListener
    {
        private const string LOC_KEY = "fonts.loc";
        private static readonly string[] styles = { "Plain", "Bold", "Italic", "Bold+Italic" };
        private static readonly string[] justifications = { "Left", "Center", "Right" };
        private static GenericDialog gd;
        private string font = TextRoi.getDefaultFontName();
        private int fontSize = TextRoi.getDefaultFontSize();
        private int style = (int)TextRoi.getDefaultFontStyle();
        private int justification = TextRoi.getGlobalJustification();
        private int angle;
        private bool antialiased = TextRoi.isAntialiased();
        private Color color = ToolBar.getForegroundColor();
        private string colorName;

        public void run(string arg)
        {
            lock (typeof(Text))
            {
                if (gd != null && !gd.IsDisposed && gd.Visible && !IJ.isMacro())
                    gd.BringToFront();
                else
                    showDialog();
            }
        }

        private void showDialog()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            Roi roi = imp != null ? imp.getRoi() : null;
            TextRoi textRoi = roi as TextRoi;
            string fillc = "None";
            TextRoi.setDefaultFillColor(Color.Empty);
            TextRoi.setDefaultAngle(0.0);
            if (textRoi != null)
            {
                Font f = textRoi.getCurrentFont();
                fontSize = (int)f.Size;
                angle = (int)textRoi.getAngle();
                style = (int)f.Style;
                justification = textRoi.getJustification();
                Color c = textRoi.getStrokeColor();
                if (!c.IsEmpty) color = c;
                fillc = Colors.colorToString2(textRoi.getFillColor());
                antialiased = textRoi.getAntiAlias();
            }
            colorName = Colors.colorToString2(color);
            gd = GUI.newNonBlockingDialog("Fonts");
            gd.addChoice("Font:", getFonts(), font);
            gd.addChoice("Style:", styles, styles[style >= 0 && style < styles.Length ? style : 0]);
            gd.addChoice("Just:", justifications, justifications[justification >= 0 && justification < justifications.Length ? justification : 0]);
            gd.addChoice("Color:", Colors.getColors(colorName), colorName);
            gd.addChoice("Bkgd:", Colors.getColors("None", !"None".Equals(fillc) ? fillc : null), fillc);
            gd.addSlider("Size:", 9, 200, fontSize);
            gd.addSlider("Angle:", -90, 90, angle);
            gd.addCheckbox("Antialiased text", antialiased);
            Point? loc = Prefs.getLocation(LOC_KEY);
            if (loc.HasValue && IJ.GetInstance() != null)
            {
                gd.centerDialog(false);
                gd.Location = loc.Value;
            }
            gd.addDialogListener(this);
            gd.setOKLabel("Close");
            gd.hideCancelButton();
            gd.showDialog();
            if (!gd.IsDisposed && IJ.GetInstance() != null)
                Prefs.saveLocation(LOC_KEY, gd.Location);
        }

        internal string[] getFonts()
        {
            var names = new List<string> { "SansSerif", "Serif", "Monospaced" };
            foreach (FontFamily ff in FontFamily.Families)
            {
                string f = ff.Name;
                if (f.Length <= 20 && f != "SansSerif" && f != "Serif" && f != "Monospaced")
                    names.Add(f);
            }
            return names.ToArray();
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            Roi roi = imp != null ? imp.getRoi() : null;
            TextRoi textRoi = roi as TextRoi;
            font = gd.getNextChoice();
            style = gd.getNextChoiceIndex();
            justification = gd.getNextChoiceIndex();
            string colorName2 = gd.getNextChoice();
            string fillc = gd.getNextChoice();
            fontSize = (int)gd.getNextNumber();
            angle = (int)gd.getNextNumber();
            antialiased = gd.getNextBoolean();
            if (colorName != null && !colorName2.Equals(colorName))
            {
                Color c = Colors.decode(colorName2, Color.Empty);
                if (!c.IsEmpty)
                    ToolBar.setForegroundColor(c);
                colorName = colorName2;
            }
            TextRoi.setFont(font, fontSize, (FontStyle)style, antialiased);
            TextRoi.setGlobalJustification(justification);
            Color fillColor = Colors.decode(fillc, Color.Empty);
            TextRoi.setDefaultFillColor(fillColor);
            TextRoi.setDefaultAngle(angle);
            if (textRoi != null)
            {
                textRoi.setAngle(angle);
                textRoi.setJustification(justification);
                textRoi.setFillColor(fillColor);
                textRoi.setAntiAlias(antialiased);
            }
            return true;
        }
    }
}
