using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;

namespace ImageK.Plugin.Tool
{
    public class RoiRotationTool : PlugInTool
    {
        private Roi? origRoi;
        private double xcenter, ycenter;
        private double startAngle;

        public override string getToolName()
        {
            return "ROI Rotate Tool";
        }

        public override string getToolIcon()
        {
            return "C037B44A740460";
        }

        public void beginRotate(ImagePlus imp, double x, double y, bool rotateAroundImageCenter = false)
        {
            if (imp == null) return;
            Roi roi = imp.getRoi();
            if (roi == null) return;
            origRoi = (Roi)roi.clone();
            if (rotateAroundImageCenter)
            {
                xcenter = imp.getWidth() / 2.0;
                ycenter = imp.getHeight() / 2.0;
            }
            else
            {
                Rectangle bounds = roi.getBounds();
                xcenter = bounds.X + bounds.Width / 2.0;
                ycenter = bounds.Y + bounds.Height / 2.0;
            }
            startAngle = Math.Atan2(y - ycenter, x - xcenter);
        }

        public void dragRotate(ImagePlus imp, double x, double y)
        {
            if (imp == null || origRoi == null) return;
            double angle = Math.Atan2(y - ycenter, x - xcenter) - startAngle;
            double degrees = angle * 180.0 / Math.PI;
            rotateBy(imp, degrees);
        }

        public void rotateBy(ImagePlus imp, double angleDegrees)
        {
            if (imp == null) return;
            Roi source = origRoi ?? imp.getRoi();
            if (source == null) return;
            if (origRoi == null)
            {
                Rectangle bounds = source.getBounds();
                xcenter = bounds.X + bounds.Width / 2.0;
                ycenter = bounds.Y + bounds.Height / 2.0;
            }
            Roi rotated = RoiRotator.rotate(source, angleDegrees, xcenter, ycenter);
            if (rotated == null) return;
            if (source is PointRoi || source.getType() == Roi.RECTANGLE || source.getType() == Roi.OVAL)
                rotated.copyAttributes(source);
            imp.setRoi(rotated);
        }

        public override void mousePressed(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            bool shiftOrAlt = (Control.ModifierKeys & (Keys.Shift | Keys.Alt)) != 0;
            beginRotate(imp, ic.offScreenXD(e.X), ic.offScreenYD(e.Y), shiftOrAlt);
        }

        public override void mouseDragged(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null || origRoi == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            dragRotate(imp, ic.offScreenXD(e.X), ic.offScreenYD(e.Y));
        }

        public override void mouseReleased(ImagePlus imp, MouseEventArgs e)
        {
            origRoi = null;
        }
    }
}
