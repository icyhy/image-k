using System;
using ImageK.Plugin;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Tests.Plugin;

internal static class Filters3DTests
{
    [TestCase("ArrayUtil computes mean median min max variance and maximum check")]
    public static void ArrayUtilComputesStatistics()
    {
        var odd = new ArrayUtil(new float[] { 9f, 1f, 5f, 3f, 7f });
        TestAssert.True(Math.Abs(odd.getMean() - 5.0) < 1e-6);
        TestAssert.True(Math.Abs(odd.medianSort() - 5.0) < 1e-6);
        TestAssert.Equal(1.0, odd.getMinimum());
        TestAssert.Equal(9.0, odd.getMaximum());
        TestAssert.True(Math.Abs(odd.getVariance() - 10.0) < 1e-6);
        TestAssert.True(odd.isMaximum(9.0));
        TestAssert.True(!odd.isMaximum(8.0));

        var even = new ArrayUtil(new float[] { 10f, 2f, 8f, 4f });
        TestAssert.True(Math.Abs(even.medianSort() - 6.0) < 1e-6);
    }

    [TestCase("Filters3D Median Max Mean Variance and Median 3D via IJ.run")]
    public static void Filters3DOperationsAndCommand()
    {
        var stack = new ImageStack(9, 9);
        for (int z = 0; z < 5; z++)
        {
            var bp = new ByteProcessor(9, 9);
            bp.setValue(20);
            bp.fill();
            if (z == 2)
                bp.set(4, 4, 250);
            stack.addSlice("z" + (z + 1), bp);
        }

        ImageStack med = Filters3D.filter(stack, Filters3D.MEDIAN, 1f, 1f, 1f);
        TestAssert.Equal(20, med.getProcessor(3).get(4, 4));

        ImageStack max = Filters3D.filter(stack, Filters3D.MAX, 1f, 1f, 1f);
        TestAssert.Equal(250, max.getProcessor(2).get(4, 4));
        TestAssert.Equal(250, max.getProcessor(3).get(4, 4));
        TestAssert.Equal(250, max.getProcessor(4).get(4, 4));
        TestAssert.Equal(20, max.getProcessor(1).get(4, 4));

        ImageStack mean = Filters3D.filter(stack, Filters3D.MEAN, 1f, 1f, 1f);
        int centerMean = mean.getProcessor(3).get(4, 4);
        TestAssert.True(centerMean > 20 && centerMean < 250);

        ImageStack variance = Filters3D.filter(stack, Filters3D.VAR, 1f, 1f, 1f);
        TestAssert.Equal(32, variance.getBitDepth());
        TestAssert.True(variance.getProcessor(3).getf(4, 4) > 100f);
        TestAssert.Equal(0f, variance.getProcessor(1).getf(0, 0));

        var imp = new ImagePlus("med3dCmd", stack);
        IJ.run(imp, "Median 3D...", "x=1 y=1 z=1");
        TestAssert.Equal(20, imp.getStack().getProcessor(3).get(4, 4));
    }

    [TestCase("GaussianBlur3D blurs 3D impulse symmetrically across Z slices and conserves voxel sum")]
    public static void GaussianBlur3DSpreadsImpulseAndConservesSum()
    {
        var stack = new ImageStack(11, 11);
        for (int z = 0; z < 7; z++)
        {
            var fp = new FloatProcessor(11, 11);
            if (z == 3)
                fp.setf(5, 5, 1000f);
            stack.addSlice("z" + (z + 1), fp);
        }

        var imp = new ImagePlus("blur3d", stack);
        IJ.run(imp, "Gaussian Blur 3D...", "x=1.0 y=1.0 z=1.0");

        float zCenter = imp.getStack().getProcessor(4).getf(5, 5);
        float zMinus1 = imp.getStack().getProcessor(3).getf(5, 5);
        float zPlus1 = imp.getStack().getProcessor(5).getf(5, 5);
        TestAssert.True(zCenter > zMinus1 && zMinus1 > 0f);
        TestAssert.True(Math.Abs(zMinus1 - zPlus1) < 1e-4f);

        double sum = 0.0;
        for (int s = 1; s <= 7; s++)
        {
            ImageProcessor ip = imp.getStack().getProcessor(s);
            for (int i = 0; i < 121; i++)
                sum += ip.getf(i);
        }
        TestAssert.True(Math.Abs(sum - 1000.0) < 5.0, $"Expected sum ~1000, got {sum}");
    }
}
