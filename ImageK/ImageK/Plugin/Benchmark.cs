using System;
using System.Collections.Generic;
using System.Globalization;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** Implements the Plugins/Utilities/Run Benchmark command. */
    public class Benchmark : PlugIn
    {
        private static readonly string[] Results =
        {
            " 6.3|Custom PC (AMD 9700X, Zen 5, 2024)",
            " 6.8|MacBook Pro (M3 Pro, 2023)",
            " 9.5|MacBook Pro (M1 Max, 2021)",
            "10.5|Custom PC (12th Gen Core i9, 2022)",
            "10.9|MacBook Air (M1, 2020, Native)",
            "17.2|iMac Pro (2017)",
            "18.1|MacBook Air (M1, 2020, Rosetta)",
            "22.8|Dell T7920 (Dual Xeon, 282GB RAM, 2018)",
            "24.7|27\" iMac (Early 2015)",
            "29.7|13\" MacBook Pro (Late 2015)",
            "29.7|15\" MacBook Pro (Early 2013)",
            "62.3|Acer Aspire laptop (Core i5, 2014)"
        };

        private int size = 5000;
        private int ops = 62;
        private int counter;
        private ResultsTable? lastResults;

        public void run(string arg)
        {
            int customSize = parseSizeArg(arg);
            if (customSize <= 0)
            {
                ImagePlus? cImp = WindowManager.getCurrentImage();
                if (cImp != null && cImp.getWidth() == 512 && cImp.getHeight() == 512 && cImp.getBitDepth() == 24)
                {
                    IJ.runPlugIn(cImp, "ImageK.Plugin.Filter.Benchmark", "");
                    return;
                }
            }
            else
            {
                size = customSize;
            }

            runBenchmark(size);
        }

        public ResultsTable runBenchmark(int imageSize)
        {
            size = Math.Max(16, imageSize);
            counter = 0;

            IJ.ShowStatus("Creating " + size + "x" + size + " 16-bit image");
            long t0 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            ImageProcessor.setRandomSeed(12345);
            ImagePlus imp = IJ.createImage("Untitled", "16-bit noise", size, size, 1);
            ImageProcessor.setRandomSeed(double.NaN);
            imp.copy();

            for (int i = 0; i < 3; i++)
                analyzeParticles(imp);

            for (int i = 0; i < 3; i++)
            {
                IJ.run(imp, "Median...", "radius=2");
                showProgress("Median");
            }

            for (int i = 0; i < 12; i++)
            {
                IJ.run(imp, "Unsharp Mask...", "radius=1 mask=0.60");
                showProgress("Unsharp Mask");
            }

            ImageProcessor ip = imp.getProcessor();
            ip.snapshot();
            for (int i = 0; i < 12; i++)
            {
                ip.blurGaussian(40);
                showProgress("Gaussian blur");
            }

            ip.reset();
            for (int i = 0; i < 360; i += 20)
            {
                ip.reset();
                ip.rotate(i);
                showProgress("Rotate");
            }

            double scale = 1.2;
            for (int i = 0; i < 14; i++)
            {
                ip.reset();
                ip.scale(scale, scale);
                showProgress("Scale");
                scale *= 1.2;
            }

            double elapsed = (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - t0) / 1000.0;
            var entries = new List<(double TimeValue, string TimeText, string Computer)>();
            for (int i = 0; i < Results.Length; i++)
            {
                string[] cols = Tools.split(Results[i], "|");
                double val = double.TryParse(cols[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                    ? parsed
                    : double.MaxValue;
                entries.Add((val, cols[0], cols[1]));
            }

            string t = IJ.d2s(elapsed, 1);
            if (t.Length < 4) t = " " + t;
            int threads = Prefs.getThreads();
            string suffix = " THREAD" + (threads > 1 ? "S" : "") + ")>>";
            entries.Add((elapsed, t, "<<THIS MACHINE (" + threads + suffix));
            entries.Sort((a, b) => a.TimeValue.CompareTo(b.TimeValue));

            var rt = new ResultsTable();
            rt.showRowNumbers(true);
            foreach (var entry in entries)
            {
                rt.addRow();
                rt.addValue("Time", entry.TimeText);
                rt.addValue("Computer", entry.Computer);
            }

            lastResults = rt;
            rt.show("Benchmark Results");
            IJ.ShowStatus("!" + IJ.d2s(elapsed, 1) + " seconds to perform " + counter + " operations on a " + size + "x" + size + " 16-bit image");
            return rt;
        }

        public ResultsTable? getLastResults() => lastResults;

        private static int parseSizeArg(string? arg)
        {
            if (string.IsNullOrWhiteSpace(arg))
                return -1;
            int idx = arg.IndexOf("size=", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string rest = arg.Substring(idx + 5).Trim();
                int end = rest.IndexOfAny(new[] { ' ', ',', '\t' });
                if (end > 0) rest = rest.Substring(0, end);
                if (int.TryParse(rest, out int parsed) && parsed > 0)
                    return parsed;
            }
            return -1;
        }

        private void analyzeParticles(ImagePlus imp)
        {
            showProgress("Particle analyzer");
            imp.paste();
            IJ.setAutoThreshold(imp, "Default");
            IJ.run(imp, "Gaussian Blur...", "sigma=10");
            IJ.setAutoThreshold(imp, "Default");
            IJ.run(imp, "Analyze Particles...", "clear overlay composite");

            Overlay? overlay = imp.getOverlay();
            int n = overlay?.size() ?? 0;
            double sumArea = 0;
            double sumMean = 0;
            for (int i = 0; i < n; i++)
            {
                imp.setRoi(overlay!.get(i));
                ImageStatistics stats = imp.getStatistics();
                sumArea += stats.area;
                sumMean += stats.mean;
            }
            imp.resetRoi();

            if (size == 5000 && counter == 1 && n > 0 &&
                (n != 1886 || Math.Abs(sumArea / n - 5843.324496288441) > 1e-6 || Math.Abs(sumMean / n - 32637.72733693335) > 1e-6))
            {
                IJ.log(n + " " + sumArea / n + " " + sumMean / n);
                error("Particle analyzer");
            }
        }

        private void showProgress(string msg)
        {
            counter++;
            msg = msg.Length > 1 ? " (" + msg + ")" : "";
            IJ.ShowStatus("!" + counter + "/" + ops + msg);
            IJ.showProgress(-counter, ops);
        }

        private static void error(string msg)
        {
            IJ.log("Benchmark: " + msg + " error");
        }
    }
}
