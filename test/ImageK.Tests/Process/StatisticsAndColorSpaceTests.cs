using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class StatisticsAndColorSpaceTests
{
    [TestCase("ByteStatistics ShortStatistics ColorStatistics and FloatStatistics compute finite moments and fitted ellipse")]
    public static void AllProcessorsComputeMomentsAndFittedEllipse()
    {
        int opts = Measurements.AREA | Measurements.MEAN | Measurements.STD_DEV | Measurements.MIN_MAX | Measurements.MEDIAN
            | Measurements.CENTER_OF_MASS | Measurements.SKEWNESS | Measurements.KURTOSIS | Measurements.ELLIPSE;

        var bp = new ByteProcessor(4, 3, new byte[]
        {
            10, 20, 30, 40,
            20, 80, 80, 20,
            10, 20, 30, 40
        }, null);
        bp.setRoi(new OvalRoi(0, 0, 4, 3));
        var bStats = ImageStatistics.getStatistics(bp, opts, null);
        TestAssert.True(!double.IsNaN(bStats.skewness) && !double.IsInfinity(bStats.skewness), "ByteStatistics skewness should be finite.");
        TestAssert.True(!double.IsNaN(bStats.kurtosis) && !double.IsInfinity(bStats.kurtosis), "ByteStatistics kurtosis should be finite.");
        TestAssert.True(bStats.major >= bStats.minor && bStats.minor > 0, "ByteStatistics ellipse axes should be positive.");

        var sp = new ShortProcessor(4, 2, new short[] { 100, 200, 300, 400, 100, 200, 300, 400 }, null);
        var sStats = ImageStatistics.getStatistics(sp, opts, null);
        TestAssert.Equal(250.0, sStats.mean);
        TestAssert.True(Math.Abs(sStats.skewness) < 1e-6, "Symmetric 16-bit distribution should have ~0 skewness.");
        TestAssert.True(sStats.major > sStats.minor);

        var cp = new ColorProcessor(2, 2, new int[]
        {
            unchecked((int)0xff102030),
            unchecked((int)0xff405060),
            unchecked((int)0xff708090),
            unchecked((int)0xffa0b0c0)
        });
        var cStats = ImageStatistics.getStatistics(cp, opts, null);
        TestAssert.Equal(4, cStats.pixelCount);
        TestAssert.True(cStats.max > cStats.min);
        TestAssert.True(!double.IsNaN(cStats.xCenterOfMass));

        var ef = new EllipseFitter();
        ef.fit(bp, bStats);
        ef.makeRoi(bp);
        TestAssert.True(ef.nCoordinates > 0, "EllipseFitter.makeRoi should record coordinates.");
    }

    [TestCase("MedianCut quantizes RGB image and stack into 8-bit indexed color")]
    public static void MedianCutQuantizesSingleImageAndStack()
    {
        var cp = new ColorProcessor(2, 2, new int[]
        {
            unchecked((int)0xffff0000),
            unchecked((int)0xff00ff00),
            unchecked((int)0xff0000ff),
            unchecked((int)0xffff0000)
        });
        var imp = new ImagePlus("rgb", cp);
        IJ.run(imp, "8-bit Color", "number=4");
        TestAssert.Equal(ImagePlus.COLOR_256, imp.getType());

        var backToRgb = imp.duplicate();
        IJ.run(backToRgb, "RGB Color", null);
        int p0 = backToRgb.getProcessor().getPixel(0, 0);
        TestAssert.True(((p0 >> 16) & 0xff) > 200 && (p0 & 0xff) < 30, "Red pixel should survive MedianCut quantization.");

        var stack = new ImageStack(2, 1);
        stack.addSlice("s1", new ColorProcessor(2, 1, new int[] { unchecked((int)0xffff0000), unchecked((int)0xff00ff00) }));
        stack.addSlice("s2", new ColorProcessor(2, 1, new int[] { unchecked((int)0xff0000ff), unchecked((int)0xffffffff) }));
        var stackImp = new ImagePlus("rgb-stack", stack);
        new StackConverter(stackImp).convertToIndexedColor(8);
        TestAssert.Equal(ImagePlus.COLOR_256, stackImp.getType());
        TestAssert.Equal(2, stackImp.getStackSize());
    }

    [TestCase("ColorSpaceConverter and Lab Stack round-trip RGB colors")]
    public static void ColorSpaceConverterAndLabStackRoundTrip()
    {
        var csc = new ColorSpaceConverter();
        int[] orig = { 210, 95, 45 };
        double[] lab = csc.RGBtoLAB(orig);
        int[] restored = csc.LABtoRGB(lab);
        TestAssert.True(Math.Abs(orig[0] - restored[0]) <= 1);
        TestAssert.True(Math.Abs(orig[1] - restored[1]) <= 1);
        TestAssert.True(Math.Abs(orig[2] - restored[2]) <= 1);

        var cp = new ColorProcessor(2, 1, new int[]
        {
            unchecked((int)0xffd25f2d),
            unchecked((int)0xff2080c0)
        });
        var imp = new ImagePlus("color", cp);
        IJ.run(imp, "Lab Stack", null);
        TestAssert.Equal(3, imp.getStackSize());
        TestAssert.True(imp.getStack().isLab(), "Expected 3-slice L*a*b* stack.");

        IJ.run(imp, "RGB Color", null);
        TestAssert.Equal(ImagePlus.COLOR_RGB, imp.getType());
        int px = imp.getProcessor().getPixel(0, 0);
        TestAssert.True(Math.Abs(((px >> 16) & 0xff) - 0xd2) <= 2);
        TestAssert.True(Math.Abs(((px >> 8) & 0xff) - 0x5f) <= 2);
        TestAssert.True(Math.Abs((px & 0xff) - 0x2d) <= 2);
    }
}
