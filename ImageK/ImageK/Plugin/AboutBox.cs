using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Help/About ImageJ command by opening
        an About ImageJ image window, populated with version and memory info. */
    public class AboutBox : PlugIn
    {
        private const int WIDTH = 450;
        private const int HEIGHT = 300;
        private ImagePlus? aboutImp;
        private string[] aboutLines = Array.Empty<string>();

        public void run(string arg)
        {
            aboutLines = getAboutLines();
            ColorProcessor ip = createAboutProcessor(aboutLines);
            aboutImp = new ImagePlus("About ImageJ", ip);
            ImageWindow.centerNextImage();
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                aboutImp.Show();
            else
                WindowManager.setTempCurrentImage(aboutImp);
        }

        public ImagePlus? getAboutImage() => aboutImp;

        public string[] getAboutLines()
        {
            return new[]
            {
                "ImageJ " + IJ.getFullVersion(),
                "Wayne Rasband and contributors",
                "National Institutes of Health, USA",
                IJ.URL,
                ".NET " + Environment.Version + (IJ.is64Bit() ? " (64-bit)" : " (32-bit)"),
                IJ.freeMemory(),
                "ImageJ is in the public domain"
            };
        }

        private static ColorProcessor createAboutProcessor(string[] lines)
        {
            using var bmp = new Bitmap(WIDTH, HEIGHT);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                using (var bgBrush = new LinearGradientBrush(
                    new Rectangle(0, 0, WIDTH, HEIGHT),
                    Color.FromArgb(14, 24, 52),
                    Color.FromArgb(34, 62, 112),
                    LinearGradientMode.Vertical))
                {
                    g.FillRectangle(bgBrush, 0, 0, WIDTH, HEIGHT);
                }

                using (var borderPen = new Pen(Color.FromArgb(90, 140, 210), 2f))
                {
                    g.DrawRectangle(borderPen, 8, 8, WIDTH - 17, HEIGHT - 17);
                }

                using var titleFont = new Font("SansSerif", 16f, FontStyle.Bold);
                using var bodyFont = new Font("SansSerif", 11.5f, FontStyle.Regular);
                using var textBrush = new SolidBrush(Color.Yellow);
                using var format = new StringFormat { Alignment = StringAlignment.Center };

                float y = 26f;
                for (int i = 0; i < lines.Length; i++)
                {
                    Font font = i == 0 ? titleFont : bodyFont;
                    g.DrawString(lines[i], font, textBrush, WIDTH / 2f, y, format);
                    y += i == 0 ? 42f : 33f;
                }
            }
            return new ColorProcessor(bmp);
        }
    }
}
