using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Plugin;
using ImageK.Util;

namespace ImageK.Gui
{
    /** Displays a dialog that allows the user to select a color using three sliders. */
    public class ColorChooser
    {
        private ArrayList colors, sliders;
        private ColorPanel panel;
        private readonly Color initialColor;
        private readonly int red, green, blue;
        private readonly bool useHSB;
        private readonly string title;
        private readonly Form frame;
        private readonly double scale = Prefs.getGuiScale();

        public ColorChooser(string title, Color initialColor, bool useHSB)
            : this(title, initialColor, useHSB, null)
        {
        }

        public ColorChooser(string title, Color initialColor, bool useHSB, Form frame)
        {
            this.title = title ?? "Color Chooser";
            if (initialColor.IsEmpty)
                initialColor = Color.Black;
            this.initialColor = initialColor;
            red = initialColor.R;
            green = initialColor.G;
            blue = initialColor.B;
            this.useHSB = useHSB;
            this.frame = frame;
        }

        /** Displays a color selection dialog and returns the color selected by the user (or Color.Empty if canceled). */
        public Color getColor()
        {
            GenericDialog gd = frame != null ? new GenericDialog(title, frame) : new GenericDialog(title);
            gd.addSlider("Red:", 0, 255, red);
            gd.addSlider("Green:", 0, 255, green);
            gd.addSlider("Blue:", 0, 255, blue);
            panel = new ColorPanel(initialColor, scale);
            gd.addPanel(panel);
            colors = gd.getNumericFields();
            if (colors != null)
            {
                for (int i = 0; i < colors.Count; i++)
                {
                    if (colors[i] is TextBox tb)
                        tb.TextChanged += onColorTextChanged;
                }
            }
            sliders = gd.getSliders();
            if (sliders != null)
            {
                for (int i = 0; i < sliders.Count; i++)
                {
                    if (sliders[i] is TrackBar tr)
                        tr.ValueChanged += onSliderChanged;
                }
            }
            gd.showDialog();
            if (gd.wasCanceled())
                return Color.Empty;
            int r = Math.Clamp((int)gd.getNextNumber(), 0, 255);
            int g = Math.Clamp((int)gd.getNextNumber(), 0, 255);
            int b = Math.Clamp((int)gd.getNextNumber(), 0, 255);
            return Color.FromArgb(r, g, b);
        }

        private void onColorTextChanged(object sender, EventArgs e)
        {
            if (colors == null || colors.Count < 3 || panel == null)
                return;
            int r = Math.Clamp((int)Tools.parseDouble((colors[0] as TextBox)?.Text ?? "0", 0), 0, 255);
            int g = Math.Clamp((int)Tools.parseDouble((colors[1] as TextBox)?.Text ?? "0", 0), 0, 255);
            int b = Math.Clamp((int)Tools.parseDouble((colors[2] as TextBox)?.Text ?? "0", 0), 0, 255);
            panel.setColor(Color.FromArgb(r, g, b));
            panel.Invalidate();
        }

        private void onSliderChanged(object sender, EventArgs e)
        {
            onColorTextChanged(sender, e);
        }

        private sealed class ColorPanel : Panel
        {
            private readonly int w, h;
            private readonly Font font;
            private Color c;

            public ColorPanel(Color c, double scale)
            {
                this.c = c;
                if (scale <= 0) scale = 1.0;
                w = (int)(150 * scale);
                h = (int)(50 * scale);
                Size = new Size(w, h);
                MinimumSize = new Size(w, h);
                font = new Font(FontFamily.GenericMonospace, (float)(12 * scale), FontStyle.Regular);
                DoubleBuffered = true;
            }

            public void setColor(Color color) => c = color;

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                using (var bg = new SolidBrush(c))
                    g.FillRectangle(bg, 0, 0, w, h);
                int intensity = (c.R + c.G + c.B) / 3;
                Color fg = intensity < 128 ? Color.White : Color.Black;
                string s = Colors.colorToString(c);
                using (var fgBrush = new SolidBrush(fg))
                    g.DrawString(s, font, fgBrush, 5, Math.Max(2, h - font.Height - 4));
                g.DrawRectangle(Pens.Black, 0, 0, w - 1, h - 1);
            }
        }
    }
}
