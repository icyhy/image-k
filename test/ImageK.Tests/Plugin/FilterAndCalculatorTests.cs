using System;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class FilterAndCalculatorTests
{
    [TestCase("ImageCalculator computes single-image 32-bit and multi-slice stack operations")]
    public static void ImageCalculatorRunsOperations()
    {
        var imp1 = new ImagePlus("a", new ByteProcessor(2, 1, new byte[] { 100, 50 }, null));
        var imp2 = new ImagePlus("b", new ByteProcessor(2, 1, new byte[] { 40, 20 }, null));

        var diff = ImageCalculator.run(imp1, imp2, "difference create");
        TestAssert.Equal(60, diff.getProcessor().get(0));
        TestAssert.Equal(30, diff.getProcessor().get(1));

        var div32 = ImageCalculator.run(imp1, imp2, "divide create 32-bit");
        TestAssert.Equal(ImagePlus.GRAY32, div32.getType());
        TestAssert.True(Math.Abs(div32.getProcessor().getf(0) - 2.5f) < 1e-5f);

        var st1 = new ImageStack(2, 1);
        st1.addSlice("s1", new ShortProcessor(2, 1, new short[] { 10, 20 }, null));
        st1.addSlice("s2", new ShortProcessor(2, 1, new short[] { 30, 40 }, null));
        var sImp1 = new ImagePlus("st1", st1);
        var sImp2 = new ImagePlus("st2", new ShortProcessor(2, 1, new short[] { 5, 10 }, null));
        var sumStack = ImageCalculator.run(sImp1, sImp2, "add create stack");
        TestAssert.Equal(2, sumStack.getStackSize());
        TestAssert.Equal(15, sumStack.getStack().getProcessor(1).get(0));
        TestAssert.Equal(50, sumStack.getStack().getProcessor(2).get(1));
    }

    [TestCase("ContrastEnhancer stretches display range normalizes and equalizes")]
    public static void ContrastEnhancerNormalizeAndEqualize()
    {
        var bp = new ByteProcessor(4, 1, new byte[] { 50, 100, 150, 200 }, null);
        var imp = new ImagePlus("ce", bp);
        IJ.run(imp, "Enhance Contrast...", "saturated=0 normalize");
        TestAssert.Equal(0, imp.getProcessor().get(0));
        TestAssert.Equal(255, imp.getProcessor().get(3));

        var sp = new ShortProcessor(4, 1, new short[] { 0, 200, 400, unchecked((short)65535) }, null);
        var ce = new ContrastEnhancer();
        ce.Equalize(sp);
        TestAssert.Equal(0, sp.get(0));
        TestAssert.Equal(65535, sp.get(3));
        TestAssert.True(sp.get(1) > 10000 && sp.get(2) > sp.get(1));
    }

    [TestCase("Binary FloodFiller and BinaryProcessor execute outline fill holes open close and skeletonize")]
    public static void BinaryOperationsFillHolesOutlineAndSkeletonize()
    {
        bool savedBlackBg = Prefs.blackBackground;
        try
        {
            Prefs.blackBackground = true;
            // 5x5 binary ring of 255 with interior hole (2,2)=0
            byte[] ring =
            {
                0,   0,   0,   0,   0,
                0, 255, 255, 255,   0,
                0, 255,   0, 255,   0,
                0, 255, 255, 255,   0,
                0,   0,   0,   0,   0
            };
            var imp = new ImagePlus("bin", new ByteProcessor(5, 5, ring, null));
            IJ.run(imp, "Fill Holes", null);
            TestAssert.Equal(255, imp.getProcessor().getPixel(2, 2));
            TestAssert.Equal(0, imp.getProcessor().getPixel(0, 0));

            IJ.run(imp, "Outline", null);
            TestAssert.Equal(0, imp.getProcessor().getPixel(2, 2), "Interior of solid 3x3 square should become 0 after Outline.");
            TestAssert.Equal(255, imp.getProcessor().getPixel(1, 1), "Border of 3x3 square should remain 255 after Outline.");

            byte[] bar =
            {
                0,   0,   0,   0,   0,   0,   0,
                0, 255, 255, 255, 255, 255,   0,
                0, 255, 255, 255, 255, 255,   0,
                0, 255, 255, 255, 255, 255,   0,
                0,   0,   0,   0,   0,   0,   0
            };
            var skelImp = new ImagePlus("skel", new ByteProcessor(7, 5, bar, null));
            IJ.run(skelImp, "Skeletonize", null);
            TestAssert.Equal(255, skelImp.getProcessor().getPixel(3, 2));
            TestAssert.Equal(0, skelImp.getProcessor().getPixel(3, 1));
            TestAssert.Equal(0, skelImp.getProcessor().getPixel(3, 3));
        }
        finally
        {
            Prefs.blackBackground = savedBlackBg;
        }
    }

    [TestCase("RankFilters UnsharpMask Shadows and SaltAndPepper process images via IJ.run")]
    public static void RankFiltersUnsharpMaskShadowsAndSaltPepper()
    {
        // Despeckle (3x3 median) removes single-pixel impulse at (2,2)
        var bp = new ByteProcessor(5, 5);
        bp.set(10);
        bp.putPixel(2, 2, 250);
        var imp = new ImagePlus("impulse", bp);
        IJ.run(imp, "Despeckle", null);
        TestAssert.Equal(10, imp.getProcessor().getPixel(2, 2));

        // Remove NaNs replaces NaN center with neighborhood median
        var fp = new FloatProcessor(3, 3, new float[]
        {
            2f, 4f, 4f,
            6f, float.NaN, 6f,
            8f, 8f, 10f
        });
        var nanImp = new ImagePlus("nan", fp);
        IJ.run(nanImp, "Remove NaNs...", "radius=1");
        TestAssert.True(!float.IsNaN(nanImp.getProcessor().getf(1, 1)));
        TestAssert.Equal(6f, nanImp.getProcessor().getf(1, 1));

        // Mean filter on uniform + impulse
        var meanFp = new FloatProcessor(3, 3);
        meanFp.setf(1, 1, 90f);
        var rf = new RankFilters();
        rf.rank(meanFp, 1.0, RankFilters.MAX);
        TestAssert.Equal(90f, meanFp.getf(0, 0));

        // Unsharp Mask boosts center peak above original
        var usFp = new FloatProcessor(5, 5);
        usFp.set(10.0);
        usFp.setf(2, 2, 50f);
        var usImp = new ImagePlus("us", usFp);
        IJ.run(usImp, "Unsharp Mask...", "radius=1 mask=0.5");
        TestAssert.True(usImp.getProcessor().getf(2, 2) > 50f);

        // Shadows North & Salt and Pepper
        var shImp = new ImagePlus("sh", new ByteProcessor(5, 5));
        shImp.getProcessor().set(100);
        shImp.getProcessor().putPixel(2, 2, 200);
        IJ.run(shImp, "North", null);
        TestAssert.True(shImp.getProcessor().getPixel(2, 1) != shImp.getProcessor().getPixel(2, 3));

        var spImp = new ImagePlus("sp", new ByteProcessor(10, 10));
        spImp.getProcessor().set(128);
        IJ.run(spImp, "Salt and Pepper", null);
        var hist = spImp.getProcessor().getHistogram();
        TestAssert.True(hist[0] > 0 && hist[255] > 0, "Salt and Pepper should introduce 0 and 255 pixels.");
    }
}
