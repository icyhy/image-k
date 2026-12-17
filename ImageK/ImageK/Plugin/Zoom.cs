using System;
using System.Drawing;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This plugin implements the commands in the Image/Zoom submenu. */
    public class Zoom : PlugIn
    {
        public static void toSelection(ImagePlus imp)
        {
            if (imp == null) return;
            Zoom zoom = new Zoom();
            ImageCanvas ic = imp.getCanvas();
            if (ic != null)
                zoom.zoomToSelection(imp, ic);
        }

        public static void set(ImagePlus imp, double magnification)
        {
            new Zoom().setZoom(imp, magnification, -1, -1);
        }

        public static void set(ImagePlus imp, double magnification, int x, int y)
        {
            new Zoom().setZoom(imp, magnification, x, y);
        }

        public static void @in(ImagePlus imp) => zoomIn(imp);

        public static void zoomIn(ImagePlus imp)
        {
            ImageCanvas ic = imp?.getCanvas();
            if (ic == null) return;
            int x = ic.screenX(imp.getWidth() / 2);
            int y = ic.screenY(imp.getHeight() / 2);
            ic.zoomIn(x, y);
            if (ic.getMagnification() <= 1.0)
                imp.repaintWindow();
        }

        public static void @out(ImagePlus imp) => zoomOut(imp);

        public static void zoomOut(ImagePlus imp)
        {
            ImageCanvas ic = imp?.getCanvas();
            if (ic == null) return;
            int x = ic.screenX(imp.getWidth() / 2);
            int y = ic.screenY(imp.getHeight() / 2);
            ic.zoomOut(x, y);
            if (ic.getMagnification() <= 1.0)
                imp.repaintWindow();
        }

        public static void unzoom(ImagePlus imp)
        {
            ImageCanvas ic = imp?.getCanvas();
            if (ic != null)
                ic.unzoom();
        }

        public static void maximize(ImagePlus imp)
        {
            ImageWindow win = imp?.getWindow();
            if (win != null)
                win.maximize();
        }

        public void run(string arg)
        {
            arg = arg ?? "";
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            ImageCanvas ic = imp.getCanvas();
            if (ic == null)
                return;
            Point loc = ic.getCursorLoc();
            if (!ic.cursorOverImage())
            {
                Rectangle srcRect = ic.getSrcRect();
                loc = new Point(srcRect.X + srcRect.Width / 2, srcRect.Y + srcRect.Height / 2);
            }
            int x = ic.screenX(loc.X);
            int y = ic.screenY(loc.Y);

            if (arg.Equals("in"))
            {
                ic.zoomIn(x, y);
                if (ic.getMagnification() <= 1.0)
                    imp.repaintWindow();
            }
            else if (arg.Equals("out"))
            {
                ic.zoomOut(x, y);
                if (ic.getMagnification() < 1.0)
                    imp.repaintWindow();
            }
            else if (arg.Equals("orig"))
            {
                unzoom(imp);
            }
            else if (arg.Equals("100%"))
            {
                ic.zoom100Percent();
            }
            else if (arg.Equals("to"))
            {
                zoomToSelection(imp, ic);
            }
            else if (arg.Equals("set"))
            {
                setZoom(imp, -1, -1, -1);
            }
            else if (arg.Equals("max"))
            {
                maximize(imp);
            }
            else if (arg.Equals("scale"))
            {
                scaleToFit(imp, ic);
            }
        }

        private void zoomToSelection(ImagePlus imp, ImageCanvas ic)
        {
            Roi roi = imp.getRoi();
            ic.unzoom();
            if (roi == null) return;
            ImageWindow win = imp.getWindow();
            Rectangle w = win != null ? win.Bounds : new Rectangle(0, 0, imp.getWidth(), imp.getHeight());
            Rectangle r = roi.getBounds();
            double mag = ic.getMagnification();
            int marginw = Math.Max(0, (int)(w.Width - mag * imp.getWidth()));
            int marginh = Math.Max(0, (int)(w.Height - mag * imp.getHeight()));
            int x = r.X + r.Width / 2;
            int y = r.Y + r.Height / 2;
            mag = ImageCanvas.getHigherZoomLevel(mag);
            while (r.Width * mag < w.Width - marginw && r.Height * mag < w.Height - marginh)
            {
                ic.zoomIn(ic.screenX(x), ic.screenY(y));
                double cmag = ic.getMagnification();
                if (cmag >= 32.0) break;
                mag = ImageCanvas.getHigherZoomLevel(cmag);
                if (win != null) w = win.Bounds;
            }
        }

        private void setZoom(ImagePlus imp, double mag, int x, int y)
        {
            ImageCanvas ic = imp?.getCanvas();
            if (ic == null)
                return;
            int width = imp.getWidth();
            int height = imp.getHeight();
            if (x == -1)
            {
                x = width / 2;
                y = height / 2;
            }
            Rectangle srcRect = ic.getSrcRect();
            Roi roi = imp.getRoi();
            bool areaSelection = false;
            if (roi != null)
            {
                Rectangle rBounds = roi.getBounds();
                x = rBounds.X + rBounds.Width / 2;
                y = rBounds.Y + rBounds.Height / 2;
                areaSelection = roi.isArea();
                if (areaSelection)
                    srcRect = rBounds;
            }
            ImageWindow win = imp.getWindow();
            int srcWidth = srcRect.Width;
            int srcHeight = srcRect.Height;
            if (mag == -1)
            {
                GenericDialog gd = new GenericDialog("Set Zoom");
                gd.addNumericField("Zoom:", ic.getMagnification() * 200.0, 0, 4, "%");
                gd.addNumericField("X center:", x, 0, 5, "");
                gd.addNumericField("Y center:", y, 0, 5, "");
                if (areaSelection)
                {
                    gd.addNumericField("Width:", srcRect.Width, 0, 5, "");
                    gd.addNumericField("Height:", srcRect.Height, 0, 5, "");
                }
                gd.showDialog();
                if (gd.wasCanceled()) return;
                mag = gd.getNextNumber() / 100.0;
                x = (int)gd.getNextNumber();
                y = (int)gd.getNextNumber();
                if (areaSelection)
                {
                    srcWidth = (int)gd.getNextNumber();
                    srcHeight = (int)gd.getNextNumber();
                }
            }
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            if (mag <= 0.0) mag = 1.0;

            string options = IJ.MacroRunning() ? Macro.GetOptions() : null;
            bool legacyMacro = areaSelection && options != null && options.Contains("x=") && !options.Contains("width=");
            Rectangle maxBounds = GUI.getMaxWindowBounds(win);
            bool smallImage = mag > 1.0 && width * mag < maxBounds.Width && height * mag < maxBounds.Height;

            if ((areaSelection || smallImage || srcWidth != srcRect.Width || srcHeight != srcRect.Height) && !legacyMacro)
            {
                if (areaSelection && roi.getType() == Roi.RECTANGLE)
                    imp.deleteRoi();
                int cw = Math.Max(1, (int)(srcWidth * mag));
                int ch = Math.Max(1, (int)(srcHeight * mag));
                ic.setSize(cw, ch);
                ic.setSourceRect(new Rectangle(Math.Max(0, x - srcWidth / 2), Math.Max(0, y - srcHeight / 2), srcWidth, srcHeight));
                ic.setMagnification(mag);
                if (win != null)
                    win.Size = new Size(cw + ImageWindow.HGAP * 2 + 16, ch + ImageWindow.VGAP * 2 + win.getSliderHeight() + 48);
                return;
            }

            if (x >= width) x = width - 1;
            if (y >= height) y = height - 1;
            ic.setMagnification(mag);
            double newWidth = width * mag;
            double newHeight = height * mag;
            Size size = ic.Size;
            if (newWidth >= size.Width && newHeight >= size.Height)
            {
                srcWidth = Math.Clamp((int)Math.Round(size.Width / mag), 1, width);
                srcHeight = Math.Clamp((int)Math.Round(size.Height / mag), 1, height);
                int sx = Math.Clamp(x - srcWidth / 2, 0, Math.Max(0, width - srcWidth));
                int sy = Math.Clamp(y - srcHeight / 2, 0, Math.Max(0, height - srcHeight));
                ic.setSourceRect(new Rectangle(sx, sy, srcWidth, srcHeight));
            }
            else
            {
                ic.setSize(Math.Max(1, (int)newWidth), Math.Max(1, (int)newHeight));
                ic.setSourceRect(new Rectangle(0, 0, width, height));
            }
            ic.Draw();
        }

        private static void scaleToFit(ImagePlus imp, ImageCanvas ic)
        {
            if (ic.getScaleToFit())
            {
                ic.setScaleToFit(false);
                ic.unzoom();
                IJ.ShowStatus("Exiting scale to fit mode");
            }
            else
            {
                ic.setScaleToFit(true);
                ic.fitToWindow();
                IJ.ShowStatus("Scale to fit enabled");
            }
        }
    }
}
