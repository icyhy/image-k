using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Appearance command. */
    public class AppearanceOptions : PlugIn, DialogListener
    {
        private bool interpolate = Prefs.interpolateScaledImages;
        private bool open100 = Prefs.open100Percent;
        private bool black = Prefs.blackCanvas;
        private bool noBorder = Prefs.noBorder;
        private bool inverting = Prefs.useInvertingLut;
        private int rangeIndex = ContrastAdjuster.get16bitRangeIndex();
        private LUT[] luts;
        private int menuFontSize = Menus.getFontSize();
        private double saveScale = Prefs.getGuiScale();
        private bool redrawn, repainted;

        public void run(string arg)
        {
            luts = getLuts();
            showDialog();
        }

        private void showDialog()
        {
            string[] ranges = ContrastAdjuster.getSixteenBitRanges();
            GenericDialog gd = new GenericDialog("Appearance");
            gd.addCheckbox("Interpolate zoomed images", Prefs.interpolateScaledImages);
            gd.addCheckbox("Open images at 100%", Prefs.open100Percent);
            gd.addCheckbox("Black canvas", Prefs.blackCanvas);
            gd.addCheckbox("No image border", Prefs.noBorder);
            gd.addCheckbox("Use inverting lookup table", Prefs.useInvertingLut);
            gd.addCheckbox("Auto contrast stacks", Prefs.autoContrast);
            gd.addCheckbox("IJ window always on top", Prefs.alwaysOnTop);
            if (IJ.isLinux())
                gd.addCheckbox("Cancel button on right", Prefs.dialogCancelButtonOnRight);
            gd.addChoice("16-bit range:", ranges, ranges[rangeIndex]);
            Font font = new Font("SansSerif", 9f, FontStyle.Regular);
            if (!IJ.isMacintosh())
            {
                gd.setInsets(0, 0, 0);
                gd.addNumericField("Menu font size:", Menus.getFontSize(), 0, 4, "points");
                if (IJ.IsWindows())
                {
                    gd.setInsets(2, 30, 5);
                    gd.addMessage("Setting size>17 may not work on Windows", font);
                }
            }
            gd.setInsets(0, 0, 0);
            gd.addNumericField("GUI scale (0.5-3.0):", Prefs.getGuiScale(), 2, 5, "");
            gd.setInsets(2, 20, 0);
            gd.addMessage("Set to 1.5 to double size of tool icons, or 2.5 to triple", font);
            gd.addHelp(IJ.URL + "/docs/menus/edit.html#appearance");
            gd.addDialogListener(this);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                Prefs.interpolateScaledImages = interpolate;
                Prefs.open100Percent = open100;
                Prefs.blackCanvas = black;
                Prefs.noBorder = noBorder;
                Prefs.useInvertingLut = inverting;
                Prefs.setGuiScale(saveScale);
                if (redrawn) draw();
                if (repainted) repaintWindow();
                if (rangeIndex != ContrastAdjuster.get16bitRangeIndex())
                {
                    ContrastAdjuster.set16bitRange(rangeIndex);
                    ImagePlus imp = WindowManager.getCurrentImage();
                    Calibration cal = imp != null ? imp.getCalibration() : null;
                    if (imp != null && imp.getType() == ImagePlus.GRAY16 && cal != null && !cal.isSigned16Bit())
                    {
                        imp.resetDisplayRange();
                        if (rangeIndex == 0 && imp.isComposite() && luts != null)
                            ((CompositeImage)imp).setLuts(luts);
                        imp.updateAndDraw();
                    }
                }
                return;
            }

            bool messageShown = false;
            double scale = Prefs.getGuiScale();
            if (scale != saveScale && !IJ.isMacro() && IJ.GetInstance() != null)
            {
                IJ.showMessage("Appearance", "Restart ImageJ to resize \"ImageJ\" window");
                messageShown = true;
            }
            bool fontSizeChanged = menuFontSize != Menus.getFontSize();
            if (fontSizeChanged)
                Menus.setFontSize(menuFontSize);
            if (!messageShown && fontSizeChanged && !IJ.isMacintosh() && !IJ.isMacro() && IJ.GetInstance() != null)
                IJ.showMessage("Appearance", "Restart ImageJ to use the new font size");
            if (Prefs.useInvertingLut && !IJ.isMacro() && IJ.GetInstance() != null)
            {
                IJ.showMessage("Appearance",
                    "The \"Use inverting lookup table\" option is set. Newly opened\n" +
                    "8-bit images will use an inverting LUT (white=0, black=255).");
            }
            int range = ImagePlus.getDefault16bitRange();
            if (range > 0 && Recorder.OnRecord)
            {
                if (Recorder.scriptMode())
                    Recorder.recordCall("ImagePlus.setDefault16bitRange(" + range + ");");
                else
                    Recorder.recordString("call(\"ij.ImagePlus.setDefault16bitRange\", " + range + ");\n");
            }
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (IJ.isMacintosh() && e != null) IJ.wait(100);
            bool interp = gd.getNextBoolean();
            Prefs.open100Percent = gd.getNextBoolean();
            bool blackCanvas = gd.getNextBoolean();
            bool noBorderVal = gd.getNextBoolean();
            Prefs.useInvertingLut = gd.getNextBoolean();
            bool alwaysOnTop = Prefs.alwaysOnTop;
            Prefs.autoContrast = gd.getNextBoolean();
            Prefs.alwaysOnTop = gd.getNextBoolean();
            if (IJ.isLinux())
                Prefs.dialogCancelButtonOnRight = gd.getNextBoolean();
            if (!IJ.isMacintosh())
                menuFontSize = (int)gd.getNextNumber();
            Prefs.setGuiScale(gd.getNextNumber());
            if (interp != Prefs.interpolateScaledImages)
            {
                Prefs.interpolateScaledImages = interp;
                draw();
            }
            if (blackCanvas != Prefs.blackCanvas)
            {
                Prefs.blackCanvas = blackCanvas;
                repaintWindow();
            }
            if (noBorderVal != Prefs.noBorder)
            {
                Prefs.noBorder = noBorderVal;
                repaintWindow();
            }
            if (alwaysOnTop != Prefs.alwaysOnTop)
            {
                var ij = IJ.GetInstance();
                if (ij != null) ij.TopMost = Prefs.alwaysOnTop;
            }
            int rangeIndex2 = gd.getNextChoiceIndex();
            int range1 = ImagePlus.getDefault16bitRange();
            int range2 = ContrastAdjuster.set16bitRange(rangeIndex2);
            ImagePlus imp = WindowManager.getCurrentImage();
            Calibration cal = imp != null ? imp.getCalibration() : null;
            if (range1 != range2 && imp != null && imp.getType() == ImagePlus.GRAY16 && cal != null && !cal.isSigned16Bit())
            {
                imp.resetDisplayRange();
                if (rangeIndex2 == 0 && imp.isComposite() && luts != null)
                    ((CompositeImage)imp).setLuts(luts);
                imp.updateAndDraw();
            }
            return true;
        }

        private LUT[] getLuts()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null || imp.getBitDepth() != 16 || !imp.isComposite())
                return null;
            return ((CompositeImage)imp).getLuts();
        }

        private void draw()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
                imp.draw();
            redrawn = true;
        }

        private void repaintWindow()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
            {
                ImageWindow win = imp.getWindow();
                if (win != null)
                {
                    if (Prefs.blackCanvas)
                    {
                        win.ForeColor = Color.White;
                        win.BackColor = Color.Black;
                    }
                    else
                    {
                        win.ForeColor = Color.Black;
                        win.BackColor = Color.White;
                    }
                    imp.repaintWindow();
                }
            }
            repainted = true;
        }
    }
}
