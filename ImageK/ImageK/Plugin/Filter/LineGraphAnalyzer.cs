using System;
using System.Collections.Generic;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /**
     * Implements ImageJ's Analyze/Tools/Analyze Line Graph command.
     */
    public class LineGraphAnalyzer : BasePlugInFilter
    {
        private const int MAX_EXTRAPOLATE = 10;
        private const int MAX_Y_JUMP = 10;
        private ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL | NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            analyze(imp);
        }

        public void analyze(ImagePlus imp)
        {
            Plot plot = analyzeToPlot(imp);
            if (plot != null && (IJ.GetInstance() != null || IJ.MacroRunning() || Interpreter.isBatchMode()))
                plot.show();
        }

        /** Extracts coordinate pairs from a digitized line graph and returns the Plot. */
        public Plot analyzeToPlot(ImagePlus imp)
        {
            Calibration cal = imp.getCalibration();
            bool invertedLut = imp.isInvertedLut();
            Roi roi = imp.getRoi();
            ImageProcessor ip = imp.getProcessor();
            Rectangle rect = ip.getRoi();
            int height = ip.getHeight();
            double minThreshold = ip.getMinThreshold();
            double maxThreshold = ip.getMaxThreshold();
            if (minThreshold == ImageProcessor.NO_THRESHOLD)
            {
                double midValue = cal.getCValue(0.5 * (ip.getMin() + ip.getMax()));
                minThreshold = invertedLut ? midValue : -float.MaxValue;
                maxThreshold = invertedLut ? float.MaxValue : midValue;
            }
            int xStart = -1;
            FloatArray xData = new FloatArray(rect.Width);
            List<FloatArray> yDataAll = new List<FloatArray>(10);
            FloatArray yValuesLo = new FloatArray(10);
            FloatArray yValuesHi = new FloatArray(10);
            FloatArray curveValuesLo = new FloatArray(10);
            FloatArray curveValuesHi = new FloatArray(10);
            Extrapolator extrapolator = new Extrapolator();

            for (int x = rect.X; x < rect.X + rect.Width; x++)
            {
                bool lastIsForeground = false;
                for (int y = rect.Y; y < rect.Y + rect.Height; y++)
                {
                    bool isForeground = false;
                    if (roi == null || roi.contains(x, y))
                    {
                        float value = ip.getPixelValue(x, y);
                        isForeground = value >= minThreshold && value <= maxThreshold;
                    }
                    if (isForeground)
                    {
                        if (!lastIsForeground)
                        {
                            yValuesLo.add(y);
                            lastIsForeground = true;
                            if (xStart < 0) xStart = x;
                        }
                    }
                    else if (lastIsForeground)
                    {
                        yValuesHi.add(y - 1);
                        lastIsForeground = false;
                    }
                }
                if (yValuesLo.size() > yValuesHi.size())
                    yValuesHi.add(rect.Y + rect.Height - 1);

                if (xStart >= 0)
                    xData.add((float)cal.getX(x));

                if (yValuesLo.size() > 0)
                {
                    double[] missing = new double[yDataAll.Count];
                    for (int n = 0; n < yDataAll.Count; n++)
                    {
                        FloatArray arr = yDataAll[n];
                        for (int ix = x - xStart - 1; ix >= 0 && ix >= x - xStart - MAX_EXTRAPOLATE; ix--)
                        {
                            if (ix >= arr.size() || float.IsNaN(arr.get(ix)))
                                missing[n]++;
                        }
                    }
                    int[] curveRanks = Tools.rank(missing);
                    for (int i = 0; i < curveRanks.Length; i++)
                    {
                        int n = curveRanks[i];
                        double yExtrapolated = extrapolated(yDataAll[n], x - xStart, extrapolator);
                        double minDistance = double.MaxValue;
                        int jOfMinDist = -1;
                        for (int j = 0; j < yValuesLo.size(); j++)
                        {
                            float yValue = 0.5f * (yValuesLo.get(j) + yValuesHi.get(j));
                            double distance = Math.Abs(yExtrapolated - yValue);
                            double tolerance = yValuesHi.get(j) - yValuesLo.get(j) + 1;
                            distance = Math.Sqrt(distance * distance + tolerance * tolerance) - tolerance;
                            float overlap = float.NaN;
                            if (!float.IsNaN(curveValuesLo.get(n)))
                            {
                                overlap = Math.Min(curveValuesHi.get(n) - yValuesLo.get(j), yValuesHi.get(j) - curveValuesLo.get(n));
                                if (overlap >= -1)
                                    distance *= 0.2;
                            }
                            if (distance < minDistance && (distance <= MAX_Y_JUMP || overlap > -1))
                            {
                                minDistance = distance;
                                jOfMinDist = j;
                            }
                        }
                        if (jOfMinDist >= 0)
                        {
                            addPoint(yDataAll, curveValuesLo, curveValuesHi, n, x - xStart, yValuesLo.get(jOfMinDist), yValuesHi.get(jOfMinDist));
                            yValuesLo.set(jOfMinDist, float.NaN);
                        }
                    }
                    for (int j = 0; j < yValuesLo.size(); j++)
                    {
                        if (!float.IsNaN(yValuesLo.get(j)))
                        {
                            for (int n = 0; n < yDataAll.Count; n++)
                            {
                                FloatArray arr = yDataAll[n];
                                if (arr.size() < x - xStart - MAX_EXTRAPOLATE)
                                {
                                    addPoint(yDataAll, curveValuesLo, curveValuesHi, n, x - xStart, yValuesLo.get(j), yValuesHi.get(j));
                                    yValuesLo.set(j, float.NaN);
                                    break;
                                }
                            }
                        }
                        if (!float.IsNaN(yValuesLo.get(j)))
                            addPoint(yDataAll, curveValuesLo, curveValuesHi, -1, x - xStart, yValuesLo.get(j), yValuesHi.get(j));
                    }
                    yValuesLo.clear();
                    yValuesHi.clear();
                }

                for (int n = 0; n < yDataAll.Count; n++)
                {
                    FloatArray arr = yDataAll[n];
                    if (arr.size() < x - xStart)
                        curveValuesLo.set(n, float.NaN);
                }
            }

            if (xData.size() == 0)
                return null;

            int maxlen = 0;
            for (int n = 0; n < yDataAll.Count; n++)
                if (yDataAll[n].size() > maxlen)
                    maxlen = yDataAll[n].size();

            double[] points = new double[yDataAll.Count];
            for (int n = 0; n < yDataAll.Count; n++)
            {
                FloatArray arr = yDataAll[n];
                for (int ix = 0; ix < arr.size(); ix++)
                {
                    if (!float.IsNaN(arr.get(ix)))
                        points[n]++;
                }
            }
            int[] ranks = Tools.rank(points);

            string xLabel = "X (" + cal.getUnits() + ")";
            string yLabel = "Y (" + cal.getYUnit() + ")";
            Plot plot = new Plot(WindowManager.getUniqueName("Line Graph"), xLabel, yLabel);
            float[] xArray = xData.toArray();
            if (xArray.Length > maxlen)
            {
                float[] trimmed = new float[maxlen];
                Array.Copy(xArray, trimmed, maxlen);
                xArray = trimmed;
            }
            for (int i = ranks.Length - 1; i >= 0; i--)
            {
                int n = ranks[i];
                float[] yArray = yDataAll[n].toArray();
                for (int j = 0; j < yArray.Length; j++)
                {
                    if (cal.scaled())
                        yArray[j] = (float)cal.getY(yArray[j], height);
                    else
                        yArray[j] = height - 1 - yArray[j];
                }
                plot.addPoints(xArray, yArray, null, Plot.LINE, "y" + (ranks.Length - i));
            }
            plot.setLimitsToFit(false);
            return plot;
        }

        private static void addPoint(List<FloatArray> yDataAll, FloatArray curveValuesLo, FloatArray curveValuesHi, int n, int x, float yLo, float yHi)
        {
            if (n < 0)
            {
                yDataAll.Add(new FloatArray());
                n = yDataAll.Count - 1;
                curveValuesLo.add(yLo);
                curveValuesHi.add(yHi);
            }
            FloatArray arr = yDataAll[n];
            for (int i = arr.size(); i < x; i++)
                arr.add(float.NaN);
            arr.add(0.5f * (yLo + yHi));
            curveValuesLo.set(n, yLo);
            curveValuesHi.set(n, yHi);
        }

        private static float extrapolated(FloatArray arr, int x, Extrapolator extrapolator)
        {
            extrapolator.clear();
            for (int i = 0, ix = x - 1; ix >= 0; ix--)
            {
                if (ix >= arr.size()) continue;
                double y = arr.get(ix);
                if (double.IsNaN(y) && ix < x - MAX_EXTRAPOLATE && i == 0)
                    return float.NaN;
                if (ix < x - MAX_EXTRAPOLATE)
                    break;
                if (!double.IsNaN(y))
                {
                    extrapolator.add(ix, y);
                    i++;
                }
            }
            return (float)extrapolator.extrapolate(x);
        }

        private sealed class Extrapolator
        {
            private int counter;
            private double sumX, sumY, sumXY, sumX2;
            private double firstX, firstY = double.NaN;

            public void clear()
            {
                counter = 0;
                sumX = 0;
                sumY = 0;
                sumXY = 0;
                sumX2 = 0;
                firstY = double.NaN;
            }

            public void add(double x, double y)
            {
                counter++;
                sumX += x;
                sumY += y;
                sumXY += x * y;
                sumX2 += x * x;
                if (double.IsNaN(firstY))
                {
                    firstX = x;
                    firstY = y;
                }
            }

            public double extrapolate(double x)
            {
                if (counter <= 0)
                    return double.NaN;
                double slope = (sumXY - sumX * sumY / counter) / (sumX2 - sumX * sumX / counter);
                if (double.IsNaN(slope) && Math.Abs(x - firstX) <= 3)
                    slope = 0;
                return firstY + slope * (x - firstX);
            }
        }
    }
}
