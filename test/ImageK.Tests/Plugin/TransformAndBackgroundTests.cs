using System;
using ImageK.Gui;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class TransformAndBackgroundTests
{
    [TestCase("Rotator and Translator rotate and shift images overlays and canvas")]
    public static void RotatorAndTranslatorTransformPixelsAndCanvas()
    {
        // 1. Translator shifts pixels and Overlay ROIs
        var bp = new ByteProcessor(5, 5);
        bp.putPixel(1, 1, 200);
        var imp = new ImagePlus("trans", bp);
        var ov = new Overlay();
        ov.add(new Roi(1, 1, 2, 2));
        imp.setOverlay(ov);

        IJ.run(imp, "Translate...", "x=2 y=1 interpolation=None");
        TestAssert.Equal(0, imp.getProcessor().getPixel(1, 1));
        TestAssert.Equal(200, imp.getProcessor().getPixel(3, 2));
        TestAssert.Equal(3, imp.getOverlay().get(0).getBounds().X);
        TestAssert.Equal(2, imp.getOverlay().get(0).getBounds().Y);

        // 2. ShortProcessor 16-bit polymorphic rotate
        var sp = new ShortProcessor(5, 5);
        sp.putPixel(2, 0, 50000);
        var sImp = new ImagePlus("rot16", sp);
        IJ.run(sImp, "Rotate... ", "angle=90 interpolation=None");
        TestAssert.Equal(50000, sImp.getProcessor().getPixel(4, 2));

        // 3. Rotator with Enlarge expands canvas dimensions
        var rectImp = new ImagePlus("rect", new ByteProcessor(10, 6));
        IJ.run(rectImp, "Rotate... ", "angle=45 enlarge");
        TestAssert.True(rectImp.getWidth() > 10 && rectImp.getHeight() > 6,
            "Expected Rotator with enlarge to expand canvas bounding box.");
    }

    [TestCase("CanvasResizer and Binner expand shrink and update spatial calibration")]
    public static void CanvasResizerAndBinnerResizeAndShrink()
    {
        var bp = new ByteProcessor(2, 2, new byte[] { 10, 20, 30, 40 }, null);
        var imp = new ImagePlus("canvas", bp);
        IJ.run(imp, "Canvas Size...", "width=4 height=4 position=Center zero");
        TestAssert.Equal(4, imp.getWidth());
        TestAssert.Equal(4, imp.getHeight());
        TestAssert.Equal(0, imp.getProcessor().getPixel(0, 0));
        TestAssert.Equal(10, imp.getProcessor().getPixel(1, 1));
        TestAssert.Equal(40, imp.getProcessor().getPixel(2, 2));

        // Binner 2x2x2 shrink with spatial calibration scaling
        var stack = new ImageStack(4, 4);
        var s1 = new FloatProcessor(4, 4);
        s1.set(10.0);
        s1.setf(0, 0, 50f);
        var s2 = new FloatProcessor(4, 4);
        s2.set(30.0);
        s2.setf(0, 0, 50f);
        stack.addSlice("z1", s1);
        stack.addSlice("z2", s2);
        var stackImp = new ImagePlus("bin3d", stack);
        stackImp.getCalibration().pixelWidth = 0.5;
        stackImp.getCalibration().pixelHeight = 0.5;
        stackImp.getCalibration().pixelDepth = 1.0;
        stackImp.getCalibration().setUnit("um");

        var binner = new Binner();
        var shrunk = binner.shrink(stackImp, 2, 2, 2, Binner.AVERAGE);
        TestAssert.Equal(2, shrunk.getWidth());
        TestAssert.Equal(2, shrunk.getHeight());
        TestAssert.Equal(1, shrunk.getStackSize());
        TestAssert.Equal(27.5f, shrunk.getProcessor().getf(0, 0));
        TestAssert.Equal(20f, shrunk.getProcessor().getf(1, 1));
        TestAssert.Equal(1.0, shrunk.getCalibration().pixelWidth);
        TestAssert.Equal(2.0, shrunk.getCalibration().pixelDepth);
    }

    [TestCase("BackgroundSubtracter removes smooth background gradient while preserving local peak")]
    public static void BackgroundSubtracterFlattensGradientAndKeepsPeak()
    {
        int w = 21, h = 21;
        var fp = new FloatProcessor(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                fp.setf(x, y, 100f + x * 2f + y * 2f);
        // Add compact bright object at (10,10)
        fp.setf(10, 10, fp.getf(10, 10) + 120f);

        var rollImp = new ImagePlus("roll", fp.duplicate());
        IJ.run(rollImp, "Subtract Background...", "rolling=4");
        float bgAfterRoll = rollImp.getProcessor().getf(3, 3);
        float peakAfterRoll = rollImp.getProcessor().getf(10, 10);
        TestAssert.True(Math.Abs(bgAfterRoll) < 10f, "Expected smooth ramp background to be subtracted near 0.");
        TestAssert.True(peakAfterRoll > 70f, "Expected compact peak to survive rolling ball subtraction.");

        var paraImp = new ImagePlus("para", fp.duplicate());
        IJ.run(paraImp, "Subtract Background...", "rolling=4 sliding disable");
        float bgAfterPara = paraImp.getProcessor().getf(3, 3);
        float peakAfterPara = paraImp.getProcessor().getf(10, 10);
        TestAssert.True(Math.Abs(bgAfterPara) < 10f, "Expected sliding paraboloid to remove ramp background.");
        TestAssert.True(peakAfterPara > 90f, "Expected unsmoothed peak to remain strong after sliding paraboloid.");
    }
}
