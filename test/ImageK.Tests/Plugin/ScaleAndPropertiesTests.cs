using System;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class ScaleAndPropertiesTests
{
    [TestCase("ScaleDialog sets and clears spatial calibration via IJ.run")]
    public static void ScaleDialogSetsAndRemovesCalibration()
    {
        var imp = new ImagePlus("scaleTest", new ByteProcessor(32, 32));
        IJ.run(imp, "Set Scale...", "distance=100 known=25 pixel=2 unit=um");
        Calibration cal = imp.getCalibration();
        TestAssert.Equal(true, Math.Abs(cal.pixelWidth - 0.25) < 1e-6);
        TestAssert.Equal(true, Math.Abs(cal.pixelHeight - 0.50) < 1e-6);
        TestAssert.Equal(IJ.micronSymbol + "m", cal.getUnit());

        IJ.run(imp, "Set Scale...", "distance=0 known=0 pixel=1 unit=pixel");
        cal = imp.getCalibration();
        TestAssert.Equal(1.0, cal.pixelWidth);
        TestAssert.Equal(1.0, cal.pixelHeight);
        TestAssert.Equal("pixel", cal.getUnit());
    }

    [TestCase("ImageProperties updates hyperstack dimensions voxel spacing frame interval and origin")]
    public static void ImagePropertiesUpdatesDimensionsAndCalibration()
    {
        var stack = new ImageStack(16, 16);
        for (int i = 1; i <= 6; i++)
            stack.addSlice("s" + i, new ByteProcessor(16, 16));
        var imp = new ImagePlus("propTest", stack);

        IJ.run(imp, "Properties...", "channels=2 slices=3 frames=1 unit=um pixel_width=0.5 pixel_height=0.5 voxel_depth=1.5 frame=[2.5 sec] origin=10,20,5 invert");
        TestAssert.Equal(2, imp.getNChannels());
        TestAssert.Equal(3, imp.getNSlices());
        TestAssert.Equal(1, imp.getNFrames());
        TestAssert.Equal(true, imp.isHyperStack());

        Calibration cal = imp.getCalibration();
        TestAssert.Equal(IJ.micronSymbol + "m", cal.getUnit());
        TestAssert.Equal(0.5, cal.pixelWidth);
        TestAssert.Equal(0.5, cal.pixelHeight);
        TestAssert.Equal(1.5, cal.pixelDepth);
        TestAssert.Equal(2.5, cal.frameInterval);
        TestAssert.Equal("sec", cal.getTimeUnit());
        TestAssert.Equal(10.0, cal.xOrigin);
        TestAssert.Equal(20.0, cal.yOrigin);
        TestAssert.Equal(5.0, cal.zOrigin);
        TestAssert.Equal(true, cal.getInvertY());
    }
}
