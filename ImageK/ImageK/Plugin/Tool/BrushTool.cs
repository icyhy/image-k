using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Tool
{
    public class BrushTool : PlugInTool
    {
        private const string WIDTH_KEY = "brush.width";
        private static int width = Math.Max(1, Prefs.getInt(WIDTH_KEY, 10));
        private int xStart, yStart;
        private Color drawColor = Color.Black;
        private bool painting;

        public override string getToolName()
        {
            return "Paintbrush Tool";
        }

        public override string getToolIcon()
        {
            return "C037D0cD0dD1bD1cD2aD2bD39D3aD48D49D57D58D66D67D75D76D84D85D93D94Da2Da3Db1Db2Dc0Dc1";
        }

        public static void setWidth(int newWidth)
        {
            width = Math.Clamp(newWidth, 1, 500);
            Prefs.set(WIDTH_KEY, width);
        }

        public static int getWidth()
        {
            return width;
        }

        public void paintStroke(ImagePlus imp, int x1, int y1, int x2, int y2, Color color)
        {
            if (imp == null) return;
            ImageProcessor ip = imp.getProcessor();
            if (ip == null) return;
            ip.setColor(color);
            ip.setLineWidth(width);
            ip.drawLine(x1, y1, x2, y2);
            imp.updateAndDraw();
        }

        public override void mousePressed(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            ImageProcessor ip = imp.getProcessor();
            if (ic == null || ip == null) return;
            Undo.setup(Undo.COMPOUND_FILTER, imp);
            ip.snapshot();
            xStart = ic.offScreenX(e.X);
            yStart = ic.offScreenY(e.Y);
            bool alt = (Control.ModifierKeys & Keys.Alt) != 0;
            drawColor = alt ? ToolBar.getBackgroundColor() : ToolBar.getForegroundColor();
            painting = true;
            paintStroke(imp, xStart, yStart, xStart, yStart, drawColor);
        }

        public override void mouseDragged(ImagePlus imp, MouseEventArgs e)
        {
            if (!painting || imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            int x = ic.offScreenX(e.X);
            int y = ic.offScreenY(e.Y);
            paintStroke(imp, xStart, yStart, x, y, drawColor);
            xStart = x;
            yStart = y;
        }

        public override void mouseReleased(ImagePlus imp, MouseEventArgs e)
        {
            if (!painting) return;
            painting = false;
            if (imp != null)
                Undo.setup(Undo.COMPOUND_FILTER_DONE, imp);
        }

        public override void showOptionsDialog()
        {
            GenericDialog gd = new GenericDialog("Paintbrush Options");
            gd.addNumericField("Brush width (pixels):", width, 0);
            gd.showDialog();
            if (!gd.wasCanceled())
                setWidth((int)gd.getNextNumber());
        }
    }
}
