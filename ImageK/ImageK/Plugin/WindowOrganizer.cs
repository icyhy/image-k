using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This class implements the Window menu's "Show All", "Main Window", "Cascade" and "Tile" commands. */
    public class WindowOrganizer : PlugIn
    {
        private const int XSTART = 4, YSTART = 94, XOFFSET = 8, YOFFSET = 24, MAXSTEP = 200, GAP = 2;
        private const int titlebarHeight = 24;

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("imagej"))
            {
                showImageJ();
                return;
            }
            int[] wList = WindowManager.getIDList();
            if (arg.Equals("show"))
            {
                showAll(wList);
                return;
            }
            if (wList == null || wList.Length == 0)
            {
                IJ.noImage();
                return;
            }
            if (arg.Equals("tile"))
                tileWindows(wList);
            else
                cascadeWindows(wList);
        }

        public static Rectangle[] computeTileLayout(Size[] windowSizes, Rectangle screen)
        {
            if (windowSizes == null || windowSizes.Length == 0)
                return Array.Empty<Rectangle>();
            int nPics = windowSizes.Length;
            double totalW = 0, totalH = 0;
            for (int i = 0; i < nPics; i++)
            {
                totalW += Math.Max(64, windowSizes[i].Width);
                totalH += Math.Max(64, windowSizes[i].Height + titlebarHeight);
            }
            int tileWidth = Math.Min((int)(totalW / nPics), Math.Max(64, screen.Width - 2 * GAP));
            int tileHeight = Math.Min((int)(totalH / nPics), Math.Max(64, screen.Height - YSTART));

            bool theyFit;
            int guard = 0;
            do
            {
                int hloc = XSTART;
                int vloc = YSTART;
                theyFit = true;
                int i = 0;
                do
                {
                    i++;
                    if (hloc + tileWidth > screen.Width)
                    {
                        hloc = XSTART;
                        vloc += tileHeight;
                        if (vloc + tileHeight > screen.Height)
                            theyFit = false;
                    }
                    hloc += tileWidth + GAP;
                } while (theyFit && i < nPics);
                if (!theyFit)
                {
                    tileWidth = Math.Max(32, (int)(tileWidth * 0.98 + 0.5));
                    tileHeight = Math.Max(32, (int)(tileHeight * 0.98 + 0.5));
                }
            } while (!theyFit && ++guard < 500);

            var rects = new Rectangle[nPics];
            int cx = XSTART, cy = YSTART;
            for (int i = 0; i < nPics; i++)
            {
                if (cx + tileWidth > screen.Width)
                {
                    cx = XSTART;
                    cy += tileHeight;
                }
                rects[i] = new Rectangle(cx + screen.X, cy + screen.Y, tileWidth, tileHeight);
                cx += tileWidth + GAP;
            }
            return rects;
        }

        public static Point[] computeCascadeLayout(Size[] windowSizes, Rectangle screen)
        {
            if (windowSizes == null || windowSizes.Length == 0)
                return Array.Empty<Point>();
            var locs = new Point[windowSizes.Length];
            int x = XSTART, y = YSTART;
            int xstep = Math.Min(MAXSTEP, (int)(Math.Max(64, windowSizes[0].Width) * 0.8));
            int xstart = XSTART;
            for (int i = 0; i < windowSizes.Length; i++)
            {
                Size d = windowSizes[i];
                if (y + d.Height * 0.67 > screen.Height)
                {
                    xstart += xstep;
                    if (xstart + d.Width * 0.67 > screen.Width)
                        xstart = XSTART + XOFFSET;
                    x = xstart;
                    y = YSTART;
                }
                locs[i] = new Point(x + screen.X, y + screen.Y);
                x += XOFFSET;
                y += YOFFSET;
            }
            return locs;
        }

        private void tileWindows(int[] wList)
        {
            Rectangle screen = GUI.getMaxWindowBounds(IJ.GetInstance());
            var sizes = new Size[wList.Length];
            var wins = new ImageWindow[wList.Length];
            for (int i = 0; i < wList.Length; i++)
            {
                wins[i] = getWindow(wList[i]);
                sizes[i] = wins[i] != null ? wins[i].Size : new Size(256, 256);
            }
            Rectangle[] rects = computeTileLayout(sizes, screen);
            for (int i = 0; i < wins.Length; i++)
            {
                ImageWindow win = wins[i];
                if (win == null) continue;
                win.WindowState = FormWindowState.Normal;
                win.Location = rects[i].Location;
                ImageCanvas canvas = win.getCanvas();
                while (canvas != null && win.Width * 0.85 >= rects[i].Width && canvas.getMagnification() > 0.03125)
                    canvas.zoomOut(0, 0);
                win.BringToFront();
            }
        }

        private void cascadeWindows(int[] wList)
        {
            Rectangle screen = GUI.getMaxWindowBounds(IJ.GetInstance());
            var sizes = new Size[wList.Length];
            var wins = new ImageWindow[wList.Length];
            for (int i = 0; i < wList.Length; i++)
            {
                wins[i] = getWindow(wList[i]);
                sizes[i] = wins[i] != null ? wins[i].Size : new Size(256, 256);
            }
            Point[] locs = computeCascadeLayout(sizes, screen);
            for (int i = 0; i < wins.Length; i++)
            {
                ImageWindow win = wins[i];
                if (win == null) continue;
                win.WindowState = FormWindowState.Normal;
                win.Location = locs[i];
                win.BringToFront();
            }
        }

        private static ImageWindow getWindow(int id) => WindowManager.getImage(id)?.getWindow();

        private static void showImageJ()
        {
            ImageK ij = IJ.GetInstance();
            ij?.BringToFront();
        }

        private static void showAll(int[] wList)
        {
            if (wList != null)
            {
                for (int i = 0; i < wList.Length; i++)
                {
                    ImageWindow win = getWindow(wList[i]);
                    if (win != null)
                        WindowManager.toFront(win);
                }
            }
            IJ.GetInstance()?.BringToFront();
        }
    }
}
