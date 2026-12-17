using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Tool
{
    public class OverlayBrushTool : PlugInTool
    {
        private const string WIDTH_KEY = "obrush.width";
        private const string TRANSPARENCY_KEY = "obrush.transparency";

        private static float width = (float)Math.Max(1.0, Prefs.get(WIDTH_KEY, 10.0));
        private static int transparency = (int)Math.Clamp(Prefs.get(TRANSPARENCY_KEY, 0.0), 0.0, 99.0);

        private readonly List<float> xs = new();
        private readonly List<float> ys = new();
        private PolygonRoi? activeRoi;
        private Color activeColor = Color.Red;

        public override string getToolName()
        {
            return "Overlay Brush Tool";
        }

        public override string getToolIcon()
        {
            return "C037L1d3bL3b68L6895L95c2";
        }

        public static void setWidth(float newWidth)
        {
            width = Math.Clamp(newWidth, 1f, 500f);
            Prefs.set(WIDTH_KEY, width);
        }

        public static float getWidth() => width;

        public static void setTransparency(int percent)
        {
            transparency = Math.Clamp(percent, 0, 99);
            Prefs.set(TRANSPARENCY_KEY, transparency);
        }

        public static int getTransparency() => transparency;

        public void beginStroke(ImagePlus imp, float x, float y, Color color)
        {
            if (imp == null) return;
            xs.Clear();
            ys.Clear();
            xs.Add(x);
            ys.Add(y);
            activeColor = Color.FromArgb((int)Math.Round(255.0 * (100 - transparency) / 100.0), color);
            Overlay overlay = imp.getOverlay() ?? new Overlay();
            activeRoi = new PolygonRoi(new FloatPolygon(xs.ToArray(), ys.ToArray()), Roi.FREELINE);
            activeRoi.setStrokeWidth(width);
            activeRoi.setStrokeColor(activeColor);
            overlay.add(activeRoi);
            imp.setOverlay(overlay);
            imp.draw();
        }

        public void continueStroke(ImagePlus imp, float x, float y)
        {
            if (imp == null || activeRoi == null) return;
            xs.Add(x);
            ys.Add(y);
            Overlay overlay = imp.getOverlay() ?? new Overlay();
            overlay.remove(activeRoi);
            activeRoi = new PolygonRoi(new FloatPolygon(xs.ToArray(), ys.ToArray()), Roi.FREELINE);
            activeRoi.setStrokeWidth(width);
            activeRoi.setStrokeColor(activeColor);
            overlay.add(activeRoi);
            imp.setOverlay(overlay);
            imp.draw();
        }

        public void endStroke()
        {
            activeRoi = null;
            xs.Clear();
            ys.Clear();
        }

        public override void mousePressed(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            beginStroke(imp, (float)ic.offScreenXD(e.X), (float)ic.offScreenYD(e.Y), ToolBar.getForegroundColor());
        }

        public override void mouseDragged(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null || activeRoi == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            continueStroke(imp, (float)ic.offScreenXD(e.X), (float)ic.offScreenYD(e.Y));
        }

        public override void mouseReleased(ImagePlus imp, MouseEventArgs e)
        {
            endStroke();
        }

        public override void showOptionsDialog()
        {
            GenericDialog gd = new GenericDialog("Overlay Brush Options");
            gd.addNumericField("Width:", width, 1);
            gd.addNumericField("Transparency (%):", transparency, 0);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            setWidth((float)gd.getNextNumber());
            setTransparency((int)gd.getNextNumber());
        }
    }
}
