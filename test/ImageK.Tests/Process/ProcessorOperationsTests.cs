using System.Drawing;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class ProcessorOperationsTests
{
    [TestCase("ShortProcessor convolve3x3 sharpen completes without throwing")]
    public static void ShortProcessorSharpenWorks()
    {
        var sp = new ShortProcessor(3, 3);
        for (var i = 0; i < 9; i++)
            sp.set(i, 1000);
        sp.set(1, 1, 2000);

        sp.sharpen();

        TestAssert.True(sp.get(1, 1) > 2000, $"Expected sharpened center > 2000, got {sp.get(1, 1)}.");
    }

    [TestCase("ShortProcessor flipVertical flips full image and sub-ROI")]
    public static void ShortProcessorFlipVerticalHonorsRoi()
    {
        var sp = new ShortProcessor(3, 3);
        for (var y = 0; y < 3; y++)
            for (var x = 0; x < 3; x++)
                sp.set(x, y, y * 10 + x);

        sp.setRoi(1, 0, 2, 3);
        sp.flipVertical();

        TestAssert.Equal(0, sp.get(0, 0));
        TestAssert.Equal(20, sp.get(0, 2));
        TestAssert.Equal(21, sp.get(1, 0));
        TestAssert.Equal(22, sp.get(2, 0));
        TestAssert.Equal(1, sp.get(1, 2));
        TestAssert.Equal(2, sp.get(2, 2));
    }

    [TestCase("ShortProcessor threshold maps pixels to 0 and 255")]
    public static void ShortProcessorThresholdMapsBinaryLevels()
    {
        var sp = new ShortProcessor(4, 1, new short[] { 0, 500, 501, -1 }, null);

        sp.threshold(500);

        TestAssert.Equal(0, sp.get(0));
        TestAssert.Equal(0, sp.get(1));
        TestAssert.Equal(255, sp.get(2));
        TestAssert.Equal(255, sp.get(3));
    }

    [TestCase("ShortProcessor scale enlarges center pixel and noise preserves zero-stddev pixels")]
    public static void ShortProcessorScaleAndNoiseWork()
    {
        var sp = new ShortProcessor(4, 4);
        sp.set(1, 1, 1000);
        sp.set(2, 1, 1000);
        sp.set(1, 2, 1000);
        sp.set(2, 2, 1000);
        sp.setInterpolationMethod(ImageProcessor.NONE);
        sp.scale(2.0, 2.0);
        TestAssert.Equal(1000, sp.get(0, 0));
        TestAssert.Equal(1000, sp.get(3, 3));

        sp.noise(0.0);
        TestAssert.Equal(1000, sp.get(0, 0));
    }

    [TestCase("ShortProcessor and ByteProcessor convolve apply float kernels")]
    public static void ShortAndByteConvolveApplyBoxKernel()
    {
        var kernel = new float[] { 1, 1, 1, 1, 1, 1, 1, 1, 1 };

        var bp = new ByteProcessor(3, 3);
        bp.set(1, 1, 90);
        bp.convolve(kernel, 3, 3);
        TestAssert.Equal(10, bp.get(1, 1));

        var sp = new ShortProcessor(3, 3);
        sp.set(1, 1, 900);
        sp.convolve(kernel, 3, 3);
        TestAssert.Equal(100, sp.get(1, 1));
    }

    [TestCase("ShortBlitter FloatBlitter and ColorBlitter copyBits support arithmetic modes")]
    public static void BlittersCopyAndBlendPixels()
    {
        var spDst = new ShortProcessor(2, 2, new short[] { 100, 200, 300, 400 }, null);
        var spSrc = new ShortProcessor(2, 2, new short[] { 50, 0, 100, 500 }, null);
        spDst.copyBits(spSrc, 0, 0, Blitter.ADD);
        TestAssert.Equal(150, spDst.get(0));
        spDst.copyBits(spSrc, 0, 0, Blitter.DIVIDE);
        TestAssert.Equal(3, spDst.get(0));
        TestAssert.Equal(65535, spDst.get(1));

        var fpDst = new FloatProcessor(2, 1, new float[] { 1.5f, 4.0f });
        var fpSrc = new FloatProcessor(2, 1, new float[] { 2.5f, 1.5f });
        fpDst.copyBits(fpSrc, 0, 0, Blitter.ADD);
        TestAssert.Equal(4.0f, fpDst.getf(0));
        TestAssert.Equal(5.5f, fpDst.getf(1));

        var cpDst = new ColorProcessor(2, 1, new[] { unchecked((int)0xff102030), unchecked((int)0xff405060) });
        var cpSrc = new ColorProcessor(2, 1, new[] { unchecked((int)0xff050607), 0 });
        cpDst.copyBits(cpSrc, 0, 0, Blitter.ADD);
        TestAssert.Equal(unchecked((int)0xff152637), ((int[])cpDst.getPixels())[0]);
        cpDst.copyBits(cpSrc, 0, 0, Blitter.COPY_ZERO_TRANSPARENT);
        TestAssert.Equal(unchecked((int)0xff405060), ((int[])cpDst.getPixels())[1]);
    }

    [TestCase("ColorProcessor HSB Brightness and TypeConverter RGB-to-Float round-trip")]
    public static void ColorProcessorHsbAndRgbToFloatWork()
    {
        var original = new[]
        {
            unchecked((int)0xffff0000),
            unchecked((int)0xff00ff00),
            unchecked((int)0xff0000ff),
            unchecked((int)0xff808080)
        };
        var cp = new ColorProcessor(2, 2, (int[])original.Clone());
        var h = new float[4];
        var s = new float[4];
        var b = new float[4];
        cp.getHSB(h, s, b);

        var cp2 = new ColorProcessor(2, 2);
        cp2.setHSB(h, s, b);
        var roundTripped = (int[])cp2.getPixels();
        for (var i = 0; i < original.Length; i++)
            TestAssert.Equal(original[i], roundTripped[i]);

        var brightness = cp2.getBrightness();
        TestAssert.Equal(1.0f, brightness.getf(0));
        brightness.setf(0, 0.5f);
        cp2.setBrightness(brightness);
        TestAssert.Equal(unchecked((int)0xff800000), ((int[])cp2.getPixels())[0]);

        Prefs.weightedColor = false;
        var fp = (FloatProcessor)cp.convertToFloat();
        TestAssert.True(Math.Abs(fp.getf(0) - 85.0f) < 1e-4f, $"Expected ~85.0, got {fp.getf(0)}");
        TestAssert.True(Math.Abs(fp.getf(3) - 128.0f) < 1e-4f, $"Expected 128.0, got {fp.getf(3)}");
    }

    [TestCase("FloatProcessor bitwise operations dispatch polymorphically as no-ops")]
    public static void FloatProcessorBitwiseOpsAreNoOpsThroughBaseReference()
    {
        ImageProcessor ip = new FloatProcessor(2, 1, new float[] { 3.25f, -2.5f });
        ip.and(0x0f);
        ip.or(0xf0);
        ip.xor(0xff);
        TestAssert.Equal(3.25f, ip.getf(0));
        TestAssert.Equal(-2.5f, ip.getf(1));

        ip.abs();
        TestAssert.Equal(2.5f, ip.getf(1));
    }

    [TestCase("Overlay rotate rotates ROIs around specified center")]
    public static void OverlayRotateTransformsElementCoordinates()
    {
        var overlay = new Overlay();
        overlay.add(new Line(2, 1, 4, 1));

        var rotated = overlay.rotate(90, 2, 2);

        TestAssert.Equal(1, rotated.size());
        var bounds = rotated.get(0).getBounds();
        TestAssert.True(bounds.Height >= 2, $"Expected vertical rotated line, got bounds {bounds}");
    }
}
