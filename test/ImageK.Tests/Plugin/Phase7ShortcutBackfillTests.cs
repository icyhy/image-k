using System;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class Phase7ShortcutBackfillTests
{
    [TestCase("ImageMath Macro evaluator computes pixel expressions and preserves batch mode")]
    public static void ImageMathMacroEvaluatorComputesAndClamps()
    {
        bool prevBatch = Interpreter.isBatchMode();
        try
        {
            var bp = new ByteProcessor(3, 1, new byte[] { 10, 50, 200 }, null);
            ImageMath.applyMacro(bp, "v=v*2+x", false);
            TestAssert.Equal(20, bp.get(0));
            TestAssert.Equal(101, bp.get(1));
            TestAssert.Equal(255, bp.get(2));
            TestAssert.Equal(prevBatch, Interpreter.isBatchMode());

            var fp = new FloatProcessor(2, 1, new float[] { 1f, 2f });
            ImageMath.applyMacro(fp, "v*3", false);
            TestAssert.Equal(3f, fp.getf(0));
            TestAssert.Equal(6f, fp.getf(1));

            var bpFlip = new ByteProcessor(3, 1, new byte[] { 10, 20, 30 }, null);
            ImageMath.applyMacro(bpFlip, "v=getPixel(w-1-x, y)", false);
            TestAssert.Equal(30, bpFlip.get(0));
            TestAssert.Equal(20, bpFlip.get(1));
            TestAssert.Equal(10, bpFlip.get(2));

            var bpRunner = new ByteProcessor(2, 1, new byte[] { 5, 15 }, null);
            var imp = new ImagePlus("math-macro", bpRunner);
            WindowManager.setTempCurrentImage(imp);
            Macro.setOptions("code=v=v+10");
            var mathFilter = new ImageMath();
            new PlugInFilterRunner(mathFilter, "Macro...", "macro");
            TestAssert.Equal(15, bpRunner.get(0));
            TestAssert.Equal(25, bpRunner.get(1));
            TestAssert.Equal(prevBatch, Interpreter.isBatchMode());
        }
        finally
        {
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
            Interpreter.setBatchMode(prevBatch);
        }
    }

    [TestCase("CurveFitter doCustomFit evaluates macro equations and handles invalid formulas")]
    public static void CurveFitterDoCustomFitEvaluatesMacroEquations()
    {
        bool prevBatch = Interpreter.isBatchMode();
        try
        {
            double[] x = { 0, 1, 2, 3, 4 };
            double[] y = { 2.5, 5.5, 8.5, 11.5, 14.5 };
            var cf = new CurveFitter(x, y);
            int nParams = cf.doCustomFit("y = a + b*x", new[] { 1.0, 1.0 }, false);
            TestAssert.Equal(2, nParams);
            TestAssert.True(cf.getRSquared() > 0.9999, $"Expected R^2 > 0.9999, got {cf.getRSquared()}");
            double[] p = cf.getParams();
            TestAssert.True(Math.Abs(p[0] - 2.5) < 1e-3, $"Expected a~2.5, got {p[0]}");
            TestAssert.True(Math.Abs(p[1] - 3.0) < 1e-3, $"Expected b~3.0, got {p[1]}");

            double[] yQuad = { 1.0, 3.0, 9.0, 19.0, 33.0 };
            var cfQuad = new CurveFitter(x, yQuad);
            int nQuad = cfQuad.doCustomFit("y = a + b*x*x", new[] { 0.5, 1.5 }, false);
            TestAssert.Equal(2, nQuad);
            TestAssert.True(cfQuad.getRSquared() > 0.9999, $"Expected quad R^2 > 0.9999, got {cfQuad.getRSquared()}");
            double[] pQuad = cfQuad.getParams();
            TestAssert.True(Math.Abs(pQuad[0] - 1.0) < 1e-3, $"Expected quad a~1.0, got {pQuad[0]}");
            TestAssert.True(Math.Abs(pQuad[1] - 2.0) < 1e-3, $"Expected quad b~2.0, got {pQuad[1]}");

            TestAssert.Equal(0, cf.doCustomFit("z = 1", null, false));
            TestAssert.Equal(prevBatch, Interpreter.isBatchMode());
        }
        finally
        {
            Interpreter.setBatchMode(prevBatch);
        }
    }

    [TestCase("CompositeImage preservation StackConverter RGB hyperstack and composite advisory work end to end")]
    public static void CompositeImageAndStackConverterAndAdvisory()
    {
        var stack1 = new ImageStack(6, 6);
        for (int i = 1; i <= 4; i++)
        {
            var bp = new ByteProcessor(6, 6);
            bp.set(i * 20);
            stack1.addSlice("s" + i, bp);
        }
        var hsBase = new ImagePlus("hs-base", stack1);
        var cImp1 = HyperStackConverter.toHyperStack(hsBase, 2, 2, 1, "composite");
        TestAssert.True(cImp1 is CompositeImage, "HyperStackConverter should return CompositeImage for c>1");
        TestAssert.Equal(IJ.COMPOSITE, ((CompositeImage)cImp1).getMode());

        var stack2 = new ImageStack(6, 6);
        for (int i = 1; i <= 4; i++)
        {
            var bp = new ByteProcessor(6, 6);
            bp.set(i * 10);
            stack2.addSlice("t" + i, bp);
        }
        var cImp2 = (CompositeImage)HyperStackConverter.toHyperStack(new ImagePlus("hs-base2", stack2), 2, 2, 1, "composite");
        var merged = new Concatenator().concatenateHyperstacks(new[] { cImp1, cImp2 }, "merged", true);
        TestAssert.True(merged is CompositeImage, "Concatenator should preserve CompositeImage");
        TestAssert.Equal(IJ.COMPOSITE, ((CompositeImage)merged).getMode());
        TestAssert.Equal(4, merged.getNSlices());

        cImp1.setRoi(new Line(0, 2, 5, 2));
        ImageProcessor straightIp = new Straightener().straighten(cImp1, cImp1.getRoi(), 3);
        TestAssert.True(straightIp is ColorProcessor, "Straightener on COMPOSITE image should produce ColorProcessor");
        TestAssert.Equal(3, straightIp.getHeight());

        TestAssert.True(GUI.showCompositeAdvisory(new ImagePlus("single", new ByteProcessor(4, 4)), "FFT"));
        Macro.setOptions(" ");
        try
        {
            TestAssert.True(GUI.showCompositeAdvisory(cImp1, "FFT"));
        }
        finally
        {
            Macro.setOptions(null);
        }

        var rgbStack = new ImageStack(4, 4);
        rgbStack.addSlice("r1", new ColorProcessor(4, 4));
        rgbStack.addSlice("r2", new ColorProcessor(4, 4));
        var rgbImp = new ImagePlus("rgb-stack", rgbStack);
        new StackConverter(rgbImp).convertToRGBHyperstack();
    }

    [TestCase("Analyzer getUMeans and drawLabels restore Calibrator integration")]
    public static void AnalyzerUMeansAndDrawLabels()
    {
        var rt = Analyzer.getResultsTable();
        rt.reset();
        try
        {
            var bp1 = new ByteProcessor(2, 2, new byte[] { 10, 10, 10, 10 }, null);
            var bp2 = new ByteProcessor(2, 2, new byte[] { 50, 50, 50, 50 }, null);
            new Analyzer(new ImagePlus("m1", bp1), Measurements.MEAN, rt).measure();
            new Analyzer(new ImagePlus("m2", bp2), Measurements.MEAN, rt).measure();

            float[] umeans = Analyzer.getUMeans();
            TestAssert.Equal(2, Analyzer.getCounter());
            TestAssert.True(umeans != null && umeans.Length >= 2);
            TestAssert.Equal(10f, umeans![0]);
            TestAssert.Equal(50f, umeans[1]);

            Analyzer.drawLabels(false);
            Analyzer.drawLabels(true);
        }
        finally
        {
            rt.reset();
        }
    }

    [TestCase("GenericDialog addSlider preserves macro option keys and clamps extreme ranges")]
    public static void GenericDialogAddSliderMacroRoundTripAndBounds()
    {
        try
        {
            Macro.setOptions("angle=45 threshold=120");
            var gd = new GenericDialog("SliderTest");
            gd.addSlider("Angle:", -90, 90, 15, 0.1);
            gd.addSlider("Threshold:", 0, 1e9, 50);
            gd.showDialog();
            TestAssert.Equal(45.0, gd.getNextNumber());
            TestAssert.Equal(120.0, gd.getNextNumber());
        }
        finally
        {
            Macro.setOptions(null);
        }
    }
}
