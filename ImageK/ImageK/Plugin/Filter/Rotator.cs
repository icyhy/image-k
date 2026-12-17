using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** This plugin implements the Image/Rotate/Arbitrarily command. */
    public class Rotator : BasePlugInFilter, ExtendedPlugInFilter, DialogListener
    {
        public const string GRID = "|GRID|";
        private int flags = DOES_ALL | SUPPORTS_MASKING;
        private static double angle = 15.0;
        private static bool fillWithBackground;
        private static bool enlarge;
        private static int gridLines = 1;
        private ImagePlus imp;
        private int bitDepth;
        private bool canEnlarge;
        private bool isEnlarged;
        private GenericDialog gd;
        private PlugInFilterRunner pfr;
        private readonly string[] methods = ImageProcessor.getInterpolationMethods();
        private static int interpolationMethod = ImageProcessor.BILINEAR;
        private Overlay overlay;
        private bool done;
        private readonly object enlargeLock = new object();

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            if (imp != null)
            {
                bitDepth = imp.getBitDepth();
                Roi roi = imp.getRoi();
                if (roi != null && roi.isLine())
                    roi = null;
                overlay = imp.getOverlay();
                if (roi != null && overlay != null && Macro.GetOptions() == null)
                {
                    string msg = "This image has an overlay so the\nselection will be removed.";
                    if (!IJ.showMessageWithCancel("Rotator", msg))
                        return DONE;
                    imp.deleteRoi();
                }
                canEnlarge = roi == null ||
                    (roi.getBounds().X == 0 && roi.getBounds().Y == 0 &&
                     roi.getBounds().Width == imp.getWidth() && roi.getBounds().Height == imp.getHeight());
                if (imp.getDisplayMode() == IJ.COMPOSITE)
                {
                    Undo.setup(Undo.TRANSFORM, imp);
                    flags |= NO_UNDO_RESET;
                }
                if (overlay == null)
                    overlay = new Overlay();
            }
            return flags;
        }

        public override void run(ImageProcessor ip)
        {
            if (enlarge && gd != null && gd.wasOKed())
            {
                lock (enlargeLock)
                {
                    if (!isEnlarged)
                    {
                        enlargeCanvas();
                        isEnlarged = true;
                    }
                }
            }
            if (isEnlarged)
            {
                int slice = pfr != null ? pfr.getSliceNumber() : 1;
                if (imp.getStackSize() == 1)
                    ip = imp.getProcessor();
                else
                    ip = imp.getStack().getProcessor(slice);
            }
            ip.setInterpolationMethod(interpolationMethod);
            if (fillWithBackground)
                ip.setBackgroundColor(ToolBar.getBackgroundColor());
            else
                ip.setBackgroundValue(0);
            ip.rotate(angle);
            if (overlay != null && !imp.getHideOverlay())
            {
                Overlay overlay2 = overlay.rotate(angle, ip.getWidth() / 2, ip.getHeight() / 2);
                if (overlay2 != null && overlay2.size() > 0)
                    imp.setOverlay(overlay2);
            }
            if (isEnlarged && imp.getStackSize() == 1)
            {
                imp.changes = true;
                imp.updateAndDraw();
                Undo.setup(Undo.COMPOUND_FILTER_DONE, imp);
            }
            if (done)
            {
                Overlay ovly = imp.getOverlay();
                if (ovly != null)
                {
                    ovly.remove(GRID);
                    if (ovly.size() == 0) imp.setOverlay(null);
                }
            }
        }

        void enlargeCanvas()
        {
            imp.Unlock();
            imp.deleteRoi();
            double rad = angle * Math.PI / 180.0;
            double cos = Math.Abs(Math.Cos(rad));
            double sin = Math.Abs(Math.Sin(rad));
            int wOld = imp.getWidth();
            int hOld = imp.getHeight();
            int wNew = (int)Math.Round(wOld * cos + hOld * sin, MidpointRounding.AwayFromZero);
            int hNew = (int)Math.Round(wOld * sin + hOld * cos, MidpointRounding.AwayFromZero);
            if (wNew < wOld) wNew = wOld;
            if (hNew < hOld) hNew = hOld;
            IJ.ShowStatus("Rotate: Enlarging...");
            if (imp.getStackSize() == 1)
                Undo.setup(Undo.COMPOUND_FILTER, imp);
            CanvasResizer resizer = new CanvasResizer();
            resizer.resizeCanvas(imp, wNew, hNew, (wNew - wOld) / 2, (hNew - hOld) / 2, !fillWithBackground);
            IJ.ShowStatus("Rotating...");
        }

        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr)
        {
            this.pfr = pfr;
            string macroOptions = Macro.GetOptions();
            if (macroOptions != null)
            {
                if (macroOptions.IndexOf(" interpolate", StringComparison.Ordinal) != -1)
                    macroOptions = macroOptions.Replace(" interpolate", " interpolation=Bilinear");
                else if (macroOptions.IndexOf(" interpolation=", StringComparison.Ordinal) == -1 &&
                         macroOptions.IndexOf("interpolation=", StringComparison.Ordinal) != 0)
                    macroOptions = macroOptions + " interpolation=None";
                Macro.setOptions(macroOptions);
            }
            gd = new GenericDialog("Rotate");
            gd.addSlider("Angle:", -90, 90, angle, 0.1);
            gd.addNumericField("Grid lines:", gridLines, 0);
            gd.addChoice("Interpolation:", methods, methods[interpolationMethod]);
            gd.addCheckbox("Fill with background color", fillWithBackground);
            if (canEnlarge)
                gd.addCheckbox("Enlarge image", enlarge);
            else
                enlarge = false;
            gd.addPreviewCheckbox(pfr);
            gd.addDialogListener(this);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                if (overlay != null && overlay.size() > 0)
                {
                    overlay.remove(GRID);
                    imp.setOverlay(overlay);
                }
                return DONE;
            }
            Overlay ovly = imp.getOverlay();
            if (ovly != null)
            {
                ovly.remove(GRID);
                if (ovly.size() == 0) imp.setOverlay(null);
            }
            if (enlarge)
                flags |= NO_CHANGES;
            else if (imp.getStackSize() == 1)
                flags |= ExtendedPlugInFilter.Constants.KEEP_PREVIEW;
            done = true;
            return IJ.setupDialog(imp, flags);
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            angle = gd.getNextNumber();
            if (gd.invalidNumber())
            {
                if (gd.wasOKed()) IJ.error("Angle is invalid.");
                return false;
            }
            gridLines = (int)gd.getNextNumber();
            interpolationMethod = gd.getNextChoiceIndex();
            if (interpolationMethod < 0) interpolationMethod = ImageProcessor.NONE;
            fillWithBackground = gd.getNextBoolean();
            if (canEnlarge)
                enlarge = gd.getNextBoolean();
            return true;
        }

        /** Returns the current angle. */
        public static double getAngle()
        {
            return angle;
        }

        public void setNPasses(int nPasses)
        {
        }
    }
}
