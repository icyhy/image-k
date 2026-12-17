using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Frame
{
    /** Implements the Image/Color/Color Picker command. */
    public class ColorPicker : PlugInDialog
    {
        public static int ybase = 2;
        private const int colorWidth = 22;
        private const int colorHeight = 16;
        private const int columns = 5;
        private const int rows = 20;
        private static ColorPicker instance;
        private readonly ColorGenerator cg;
        private readonly ColorCanvas colorCanvas;
        internal readonly TextBox colorField;

        public ColorPicker()
            : base("CP")
        {
            if (instance != null && !instance.IsDisposed)
            {
                WindowManager.toFront(instance);
                return;
            }
            double scale = Prefs.getGuiScale();
            if (scale <= 0) scale = 1.0;
            instance = this;
            WindowManager.addWindow(this);

            int width = columns * colorWidth;
            int height = rows * colorHeight + ybase;
            cg = new ColorGenerator(width, height, new int[width * height]);
            cg.drawColors(colorWidth, colorHeight, columns, rows);
            colorCanvas = new ColorCanvas((int)(width * scale), (int)(height * scale), this, cg, scale);

            string hexColor = Colors.colorToString(ToolBar.getForegroundColor());
            colorField = new TextBox
            {
                Text = hexColor,
                ReadOnly = true,
                Width = (int)(width * scale)
            };

            var panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(2)
            };
            panel.Controls.Add(colorCanvas);
            panel.Controls.Add(colorField);
            Controls.Add(panel);

            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            StartPosition = FormStartPosition.CenterScreen;

            if (IJ.GetInstance() != null)
                Show();
        }

        public ImageProcessor getColorPaletteProcessor() => cg;

        public void clickAt(int x, int y, bool doubleClick = false)
        {
            colorCanvas?.handleClick(x, y, doubleClick);
        }

        public override void close()
        {
            instance = null;
            base.close();
        }

        public static void update()
        {
            ColorPicker cp = instance;
            if (cp != null && !cp.IsDisposed && cp.colorCanvas != null)
            {
                cp.cg.refreshBackground(false);
                cp.cg.refreshForeground(false);
                cp.colorCanvas.Invalidate();
                cp.colorField.Text = Colors.colorToString(ToolBar.getForegroundColor());
            }
        }

        internal static Color HsbToColor(float hue, float saturation, float brightness)
        {
            saturation = Math.Clamp(saturation, 0f, 1f);
            brightness = Math.Clamp(brightness, 0f, 1f);
            int r = 0, g = 0, b = 0;
            if (saturation == 0f)
            {
                r = g = b = (int)(brightness * 255.0f + 0.5f);
            }
            else
            {
                float h = (hue - (float)Math.Floor(hue)) * 6.0f;
                float f = h - (float)Math.Floor(h);
                float p = brightness * (1.0f - saturation);
                float q = brightness * (1.0f - saturation * f);
                float t = brightness * (1.0f - (saturation * (1.0f - f)));
                switch ((int)h)
                {
                    case 0:
                        r = (int)(brightness * 255.0f + 0.5f);
                        g = (int)(t * 255.0f + 0.5f);
                        b = (int)(p * 255.0f + 0.5f);
                        break;
                    case 1:
                        r = (int)(q * 255.0f + 0.5f);
                        g = (int)(brightness * 255.0f + 0.5f);
                        b = (int)(p * 255.0f + 0.5f);
                        break;
                    case 2:
                        r = (int)(p * 255.0f + 0.5f);
                        g = (int)(brightness * 255.0f + 0.5f);
                        b = (int)(t * 255.0f + 0.5f);
                        break;
                    case 3:
                        r = (int)(p * 255.0f + 0.5f);
                        g = (int)(q * 255.0f + 0.5f);
                        b = (int)(brightness * 255.0f + 0.5f);
                        break;
                    case 4:
                        r = (int)(t * 255.0f + 0.5f);
                        g = (int)(p * 255.0f + 0.5f);
                        b = (int)(brightness * 255.0f + 0.5f);
                        break;
                    default:
                        r = (int)(brightness * 255.0f + 0.5f);
                        g = (int)(p * 255.0f + 0.5f);
                        b = (int)(q * 255.0f + 0.5f);
                        break;
                }
            }
            return Color.FromArgb(Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
        }

        private sealed class ColorGenerator : ColorProcessor
        {
            private readonly int yb = ybase;
            private int w, h;

            public ColorGenerator(int width, int height, int[] pixels)
                : base(width, height, pixels)
            {
                setAntialiasedText(true);
            }

            public void drawColors(int colorW, int colorH, int cols, int rowsCount)
            {
                w = colorW;
                h = colorH;
                setColor(0xffffff);
                setRoi(0, yb, 110, 320);
                fill();
                drawRamp();
                resetBW();
                flipper();
                refreshBackground(false);
                refreshForeground(false);

                double wd = colorW, hd = colorH;
                for (int x = 2; x < 10; x++)
                {
                    for (int y = 0; y < 32; y++)
                    {
                        float hue = (float)(y / (2 * hd) - 0.15);
                        float saturation, brightness;
                        if (x < 6)
                        {
                            saturation = 1f;
                            brightness = (float)(x * 4 / wd);
                        }
                        else
                        {
                            saturation = 1f - (float)((5 - x) * -4 / wd);
                            brightness = 1f;
                        }
                        Color c = HsbToColor(hue, saturation, brightness);
                        setRoi(x * (w / 2), yb + y * (h / 2), w / 2, h / 2);
                        setColor(c);
                        fill();
                    }
                }
                drawSpectrum(hd);
                resetRoi();
            }

            public void refreshBackground(bool backgroundInFront)
            {
                setColor(0x444444);
                drawRect((w * 2) - 12, yb + 276, (w * 2) + 4, (h * 2) + 4);
                setColor(0x999999);
                drawRect((w * 2) - 11, yb + 277, (w * 2) + 2, (h * 2) + 2);
                setRoi((w * 2) - 10, yb + 278, w * 2, h * 2);
                Color bg = ToolBar.getBackgroundColor();
                setColor(bg);
                fill();
                if (backgroundInFront)
                    drawLabel("B", bg, w * 4 - 18, yb + 278 + h * 2);
            }

            public void refreshForeground(bool backgroundInFront)
            {
                setColor(0x444444);
                drawRect(8, yb + 266, (w * 2) + 4, (h * 2) + 4);
                setColor(0x999999);
                drawRect(9, yb + 267, (w * 2) + 2, (h * 2) + 2);
                setRoi(10, yb + 268, w * 2, h * 2);
                Color fg = ToolBar.getForegroundColor();
                setColor(fg);
                fill();
                if (backgroundInFront)
                    drawLabel("F", fg, 12, yb + 268 + 14);
            }

            private void drawLabel(string label, Color c, int x, int y)
            {
                int intensity = (c.R + c.G + c.B) / 3;
                setColor(intensity < 128 ? Color.White : Color.Black);
                drawString(label, x, y);
            }

            private void drawSpectrum(double hd)
            {
                for (int x = 5; x < 7; x++)
                {
                    for (int y = 0; y < 32; y++)
                    {
                        float hue = (float)(y / (2 * hd) - 0.15);
                        Color c = HsbToColor(hue, 1f, 1f);
                        setRoi(x * (w / 2), yb + y * (h / 2), w / 2, h / 2);
                        setColor(c);
                        fill();
                    }
                }
                setRoi(55, yb + 32, 22, 16); setColor(0xff0000); fill();
                setRoi(55, yb + 120, 22, 16); setColor(0x00ff00); fill();
                setRoi(55, yb + 208, 22, 16); setColor(0x0000ff); fill();
                setRoi(55, yb + 80, 22, 8); setColor(0xffff00); fill();
                setRoi(55, yb + 168, 22, 8); setColor(0x00ffff); fill();
                setRoi(55, yb + 248, 22, 8); setColor(0xff00ff); fill();
            }

            private void drawRamp()
            {
                for (int x = 0; x < w; x++)
                {
                    for (int y = 0; y < (h * 16); y++)
                    {
                        int v = y & 0xff;
                        set(x, yb + y, unchecked((int)0xff000000) | (v << 16) | (v << 8) | v);
                    }
                }
            }

            private void resetBW()
            {
                setColor(0x000000);
                setRoi(92, yb + 300, 9, 7);
                fill();
                drawRect(88, yb + 297, 9, 7);
                setColor(0xffffff);
                setRoi(89, yb + 298, 7, 5);
                fill();
            }

            private void flipper()
            {
                int xa = 90;
                int ya = yb + 272;
                setColor(0x000000);
                drawLine(xa, ya, xa + 9, ya + 9);
                drawLine(xa + 1, ya, xa + 9, ya + 8);
                drawLine(xa, ya + 1, xa + 8, ya + 9);
                drawLine(xa, ya, xa, ya + 5);
                drawLine(xa + 1, ya + 1, xa + 1, ya + 6);
                drawLine(xa, ya, xa + 5, ya);
                drawLine(xa + 1, ya + 1, xa + 6, ya + 1);
                drawLine(xa + 9, ya + 9, xa + 9, ya + 4);
                drawLine(xa + 8, ya + 8, xa + 8, ya + 3);
                drawLine(xa + 9, ya + 9, xa + 4, ya + 9);
                drawLine(xa + 8, ya + 8, xa + 3, ya + 8);
            }
        }

        private sealed class ColorCanvas : Panel
        {
            private readonly Rectangle flipperRect = new Rectangle(86, ybase + 268, 18, 18);
            private readonly Rectangle resetRect = new Rectangle(84, ybase + 293, 21, 18);
            private readonly Rectangle foreground1Rect = new Rectangle(9, ybase + 266, 45, 10);
            private readonly Rectangle foreground2Rect = new Rectangle(9, ybase + 276, 23, 25);
            private readonly Rectangle background1Rect = new Rectangle(33, ybase + 302, 45, 10);
            private readonly Rectangle background2Rect = new Rectangle(56, ybase + 277, 23, 25);
            private bool background;
            private long mouseDownTime;
            private readonly ColorGenerator ip;
            private readonly ColorPicker cp;
            private readonly double scale;

            public ColorCanvas(int width, int height, ColorPicker cp, ColorGenerator ip, double scale)
            {
                Size = new Size(width, height);
                MinimumSize = new Size(width, height);
                this.cp = cp;
                this.ip = ip;
                this.scale = scale > 0 ? scale : 1.0;
                DoubleBuffered = true;
                Cursor = Cursors.Cross;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Image img = ip.createImage();
                if (img != null)
                    e.Graphics.DrawImage(img, 0, 0, Width, Height);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                int x = (int)(e.X / scale);
                int y = (int)(e.Y / scale);
                long now = Environment.TickCount64;
                bool doubleClick = (now - mouseDownTime) <= 250;
                mouseDownTime = now;
                handleClick(x, y, doubleClick);
            }

            public void handleClick(int x, int y, bool doubleClick)
            {
                ip.setLineWidth(1);
                if (ToolBar.getToolId() == ToolBar.DROPPER)
                    IJ.setTool(ToolBar.RECTANGLE);

                if (flipperRect.Contains(x, y))
                {
                    Color c = ToolBar.getBackgroundColor();
                    ToolBar.setBackgroundColor(ToolBar.getForegroundColor());
                    ToolBar.setForegroundColor(c);
                }
                else if (resetRect.Contains(x, y))
                {
                    ToolBar.setForegroundColor(Color.White);
                    ToolBar.setBackgroundColor(Color.Black);
                }
                else if (background1Rect.Contains(x, y) || background2Rect.Contains(x, y))
                {
                    background = true;
                    if (doubleClick) editColor();
                }
                else if (foreground1Rect.Contains(x, y) || foreground2Rect.Contains(x, y))
                {
                    background = false;
                    if (doubleClick) editColor();
                }
                else
                {
                    if (doubleClick)
                        editColor();
                    else
                        setDrawingColor(x, y, background);
                }

                Color activeColor;
                if (background)
                {
                    ip.refreshForeground(true);
                    ip.refreshBackground(true);
                    activeColor = ToolBar.getBackgroundColor();
                }
                else
                {
                    ip.refreshBackground(false);
                    ip.refreshForeground(false);
                    activeColor = ToolBar.getForegroundColor();
                }
                ip.resetRoi();
                cp.colorField.Text = Colors.colorToString(activeColor);
                Invalidate();
            }

            private void setDrawingColor(int x, int y, bool setBg)
            {
                int p = ip.getPixel(x, y);
                int r = (p & 0xff0000) >> 16;
                int g = (p & 0xff00) >> 8;
                int b = p & 0xff;
                Color c = Color.FromArgb(r, g, b);
                if (setBg)
                    ToolBar.setBackgroundColor(c);
                else
                    ToolBar.setForegroundColor(c);
            }

            private void editColor()
            {
                Color c = background ? ToolBar.getBackgroundColor() : ToolBar.getForegroundColor();
                ColorChooser cc = new ColorChooser((background ? "Background" : "Foreground") + " Color", c, false);
                c = cc.getColor();
                if (!c.IsEmpty)
                {
                    if (background)
                        ToolBar.setBackgroundColor(c);
                    else
                        ToolBar.setForegroundColor(c);
                }
            }
        }
    }
}
