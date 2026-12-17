using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /** Implements the Analyze/Calibrate command. */
    public class Calibrator : BasePlugInFilter
    {
        private const string NONE = "None";
        private const string INVERTER = "Pixel Inverter";
        private const string UNCALIBRATED_OD = "Uncalibrated OD";
        private const string CUSTOM = "Custom";
        private const int MAX_STANDARDS = 50;

        private static bool showSettings;
        private bool global1, global2;
        private ImagePlus imp;
        private int choiceIndex;
        private string[] functions;
        private readonly int nFits = Calibration.EXP_RECOVERY + 1;
        private string curveFitError;
        private readonly int spacerIndex;
        private readonly int inverterIndex;
        private readonly int odIndex;
        private readonly int customIndex;
        private static string xText = "";
        private static string yText = "";
        private static bool importedValues;
        private string unit;
        private double lx = 0.02, ly = 0.1;
        private int oldFunction;
        private string fitGoodness;
        private Button openBtn, saveBtn;
        private GenericDialog gd;
        private static bool showPlotFlagSaved = true;
        private bool showPlotFlag;
        private static string unitSaved = Calibration.DEFAULT_VALUE_UNIT;
        private CurveFitter curveFitter;

        public Calibrator()
        {
            spacerIndex = nFits + 1;
            inverterIndex = nFits + 2;
            odIndex = nFits + 3;
            customIndex = nFits + 4;
        }

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL - DOES_RGB + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            global1 = imp.getGlobalCalibration() != null;
            if (!showDialog(imp))
                return;
            if (choiceIndex == customIndex)
            {
                showPlot(null, null, imp.getCalibration(), null);
                return;
            }
            if (imp.getType() == ImagePlus.GRAY32)
            {
                if (choiceIndex == 0)
                    imp.getCalibration().setValueUnit(unit);
                else
                    IJ.error("Calibrate", "Function must be \"None\" for 32-bit images,\nbut you can change the Unit.");
            }
            else
                calibrate(imp);
        }

        public bool showDialog(ImagePlus imp)
        {
            Calibration cal = imp.getCalibration();
            functions = getFunctionList(cal.getFunction() == Calibration.CUSTOM);
            int function = cal.getFunction();
            oldFunction = function;
            double[] p = cal.getCoefficients();
            unit = cal.getValueUnit();
            if (unit == Calibration.DEFAULT_VALUE_UNIT)
                unit = unitSaved;

            string defaultChoice;
            if (function == Calibration.NONE)
                defaultChoice = NONE;
            else if (function < nFits && function == Calibration.STRAIGHT_LINE && p != null && p.Length >= 2 && p[0] == 255.0 && p[1] == -1.0)
                defaultChoice = INVERTER;
            else if (function < nFits && function >= 0)
                defaultChoice = CurveFitter.fitList[function];
            else if (function == Calibration.UNCALIBRATED_OD)
                defaultChoice = UNCALIBRATED_OD;
            else if (function == Calibration.CUSTOM)
                defaultChoice = CUSTOM;
            else
                defaultChoice = NONE;

            string tmpText = getMeans();
            if (!importedValues && !string.IsNullOrEmpty(tmpText))
                xText = tmpText;

            gd = new GenericDialog("Calibrate...");
            gd.addChoice("Function:", functions, defaultChoice);
            gd.addStringField("Unit:", unit, 16);
            gd.addTextAreas(xText, yText, 20, 14);
            if (!IJ.isMacro())
                gd.addPanel(makeButtonPanel());
            gd.addCheckbox("Global calibration", !IJ.isMacro() && global1);
            gd.addCheckbox("Show plot", !IJ.isMacro() && showPlotFlagSaved);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            choiceIndex = gd.getNextChoiceIndex();
            unit = gd.getNextString();
            xText = gd.getTextArea1()?.Text ?? xText ?? "";
            yText = gd.getTextArea2()?.Text ?? yText ?? "";
            if (IJ.isMacro())
            {
                string mOpts = Macro.GetOptions();
                if (mOpts != null)
                {
                    string t1 = Macro.getValue(mOpts, "text1", null);
                    string t2 = Macro.getValue(mOpts, "text2", null);
                    if (t1 != null) xText = t1;
                    if (t2 != null) yText = t2;
                }
            }
            global2 = gd.getNextBoolean();
            showPlotFlag = gd.getNextBoolean();
            showPlotFlagSaved = showPlotFlag;
            unitSaved = unit;
            return true;
        }

        private Panel makeButtonPanel()
        {
            FlowLayoutPanel buttons = new FlowLayoutPanel { AutoSize = true };
            openBtn = new Button { Text = "Open...", AutoSize = true };
            openBtn.Click += (_, _) => open();
            saveBtn = new Button { Text = "Save...", AutoSize = true };
            saveBtn.Click += (_, _) => save();
            buttons.Controls.Add(openBtn);
            buttons.Controls.Add(saveBtn);
            return buttons;
        }

        public void calibrate(ImagePlus imp)
        {
            Calibration cal = imp.getCalibration();
            Calibration calOrig = cal.copy();
            int function = Calibration.NONE;
            bool is16Bits = imp.getType() == ImagePlus.GRAY16;
            double[] parameters = null;
            double[] x = null, y = null;
            bool zeroClip = false;
            curveFitter = null;
            if (choiceIndex <= 0)
            {
                if (oldFunction == Calibration.NONE && !string.IsNullOrEmpty(yText) && !string.IsNullOrEmpty(xText))
                {
                    IJ.error("Calibrate", "Please select a function");
                    return;
                }
                function = Calibration.NONE;
            }
            else if (choiceIndex <= nFits)
            {
                function = choiceIndex - 1;
                x = getData(xText);
                y = getData(yText);
                if (cal.isSigned16Bit() || imp.getProperty("WasSigned") != null)
                {
                    for (int i = 0; i < x.Length; i++)
                        x[i] += 32768;
                    imp.setProperty("WasSigned", "WasSigned");
                }
                if (!validateXValues(imp, x))
                    return;
                if (!cal.calibrated() || y.Length != 0 || function != oldFunction)
                {
                    parameters = doCurveFitting(x, y, function);
                    if (parameters == null)
                    {
                        IJ.error(curveFitError ?? "Curve fitting failed");
                        return;
                    }
                }
                if (!is16Bits && function != Calibration.STRAIGHT_LINE)
                {
                    zeroClip = true;
                    for (int i = 0; i < y.Length; i++)
                    {
                        if (y[i] < 0.0)
                            zeroClip = false;
                    }
                }
            }
            else if (choiceIndex == inverterIndex)
            {
                function = Calibration.STRAIGHT_LINE;
                parameters = new double[] { is16Bits ? 65535.0 : 255.0, -1.0 };
                unit = "Inverted Gray Value";
            }
            else if (choiceIndex == odIndex)
            {
                if (is16Bits)
                {
                    IJ.error("Calibrate", "Uncalibrated OD is not supported on 16-bit images.");
                    return;
                }
                function = Calibration.UNCALIBRATED_OD;
                unit = "Uncalibrated OD";
            }

            cal.setFunction(function, parameters, unit, zeroClip);
            if (function == Calibration.NONE)
                cal.setValueUnit(unit);
            if (!cal.equals(calOrig))
                imp.setCalibration(cal);
            int bitDepth = imp.getBitDepth();
            imp.setGlobalCalibration(global2 ? cal : null);
            if (function != Calibration.NONE && bitDepth != 8 && imp.getNChannels() == 1)
            {
                ImageStatistics stats = imp.getProcessor().getStats();
                if (imp.getDisplayRangeMin() < stats.min || imp.getDisplayRangeMax() > stats.max)
                {
                    imp.resetDisplayRange();
                    imp.updateAndDraw();
                }
            }
            imp.repaintWindow();
            if (global2 && global2 != global1)
                FileOpener.setShowConflictMessage(true);
            if (function != Calibration.NONE && showPlotFlag)
            {
                if (curveFitter != null)
                    Fitter.plot(curveFitter, bitDepth == 8);
                else
                    showPlot(x, y, cal, fitGoodness);
            }
        }

        private static bool validateXValues(ImagePlus imp, double[] x)
        {
            int bitDepth = imp.getBitDepth();
            if (bitDepth == 32 || x == null)
                return true;
            int max = bitDepth == 16 ? 65535 : 255;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] < 0 || x[i] > max)
                {
                    string title = (bitDepth == 8 ? "8-bit" : "16-bit") + " Calibration";
                    IJ.error(title, "Measured (uncalibrated) values in the left\ncolumn must be in the range 0-" + max + ".");
                    return false;
                }
            }
            return true;
        }

        public double[] doCurveFitting(double[] x, double[] y, int fitType)
        {
            if (x == null || y == null || x.Length != y.Length || y.Length == 0)
            {
                IJ.error("Calibrate",
                    "To create a calibration curve, the left column must\n"
                    + "contain a list of measured mean pixel values and the\n"
                    + "right column must contain the same number of calibration\n"
                    + "standard values.");
                return null;
            }
            CurveFitter cf = new CurveFitter(x, y);
            cf.doFit(fitType, showSettings);
            if (cf.getStatus() == Minimizer.INITIALIZATION_FAILURE)
            {
                curveFitError = cf.getStatusString();
                return null;
            }
            int np = cf.getNumParams();
            double[] p = cf.getParams();
            fitGoodness = IJ.d2s(cf.getRSquared(), 6);
            curveFitter = cf;
            double[] parameters = new double[np];
            Array.Copy(p, 0, parameters, 0, np);
            return parameters;
        }

        private void showPlot(double[] x, double[] y, Calibration cal, string rSquared)
        {
            if (!showPlotFlag || !cal.calibrated())
                return;
            float[] ctable = cal.getCTable();
            if (ctable == null)
                return;
            int xmin = 0;
            int xmax = ctable.Length == 256 ? 255 : 65535;
            const int range = 256;
            float[] px = new float[range];
            float[] py = new float[range];
            for (int i = 0; i < range; i++)
            {
                px[i] = (float)((i / 255.0) * xmax);
                py[i] = ctable[(int)px[i]];
            }
            double[] a = Tools.getMinMax(py);
            int fit = cal.getFunction();
            Plot plot = new Plot("Calibration Function", "pixel value", cal.getValueUnit(), px, py);
            plot.setLimits(xmin, xmax, a[0], a[1]);
            if (x != null && y != null && x.Length > 0 && y.Length > 0)
                plot.addPoints(x, y, PlotWindow.CIRCLE);
            double[] p = cal.getCoefficients();
            ly = 0.1;
            if (fit >= 0 && fit <= Calibration.LOG2)
            {
                drawLabel(plot, CurveFitter.fList[fit]);
                ly += 0.04;
            }
            if (p != null)
            {
                int np = p.Length;
                if (np >= 1) drawLabel(plot, "a=" + IJ.d2s(p[0], 6, 10));
                if (np >= 2) drawLabel(plot, "b=" + IJ.d2s(p[1], 6, 10));
                if (np >= 3) drawLabel(plot, "c=" + IJ.d2s(p[2], 6, 10));
                if (np >= 4) drawLabel(plot, "d=" + IJ.d2s(p[3], 6, 10));
                if (np >= 5) drawLabel(plot, "e=" + IJ.d2s(p[4], 6, 10));
                ly += 0.04;
            }
            if (rSquared != null)
                drawLabel(plot, "R^2=" + rSquared);
            plot.show();
        }

        private void drawLabel(Plot plot, string label)
        {
            plot.addLabel(lx, ly, label);
            ly += 0.08;
        }

        private string[] getFunctionList(bool custom)
        {
            int n = nFits + 4 + (custom ? 1 : 0);
            string[] list = new string[n];
            list[0] = NONE;
            for (int i = 0; i < nFits; i++)
                list[1 + i] = CurveFitter.fitList[i];
            list[spacerIndex] = "-";
            list[inverterIndex] = INVERTER;
            list[odIndex] = UNCALIBRATED_OD;
            if (custom)
                list[customIndex] = CUSTOM;
            return list;
        }

        private static string getMeans()
        {
            float[] umeans = Analyzer.getUMeans();
            int count = Analyzer.getCounter();
            if (umeans == null || count == 0)
                return "";
            count = Math.Min(count, Math.Min(umeans.Length, MAX_STANDARDS));
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < count; i++)
                sb.Append(IJ.d2s(umeans[i], 2)).Append('\n');
            importedValues = false;
            return sb.ToString();
        }

        public static double[] getData(string rawText)
        {
            if (string.IsNullOrEmpty(rawText))
                return Array.Empty<double>();
            StringBuilder sb = new StringBuilder(rawText.Length);
            for (int i = 0; i < rawText.Length; i++)
            {
                char c = rawText[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '.' || c == ',' || c == '\n' || c == '\r' || c == ' ' || c == '\t')
                    sb.Append(c == ',' ? ' ' : c);
            }
            string[] tokens = sb.ToString().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<double> list = new List<double>(tokens.Length);
            foreach (string token in tokens)
            {
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    list.Add(d);
                else
                    list.Add(0.0);
            }
            return list.ToArray();
        }

        private void save()
        {
            string text1 = gd.getTextArea1()?.Text ?? "";
            string text2 = gd.getTextArea2()?.Text ?? "";
            double[] x = getData(text1);
            double[] y = getData(text2);
            SaveDialog sd = new SaveDialog("Save as Text...", "calibration", ".txt");
            string name = sd.getFileName();
            if (name == null)
                return;
            string path = Path.Combine(sd.getDirectory() ?? "", name);
            try
            {
                using StreamWriter sw = new StreamWriter(path, false, Encoding.UTF8);
                int n = Math.Max(x.Length, y.Length);
                for (int i = 0; i < n; i++)
                {
                    string xs = x.Length == 0 ? "" : (i < x.Length ? x[i].ToString(CultureInfo.InvariantCulture) : "0");
                    string ys = y.Length == 0 ? "" : (i < y.Length ? y[i].ToString(CultureInfo.InvariantCulture) : "0");
                    sw.WriteLine(xs + "\t" + ys);
                }
            }
            catch (IOException e)
            {
                IJ.error("" + e.Message);
            }
        }

        private void open()
        {
            OpenDialog od = new OpenDialog("Open Calibration...", "");
            string name = od.GetFileName();
            if (name == null)
                return;
            string path = Path.Combine(od.GetDirectory() ?? "", name);
            Plugin.TextReader tr = new Plugin.TextReader();
            ImageProcessor ip = tr.open(path);
            if (ip == null)
                return;
            int width = ip.getWidth();
            int height = ip.getHeight();
            if (!((width == 1 || width == 2) && height > 1))
            {
                IJ.error("Calibrate", "This appears to not be a one or two column text file");
                return;
            }
            StringBuilder sb1 = new StringBuilder();
            for (int i = 0; i < height; i++)
                sb1.Append(ip.getPixelValue(0, i).ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (width == 2)
            {
                StringBuilder sb2 = new StringBuilder();
                for (int i = 0; i < height; i++)
                    sb2.Append(ip.getPixelValue(1, i).ToString(CultureInfo.InvariantCulture)).Append('\n');
                if (gd.getTextArea1() != null)
                    gd.getTextArea1().Text = sb1.ToString();
                if (gd.getTextArea2() != null)
                    gd.getTextArea2().Text = sb2.ToString();
            }
            else if (gd.getTextArea2() != null)
            {
                gd.getTextArea2().Text = sb1.ToString();
            }
            importedValues = true;
        }
    }
}
