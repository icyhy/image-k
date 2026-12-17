using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Frame
{
    /** ImageJ plugin that does curve fitting using the CurveFitter class. */
    public class Fitter : PlugInFrame
    {
        private readonly ComboBox fit;
        private readonly Button doIt, openBtn, applyBtn;
        private readonly CheckBox settings;
        private readonly TextBox textArea;

        private readonly double[] dx = { 0, 1, 2, 3, 4, 5 };
        private readonly double[] dy = { 0, 0.9, 4.5, 8, 18, 24 };
        private double[] x, y;

        private static CurveFitter cf;
        private static int fitType = -1;
        private static string equation = "y = a + b*x + c*x*x";
        private const int USER_DEFINED = -1;

        public Fitter()
            : base("Curve Fitter")
        {
            WindowManager.addWindow(this);
            Size = new Size(460, 360);
            StartPosition = FormStartPosition.CenterScreen;

            var topPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(4)
            };

            fit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 };
            for (int i = 0; i < CurveFitter.fitList.Length; i++)
                fit.Items.Add(CurveFitter.fitList[CurveFitter.sortedTypes[i]]);
            fit.Items.Add("*User-defined*");
            fit.SelectedIndex = 0;
            topPanel.Controls.Add(fit);

            doIt = new Button { Text = " Fit ", AutoSize = true };
            doIt.Click += (s, e) =>
            {
                int selectedFitType = CurveFitter.getFitCode(fit.SelectedItem?.ToString() ?? CurveFitter.fitList[0]);
                doFit(selectedFitType);
            };
            topPanel.Controls.Add(doIt);

            openBtn = new Button { Text = "Open", AutoSize = true };
            openBtn.Click += (s, e) => open();
            topPanel.Controls.Add(openBtn);

            applyBtn = new Button { Text = "Apply", AutoSize = true };
            applyBtn.Click += (s, e) =>
            {
                ImagePlus transformed = applyFunction(WindowManager.getCurrentImage());
                if (transformed != null && IJ.GetInstance() != null)
                    transformed.Show();
            };
            topPanel.Controls.Add(applyBtn);

            settings = new CheckBox { Text = "Show settings", AutoSize = true, Checked = false };
            topPanel.Controls.Add(settings);

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < dx.Length; i++)
                sb.Append(IJ.d2s(dx[i], 2)).Append("  ").Append(IJ.d2s(dy[i], 2)).Append(Environment.NewLine);

            textArea = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font(FontFamily.GenericMonospace, 10f),
                Text = sb.ToString()
            };

            Controls.Add(textArea);
            Controls.Add(topPanel);

            if (IJ.GetInstance() != null)
                Show();
        }

        public void setDataText(string text)
        {
            textArea.Text = text ?? "";
        }

        public CurveFitter getCurveFitter() => cf;

        /** Fit data in the textArea, log result and create plot if UI active. */
        public bool doFit(int selectedType)
        {
            if (!getData())
            {
                IJ.beep();
                return false;
            }
            cf = new CurveFitter(x, y);
            cf.setStatusAndEsc("Optimization: Iteration ", true);
            try
            {
                if (selectedType == USER_DEFINED)
                {
                    string eqn = getEquation();
                    if (eqn == null)
                        return false;
                    int paramsCount = cf.doCustomFit(eqn, null, settings.Checked);
                    if (paramsCount == 0)
                    {
                        IJ.beep();
                        IJ.log("Bad formula; should be:\n   y = function(x, a, ...)");
                        return false;
                    }
                }
                else
                {
                    cf.doFit(selectedType, settings.Checked);
                }

                if (cf.getStatus() == Minimizer.INITIALIZATION_FAILURE)
                {
                    IJ.beep();
                    IJ.ShowStatus(cf.getStatusString());
                    return false;
                }
                if (double.IsNaN(cf.getSumResidualsSqr()))
                {
                    IJ.beep();
                    IJ.ShowStatus("Error: fit yields Not-a-Number");
                    return false;
                }
            }
            catch (Exception e)
            {
                IJ.error("Curve Fitter", e.Message);
                return false;
            }

            if (IJ.GetInstance() != null)
            {
                IJ.log(cf.getResultString());
                plot(cf);
            }
            fitType = selectedType;
            return true;
        }

        private static string getEquation()
        {
            GenericDialog gd = new GenericDialog("Formula");
            gd.addStringField("Formula:", equation, 38);
            gd.showDialog();
            if (gd.wasCanceled())
                return null;
            equation = gd.getNextString();
            return equation;
        }

        public static void plot(CurveFitter fitter) => plot(fitter, false);

        public static void plot(CurveFitter fitter, bool eightBitCalibrationPlot)
        {
            if (fitter == null)
                return;
            Plot p = fitter.getPlot(eightBitCalibrationPlot ? 256 : 100);
            if (IJ.GetInstance() != null)
                p.show();
        }

        public bool getData()
        {
            string text = zapGremlins(textArea.Text ?? "");
            string[] tokens = text.Split(new[] { ' ', '\t', '\n', '\r', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 4 || (tokens.Length % 2) != 0)
            {
                IJ.ShowStatus("Data error: min. two (x,y) pairs needed");
                return false;
            }
            int n = tokens.Length / 2;
            x = new double[n];
            y = new double[n];
            for (int i = 0; i < n; i++)
            {
                x[i] = Tools.parseDouble(tokens[2 * i]);
                y[i] = Tools.parseDouble(tokens[2 * i + 1]);
                if (double.IsNaN(x[i]) || double.IsNaN(y[i]))
                {
                    IJ.ShowStatus("Data error: Bad number at " + i);
                    return false;
                }
            }
            return true;
        }

        /** Creates a duplicate 32-bit image where the fitted function is applied to each pixel value. */
        public ImagePlus applyFunction(ImagePlus img)
        {
            if (cf == null || fitType < 0)
            {
                IJ.error("No function available");
                return null;
            }
            if (img == null)
            {
                IJ.noImage();
                return null;
            }
            double[] p = cf.getParams();
            int width = img.getWidth();
            int height = img.getHeight();
            float[] data = new float[width * height];
            ImageProcessor ip = img.getProcessor();
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    float value = ip.getPixelValue(px, py);
                    data[py * width + px] = (float)cf.f(p, value);
                }
            }
            ImageProcessor ip2 = new FloatProcessor(width, height, data, ip.getColorModel());
            return new ImagePlus(img.getTitle() + "-transformed", ip2);
        }

        private void open()
        {
            OpenDialog od = new OpenDialog("Open Text File...", "");
            string directory = od.GetDirectory();
            string name = od.GetFileName();
            if (name == null)
                return;
            string path = Path.Combine(directory ?? "", name);
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (string line in File.ReadLines(path))
                {
                    if (line.Length > 100)
                        break;
                    sb.AppendLine(line);
                }
                textArea.Text = sb.ToString();
            }
            catch (Exception e)
            {
                IJ.error(e.Message);
            }
        }

        private static string zapGremlins(string text)
        {
            char[] chars = text.ToCharArray();
            bool modified = false;
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (c != '\n' && c != '\r' && c != '\t' && (c < 32 || c > 127))
                {
                    chars[i] = ' ';
                    modified = true;
                }
            }
            return modified ? new string(chars) : text;
        }
    }
}
