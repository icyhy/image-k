using System;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Tests.Measure;

internal static class CurveFitterAndParticleTests
{
    private sealed class RosenbrockFunction : UserFunction
    {
        public double userFunction(double[] p, double dummy)
        {
            double dx = 1.0 - p[0];
            double dy = p[1] - p[0] * p[0];
            return dx * dx + 100.0 * dy * dy;
        }
    }

    private sealed class HarmonicBasisFunction : UserFunction
    {
        public double userFunction(double[] p, double x) => p[0] * Math.Sin(x) + p[1] * Math.Cos(x);
    }

    [TestCase("IJMath.erf is accurate to 1e-12 and Minimizer solves 2D Rosenbrock")]
    public static void ErfAndMinimizerRosenbrock()
    {
        TestAssert.Equal(0.0, IJMath.erf(0.0));
        TestAssert.True(Math.Abs(IJMath.erf(1.0) - 0.84270079294971486934) < 1e-12);
        TestAssert.True(Math.Abs(IJMath.erf(-1.0) + 0.84270079294971486934) < 1e-12);
        TestAssert.Equal(1.0, IJMath.erf(7.0));

        var minimizer = new Minimizer();
        minimizer.setFunction(new RosenbrockFunction(), 2);
        minimizer.setMaxError(1e-10, 1e-12);
        int status = minimizer.minimize(new double[] { -1.2, 1.0 }, new double[] { 0.5, 0.5 });
        double[] sol = minimizer.getParams();
        TestAssert.Equal(Minimizer.SUCCESS, status);
        TestAssert.True(Math.Abs(sol[0] - 1.0) < 1e-4, $"Expected x~1, got {sol[0]}");
        TestAssert.True(Math.Abs(sol[1] - 1.0) < 1e-4, $"Expected y~1, got {sol[1]}");
    }

    [TestCase("CurveFitter fits Straight Line Polynomial Exponential Gaussian Erf and custom UserFunction")]
    public static void CurveFitterFitsBuiltInAndCustomModels()
    {
        double[] xs = new double[15];
        for (int i = 0; i < xs.Length; i++)
            xs[i] = i * 0.5;

        // Straight Line: y = 2.5 + 1.5*x
        double[] yLine = Array.ConvertAll(xs, x => 2.5 + 1.5 * x);
        var cfLine = new CurveFitter(xs, yLine);
        cfLine.doFit(CurveFitter.STRAIGHT_LINE);
        TestAssert.True(Math.Abs(cfLine.getParams()[0] - 2.5) < 1e-6);
        TestAssert.True(Math.Abs(cfLine.getParams()[1] - 1.5) < 1e-6);
        TestAssert.True(cfLine.getFitGoodness() > 0.999999);

        // Poly3: y = 1 - 2x + 0.5x^2 + 0.25x^3
        double[] yPoly3 = Array.ConvertAll(xs, x => 1.0 - 2.0 * x + 0.5 * x * x + 0.25 * x * x * x);
        var cfPoly3 = new CurveFitter(xs, yPoly3);
        cfPoly3.doFit(CurveFitter.POLY3);
        TestAssert.True(cfPoly3.getFitGoodness() > 0.99999);
        TestAssert.True(Math.Abs(cfPoly3.getParams()[3] - 0.25) < 1e-3);

        // Gaussian: y = 2 + (10 - 2) * exp(-(x - 3.5)^2 / (2 * 1.2^2))
        double[] yGauss = Array.ConvertAll(xs, x => 2.0 + 8.0 * Math.Exp(-(x - 3.5) * (x - 3.5) / (2.0 * 1.2 * 1.2)));
        var cfGauss = new CurveFitter(xs, yGauss);
        cfGauss.doFit(CurveFitter.GAUSSIAN);
        TestAssert.True(cfGauss.getFitGoodness() > 0.9999);
        TestAssert.True(Math.Abs(cfGauss.getParams()[0] - 2.0) < 1e-2);
        TestAssert.True(Math.Abs(cfGauss.getParams()[1] - 10.0) < 1e-2);
        TestAssert.True(Math.Abs(cfGauss.getParams()[2] - 3.5) < 1e-2);
        TestAssert.True(Math.Abs(cfGauss.getParams()[3] - 1.2) < 1e-2);

        // Erf: y = 1 + 3 * erf((x - 3.0) / 1.5)
        double[] yErf = Array.ConvertAll(xs, x => 1.0 + 3.0 * IJMath.erf((x - 3.0) / 1.5));
        var cfErf = new CurveFitter(xs, yErf);
        cfErf.doFit(CurveFitter.ERF);
        TestAssert.True(cfErf.getFitGoodness() > 0.9999);

        // Custom UserFunction: y = 3.2*sin(x) - 1.7*cos(x)
        double[] yCustom = Array.ConvertAll(xs, x => 3.2 * Math.Sin(x) - 1.7 * Math.Cos(x));
        var cfCustom = new CurveFitter(xs, yCustom);
        cfCustom.doCustomFit(new HarmonicBasisFunction(), 2, "a*sin(x)+b*cos(x)", new double[] { 1.0, 1.0 }, new double[] { 0.5, 0.5 }, false);
        TestAssert.True(cfCustom.getFitGoodness() > 0.9999);
        TestAssert.True(Math.Abs(cfCustom.getParams()[0] - 3.2) < 1e-3);
        TestAssert.True(Math.Abs(cfCustom.getParams()[1] + 1.7) < 1e-3);
    }

    [TestCase("Calibrator calibrates density via IJ.run and Distribution computes Scott and custom histograms")]
    public static void CalibratorAndDistribution()
    {
        var imp = new ImagePlus("calTest", new ByteProcessor(16, 16));
        IJ.run(imp, "Calibrate...", "function=[Straight Line] unit=OD text1=[10 50 100] text2=[0.2 1.0 2.0]");
        Calibration cal = imp.getCalibration();
        TestAssert.True(cal.calibrated());
        TestAssert.Equal("OD", cal.getValueUnit());
        TestAssert.True(Math.Abs(cal.getCValue(50) - 1.0) < 1e-5);

        IJ.run(imp, "Calibrate...", "function=[Pixel Inverter] unit=[Gray Value]");
        cal = imp.getCalibration();
        TestAssert.True(Math.Abs(cal.getCValue(55) - 200.0) < 1e-5);

        var rt = new ResultsTable();
        for (int i = 0; i < 40; i++)
        {
            rt.incrementCounter();
            rt.addValue("Area", (i % 10) * 5.0 + 1.0);
        }

        int autoBins = 10;
        ImageStatistics autoStats = Distribution.computeDistribution(rt, "Area", true, ref autoBins, 0, 0, out _);
        TestAssert.True(autoStats != null && autoBins >= 2);

        int fixedBins = 5;
        ImageStatistics customStats = Distribution.computeDistribution(rt, "Area", false, ref fixedBins, 0.0, 50.0, out _);
        int[] hist = customStats.Histogram;
        TestAssert.Equal(5, hist.Length);
        int total = 0;
        foreach (int c in hist)
            total += c;
        TestAssert.Equal(40, total);
    }

    [TestCase("ParticleAnalyzer handles edge exclusion hole inclusion Count Masks and IJ.run Overlay")]
    public static void ParticleAnalyzerCountsHolesMasksAndOverlay()
    {
        var bp = new ByteProcessor(64, 64);
        // Particle A touching left border: 5x5 = 25 px at (0..4, 10..14)
        bp.setValue(255);
        bp.fillRect(0, 10, 5, 5);
        // Particle B small noise: 2x1 = 2 px at (20..21, 5)
        bp.fillRect(20, 5, 2, 1);
        // Particle C hollow 10x10 square (15..24, 25..34) with 4x4 interior hole (18..21, 28..31) -> 100 outer, 84 fg
        bp.fillRect(15, 25, 10, 10);
        bp.setValue(0);
        bp.fillRect(18, 28, 4, 4);
        // Particle D solid 6x6 square (42..47, 42..47) -> 36 px
        bp.setValue(255);
        bp.fillRect(42, 42, 6, 6);
        bp.setThreshold(128, 255, ImageProcessor.NO_LUT_UPDATE);

        // 1. Exclude edge, minSize=10, WITHOUT include holes -> Areas 84 and 36, Count Masks labels 1 and 2
        var rtNoHoles = new ResultsTable();
        int optsNoHoles = ParticleAnalyzer.EXCLUDE_EDGE_PARTICLES | ParticleAnalyzer.SHOW_ROI_MASKS;
        var paNoHoles = new ParticleAnalyzer(optsNoHoles, Measurements.AREA, rtNoHoles, 10.0, double.PositiveInfinity, 0.0, 1.0);
        paNoHoles.setHideOutputImage(true);
        var imp1 = new ImagePlus("particles1", bp.duplicate());
        imp1.getProcessor().setThreshold(128, 255, ImageProcessor.NO_LUT_UPDATE);
        TestAssert.True(paNoHoles.analyze(imp1));
        TestAssert.Equal(2, rtNoHoles.size());
        TestAssert.Equal(84.0, rtNoHoles.getValue("Area", 0));
        TestAssert.Equal(36.0, rtNoHoles.getValue("Area", 1));

        ImagePlus countMask = paNoHoles.getOutputImage();
        TestAssert.True(countMask != null && countMask.getBitDepth() == 16);
        TestAssert.Equal(0, countMask!.getProcessor().get(1, 12));   // border particle excluded
        TestAssert.Equal(1, countMask.getProcessor().get(16, 26));  // Particle C ring = label 1
        TestAssert.Equal(0, countMask.getProcessor().get(19, 29));  // Particle C hole = 0
        TestAssert.Equal(2, countMask.getProcessor().get(44, 44));  // Particle D = label 2

        // 2. WITH INCLUDE_HOLES -> Particle C area becomes 100
        var rtWithHoles = new ResultsTable();
        int optsWithHoles = ParticleAnalyzer.EXCLUDE_EDGE_PARTICLES | ParticleAnalyzer.INCLUDE_HOLES;
        var paWithHoles = new ParticleAnalyzer(optsWithHoles, Measurements.AREA, rtWithHoles, 10.0, double.PositiveInfinity, 0.0, 1.0);
        var imp2 = new ImagePlus("particles2", bp.duplicate());
        imp2.getProcessor().setThreshold(128, 255, ImageProcessor.NO_LUT_UPDATE);
        TestAssert.True(paWithHoles.analyze(imp2));
        TestAssert.Equal(2, rtWithHoles.size());
        TestAssert.Equal(100.0, rtWithHoles.getValue("Area", 0));
        TestAssert.Equal(36.0, rtWithHoles.getValue("Area", 1));

        // 3. End-to-end IJ.run macro command creating Overlay outlines
        var imp3 = new ImagePlus("particles3", bp.duplicate());
        imp3.getProcessor().setThreshold(128, 255, ImageProcessor.NO_LUT_UPDATE);
        IJ.run(imp3, "Analyze Particles...", "size=10-Infinity circularity=0.00-1.00 show=Overlay exclude clear");
        TestAssert.True(imp3.getOverlay() != null);
        TestAssert.Equal(2, imp3.getOverlay().size());
    }
}
