using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Displays the active image's look-up table.
     * Implements the Image/Color/Show LUT command.
     */
    public class LutViewer : BasePlugInFilter
    {
        private readonly double guiScale = Prefs.getGuiScale();
        private ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + NO_UNDO + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            ImageProcessor channelIp = imp != null ? imp.getChannelProcessor() : ip;
            ImagePlus lutImp = createLutImage(channelIp);
            if (lutImp == null)
                return;
            if (IJ.GetInstance() != null)
                new LutWindow(lutImp, new ImageCanvas(lutImp), channelIp);
            else
                WindowManager.setTempCurrentImage(lutImp);
        }

        public ImagePlus createLutImage(ImageProcessor ip)
        {
            if (ip == null)
                return null;
            if (ip.getNChannels() == 3)
            {
                IJ.error("RGB images do not have LUTs.");
                return null;
            }
            int xMargin = (int)(35 * guiScale);
            int yMargin = (int)(20 * guiScale);
            int width = (int)(256 * guiScale);
            int height = (int)(128 * guiScale);
            int barHeight = (int)(12 * guiScale);

            IndexColorModel cm = (IndexColorModel)ip.getColorModel();
            LookUpTable lut = new LookUpTable(cm);
            int mapSize = lut.getMapSize();
            byte[] reds = lut.getReds();
            byte[] greens = lut.getGreens();
            byte[] blues = lut.getBlues();
            bool isGray = lut.isGrayscale();

            int imageWidth = width + 2 * xMargin;
            int imageHeight = height + 3 * yMargin;
            Bitmap bmp = new Bitmap(imageWidth, imageHeight);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode = SmoothingMode.Default;
                g.Clear(Color.White);
                using Pen blackPen = new Pen(Color.Black);
                g.DrawRectangle(blackPen, xMargin, yMargin - 1, width + 1, height + 1);

                bool drawSteps = width > mapSize;
                double xShift = drawSteps ? 0.5 : 0.0;

                void drawChannelCurve(byte[] channel, Color penColor)
                {
                    if (channel == null || mapSize <= 0)
                        return;
                    using Pen pen = new Pen(penColor);
                    int x1 = scaledX(-0.5, xMargin, width, mapSize);
                    int y1 = yMargin + height - 1 - (int)Math.Round(((channel[0] & 0xff) - 0.5) * guiScale / 2.0);
                    for (int i = 0; i < mapSize; i++)
                    {
                        int x2 = scaledX(i + xShift, xMargin, width, mapSize);
                        int y2 = yMargin + height - 1 - (int)Math.Round(((channel[i] & 0xff) - 0.5) * guiScale / 2.0);
                        if (drawSteps)
                        {
                            if (i > 0) g.DrawLine(pen, x1, y1, x1, y2);
                            g.DrawLine(pen, x1, y2, x2, y2);
                        }
                        else if (i > 0)
                        {
                            g.DrawLine(pen, x1, y1, x2, y2);
                        }
                        x1 = x2;
                        y1 = y2;
                    }
                }

                drawChannelCurve(reds, isGray ? Color.Black : Color.Red);
                if (!isGray)
                {
                    drawChannelCurve(greens, Color.Green);
                    drawChannelCurve(blues, Color.Blue);
                }

                int x = xMargin;
                int y = yMargin + height + (int)Math.Round(2 * guiScale);
                lut.drawColorBar(g, x, y, width, barHeight);

                y += barHeight + (int)(15 * guiScale);
                using Font font = new Font("SansSerif", (float)(12 * guiScale), FontStyle.Regular, GraphicsUnit.Pixel);
                g.DrawString("0", font, Brushes.Black, x - (float)(4 * guiScale), y - font.Height);
                g.DrawString((mapSize - 1).ToString(), font, Brushes.Black, x + width - (float)(10 * guiScale), y - font.Height);
                g.DrawString("255", font, Brushes.Black, (float)(7 * guiScale), yMargin + (float)(4 * guiScale) - font.Height);
            }

            return new ImagePlus("Look-Up Table", bmp);
        }

        private static int scaledX(double x, int xMargin, int width, int mapSize)
        {
            return xMargin + (int)Math.Round(0.5 + (x + 0.5) * width * (1.0 / mapSize));
        }
    }

    public class LutWindow : ImageWindow
    {
        private readonly ImageProcessor ip;

        public LutWindow(ImagePlus imp, ImageCanvas ic, ImageProcessor ip)
            : base(imp, ic)
        {
            this.ip = ip;
            addPanel();
        }

        private void addPanel()
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true
            };
            var button = new Button { Text = " List... ", AutoSize = true };
            button.Click += (s, e) => list(ip).show("LUT");
            panel.Controls.Add(button);
            Controls.Add(panel);
        }

        public static ResultsTable list(ImageProcessor ip)
        {
            IndexColorModel icm = (IndexColorModel)ip.getColorModel();
            int size = icm.getMapSize();
            byte[] r = new byte[size];
            byte[] g = new byte[size];
            byte[] b = new byte[size];
            icm.getReds(r);
            icm.getGreens(g);
            icm.getBlues(b);
            ResultsTable rt = new ResultsTable();
            for (int i = 0; i < size; i++)
            {
                rt.setValue("Index", i, i);
                rt.setValue("Red", i, r[i] & 255);
                rt.setValue("Green", i, g[i] & 255);
                rt.setValue("Blue", i, b[i] & 255);
            }
            return rt;
        }
    }
}
