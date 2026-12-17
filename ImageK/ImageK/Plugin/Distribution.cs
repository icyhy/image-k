using System;
using System.Collections;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /**
     * This plugin implements the Analyze/Distribution command.
     * It reads the data from the ResultsTable and plots a frequency histogram.
     */
    public class Distribution : PlugIn
    {
        private static string parameter = "Area";
        private static bool autoBinning = true;
        private static int nBins = 10;
        private static string range = "0-0";
        private CheckBox checkbox;
        private TextBox nBinsField, rangeField;
        private string defaultNBins, defaultRange;

        public void run(string arg)
        {
            ResultsTable rt = Analyzer.getResultsTable();
            if (rt == null || rt.size() == 0)
            {
                IJ.error("Distribution", "The \"Results\" table is empty");
                return;
            }
            run(rt);
        }

        public void run(ResultsTable rt)
        {
            if (rt == null || rt.size() == 0)
                return;
            int count = rt.size();
            string head = rt.getColumnHeadings() ?? "";
            string[] rawTokens = head.Split(new[] { '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (rawTokens.Length == 0)
                return;
            // First token in getColumnHeadings() is often " " or row-label header if present
            int startIdx = (rawTokens.Length > 1 && (rawTokens[0].Trim().Length == 0 || rt.getColumnIndex(rawTokens[0]) < 0)) ? 1 : 0;
            string[] strings = new string[rawTokens.Length - startIdx];
            Array.Copy(rawTokens, startIdx, strings, 0, strings.Length);
            if (strings.Length == 0)
                return;

            defaultNBins = "" + nBins;
            defaultRange = range;
            GenericDialog gd = new GenericDialog("Distribution");
            gd.addChoice("Parameter: ", strings, strings[getIndex(strings)]);
            gd.setInsets(0, 40, 0);
            gd.addMessage(count + " data points", null, Color.DarkGray);
            gd.addCheckbox("Automatic binning", autoBinning);
            gd.addNumericField("or specify bins:", nBins, 0);
            gd.addStringField("and range:", range);

            if (!IJ.isMacro())
            {
                ArrayList numFields = gd.getNumericFields();
                ArrayList strFields = gd.getStringFields();
                ArrayList cbs = gd.getCheckboxes();
                if (cbs != null && cbs.Count > 0)
                    checkbox = cbs[0] as CheckBox;
                if (numFields != null && numFields.Count > 0 && numFields[0] is TextBox nf)
                {
                    nBinsField = nf;
                    nBinsField.TextChanged += onFieldChanged;
                }
                if (strFields != null && strFields.Count > 0 && strFields[0] is TextBox sf)
                {
                    rangeField = sf;
                    rangeField.TextChanged += onFieldChanged;
                }
            }

            gd.showDialog();
            if (gd.wasCanceled())
                return;

            parameter = gd.getNextChoice();
            autoBinning = gd.getNextBoolean();
            double nMin = 0.0, nMax = 0.0;
            if (!autoBinning)
            {
                nBins = (int)gd.getNextNumber();
                range = gd.getNextString() ?? "0-0";
                string normalized = Regex.Replace(range, @"([0-9.])[\t ]*-", "$1,");
                string[] minAndMax = normalized.Split(',');
                nMin = minAndMax.Length >= 1 ? Tools.parseDouble(minAndMax[0]) : double.NaN;
                nMax = minAndMax.Length == 2 ? Tools.parseDouble(minAndMax[1]) : double.NaN;
                if (double.IsNaN(nMin) || double.IsNaN(nMax))
                {
                    nMin = 0.0;
                    nMax = 0.0;
                    range = "0-0";
                }
            }

            int binsToUse = nBins;
            ImageStatistics stats = computeDistribution(rt, parameter, autoBinning, ref binsToUse, nMin, nMax, out ImagePlus imp);
            if (stats == null)
                return;
            nBins = binsToUse;

            if (!IJ.isMacro() || IJ.GetInstance() != null)
            {
                HistogramWindow hw = new HistogramWindow(parameter + " Distribution", imp, stats);
                try
                {
                    ResultsTable rt2 = hw.getResultsTable();
                    int col = rt2.getColumnIndex("bin start");
                    float[] xvalues = col >= 0 ? rt2.getColumn(col) : null;
                    col = rt2.getColumnIndex("count");
                    float[] yvalues = col >= 0 ? rt2.getColumn(col) : null;
                    ImagePlus img = hw.getImagePlus();
                    if (img != null)
                    {
                        img.setProperty("XValues", xvalues);
                        img.setProperty("YValues", yvalues);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        public static ImageStatistics computeDistribution(ResultsTable rt, string colName, bool autoBin, ref int bins, double min, double max, out ImagePlus dataImp)
        {
            dataImp = null;
            if (rt == null)
                return null;
            int count = rt.size();
            int index = rt.getColumnIndex(colName);
            float[] data = index >= 0 ? rt.getColumn(index) : null;
            if (data == null)
            {
                IJ.error("Distribution", "No available results: \"" + colName + "\"");
                return null;
            }
            if (data.Length > count)
            {
                float[] trimmed = new float[count];
                Array.Copy(data, 0, trimmed, 0, count);
                data = trimmed;
            }

            float[] pars = new float[11];
            computeStats(count, data, pars);
            if (autoBin)
            {
                // Scott's method (1979 Biometrika, 66:605-610): 3.49 * sd * N^(-1/3)
                float binWidth = (float)(3.49 * pars[7] * Math.Pow(count, -1.0 / 3.0));
                bins = binWidth > 0f ? (int)Math.Floor(((pars[4] - pars[3]) / binWidth) + 0.5) : 2;
                if (bins < 2)
                    bins = 2;
            }
            else if (bins < 2)
            {
                bins = 2;
            }

            ImageProcessor ip = new FloatProcessor(count, 1, data, null);
            dataImp = new ImagePlus("", ip);
            ImageStatistics stats = new StackStatistics(dataImp, bins, min, max);
            int maxCount = 0;
            int[] hist = stats.Histogram;
            for (int i = 0; i < hist.Length; i++)
            {
                if (hist[i] > maxCount)
                    maxCount = hist[i];
            }
            stats.histYMax = maxCount;
            return stats;
        }

        private static int getIndex(string[] strings)
        {
            for (int i = 0; i < strings.Length; i++)
            {
                if (strings[i].Equals(parameter))
                    return i;
            }
            return 0;
        }

        private void onFieldChanged(object sender, EventArgs e)
        {
            if (checkbox == null)
                return;
            if (nBinsField != null && !string.Equals(defaultNBins, nBinsField.Text, StringComparison.Ordinal))
                checkbox.Checked = false;
            if (rangeField != null && !string.Equals(defaultRange, rangeField.Text, StringComparison.Ordinal))
                checkbox.Checked = false;
        }

        private static void computeStats(int nc, float[] data, float[] pars)
        {
            float min = float.MaxValue, max = float.MinValue, totl = 0, adev = 0, var = 0, skew = 0, kurt = 0;
            for (int i = 0; i < nc; i++)
            {
                totl += data[i];
                if (data[i] < min) min = data[i];
                if (data[i] > max) max = data[i];
            }
            float ave = totl / nc;
            for (int i = 0; i < nc; i++)
            {
                float s = data[i] - ave;
                adev += Math.Abs(s);
                float p = s * s;
                var += p;
                p *= s;
                skew += p;
                p *= s;
                kurt += p;
            }
            adev /= nc;
            var = nc > 1 ? var / (nc - 1) : 0f;
            float sdev = (float)Math.Sqrt(var);
            if (var > 0)
            {
                skew = skew / (nc * (float)Math.Pow(sdev, 3));
                kurt = kurt / (nc * (float)Math.Pow(var, 2)) - 3f;
            }
            pars[1] = nc;
            pars[2] = totl;
            pars[3] = min;
            pars[4] = max;
            pars[5] = ave;
            pars[6] = adev;
            pars[7] = sdev;
            pars[8] = var;
            pars[9] = skew;
            pars[10] = kurt;
        }
    }
}
