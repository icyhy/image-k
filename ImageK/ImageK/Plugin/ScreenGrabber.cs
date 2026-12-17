using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Plugins/Utilities/Capture Screen,
        Capture Delayed... and Capture Image commands. */
    public class ScreenGrabber : PlugIn
    {
        private static int delay = 10;

        public void run(string arg)
        {
            arg ??= "";
            ImagePlus? imp2;
            if (arg == "image" || arg == "flatten")
                imp2 = captureImage();
            else if (arg == "delay")
                imp2 = captureDelayed();
            else
                imp2 = captureScreen();

            if (imp2 != null)
            {
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                    imp2.Show();
                else
                    WindowManager.setTempCurrentImage(imp2);
            }
        }

        private ImagePlus? captureDelayed()
        {
            var gd = new GenericDialog("Delayed Capture");
            gd.addNumericField("Delay (seconds):", delay, 0);
            gd.showDialog();
            if (gd.wasCanceled())
                return null;

            int sec = (int)gd.getNextNumber();
            if (sec < 0) return null;
            if (sec > 60) sec = 60;
            delay = sec;

            for (int i = 0; i < sec; i++)
            {
                IJ.wait(1000);
                IJ.ShowStatus($"Delayed capture: {i + 1}/{sec}");
                if (sec > 4 && i == sec - 2)
                    IJ.beep();
            }
            return captureScreen();
        }

        /** Captures the entire screen and returns it as an ImagePlus. */
        public ImagePlus? captureScreen()
        {
            try
            {
                Rectangle r = GUI.getScreenBounds(IJ.GetInstance());
                if (r.Width <= 0 || r.Height <= 0)
                    return null;
                using var bmp = new Bitmap(r.Width, r.Height);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                }
                return new ImagePlus("Screenshot", new ColorProcessor(bmp));
            }
            catch
            {
                return null;
            }
        }

        /** Captures the active image window (or flattens the image in headless mode)
            and returns it as an ImagePlus. */
        public ImagePlus? captureImage()
        {
            ImagePlus? imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return null;
            }

            string title = WindowManager.getUniqueName(imp.getTitle());
            ImageWindow? win = imp.getWindow();
            if (win != null && win.Visible && IJ.GetInstance() != null)
            {
                win.BringToFront();
                IJ.wait(250);
                ImageCanvas ic = win.getCanvas();
                Rectangle bounds = ic.Bounds;
                Point screenPt = win.PointToScreen(bounds.Location);
                Rectangle r = new Rectangle(screenPt.X, screenPt.Y, bounds.Width, bounds.Height);
                bool wasHidden = ic.hideZoomIndicator(true);
                IJ.wait(100);
                try
                {
                    if (r.Width > 0 && r.Height > 0)
                    {
                        using var bmp = new Bitmap(r.Width, r.Height);
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                        }
                        return new ImagePlus(title, new ColorProcessor(bmp));
                    }
                }
                catch
                {
                    // Fall through to off-screen flatten fallback
                }
                finally
                {
                    ic.hideZoomIndicator(wasHidden);
                }
            }

            ImagePlus flat = imp.flatten();
            return new ImagePlus(title, flat.getProcessor().convertToRGB());
        }
    }
}
