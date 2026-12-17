using System;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class HyperStackAndSlicerTests
{
    [TestCase("IJ.createImage HyperStackMaker and NewImage create labeled hyperstacks and RGB ramp/noise")]
    public static void CreateHyperStackAndNewImageRgbRampNoise()
    {
        var hs = IJ.createImage("hs", "8-bit ramp label", 120, 80, 2, 3, 2);
        TestAssert.Equal(12, hs.getStackSize());
        TestAssert.Equal(2, hs.getNChannels());
        TestAssert.Equal(3, hs.getNSlices());
        TestAssert.Equal(2, hs.getNFrames());
        TestAssert.Equal(true, hs.isHyperStack());
        string label1 = hs.getStack().getSliceLabel(1);
        TestAssert.Equal("\"1,1,1\"", label1);
        TestAssert.Equal(true, hs.getOverlay() != null && hs.getOverlay().size() == 12);
        TestAssert.Equal(true, ((TextRoi)hs.getOverlay().get(0)).getText().Contains("c=001, z=001, t=001"));

        var rgbRamp = IJ.createImage("rgbRamp", "RGB ramp", 16, 4, 1);
        int midRgb = rgbRamp.getProcessor().getPixel(8, 1) & 0xffffff;
        TestAssert.Equal(true, midRgb > 0);
        int r = (midRgb >> 16) & 0xff;
        int g = (midRgb >> 8) & 0xff;
        int b = midRgb & 0xff;
        TestAssert.Equal(r, g);
        TestAssert.Equal(g, b);

        var rgbNoise = IJ.createImage("rgbNoise", "RGB noise", 16, 16, 1);
        var stats = rgbNoise.getProcessor().getStats();
        TestAssert.Equal(true, stats.stdDev > 1.0);
    }

    [TestCase("HyperStackConverter converts ZCT stack to CZT hyperstack and back to linear stack")]
    public static void HyperStackConverterShufflesZctToCztAndBack()
    {
        var stack = new ImageStack(4, 4);
        int[] zctValues = { 11, 21, 31, 12, 22, 32 }; // ZCT order for C=2, Z=3, T=1
        for (int i = 0; i < zctValues.Length; i++)
        {
            var bp = new ByteProcessor(4, 4);
            bp.set(zctValues[i]);
            stack.addSlice("s" + (i + 1), bp);
        }
        var imp = new ImagePlus("zct", stack);
        var hs = HyperStackConverter.toHyperStack(imp, 2, 3, 1, "zct", "Grayscale");
        TestAssert.Equal(2, hs.getNChannels());
        TestAssert.Equal(3, hs.getNSlices());
        TestAssert.Equal(1, hs.getNFrames());

        int[] expectedCzt = { 11, 12, 21, 22, 31, 32 };
        for (int i = 0; i < expectedCzt.Length; i++)
            TestAssert.Equal(expectedCzt[i], hs.getStack().getProcessor(i + 1).getPixel(0, 0));

        IJ.run(hs, "Hyperstack to Stack", "");
        TestAssert.Equal(false, hs.isHyperStack());
        TestAssert.Equal(6, hs.getNSlices());
    }

    [TestCase("SubHyperstackMaker and HyperStackReducer slice and reduce hyperstacks")]
    public static void SubHyperstackMakerAndReducerPreserveSelectedPlanes()
    {
        var hs = IJ.createHyperStack("full", 4, 4, 2, 3, 2, 8);
        for (int t = 1; t <= 2; t++)
        {
            for (int z = 1; z <= 3; z++)
            {
                for (int c = 1; c <= 2; c++)
                {
                    int idx = hs.getStackIndex(c, z, t);
                    hs.getStack().getProcessor(idx).set(c * 100 + z * 10 + t);
                }
            }
        }

        var sub = SubHyperstackMaker.makeSubhyperstack(hs, "2", "1-3-2", "1-2");
        TestAssert.Equal(4, sub.getStackSize());
        TestAssert.Equal(1, sub.getNChannels());
        TestAssert.Equal(2, sub.getNSlices());
        TestAssert.Equal(2, sub.getNFrames());
        TestAssert.Equal(211, sub.getStack().getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(231, sub.getStack().getProcessor(2).getPixel(0, 0));
        TestAssert.Equal(212, sub.getStack().getProcessor(3).getPixel(0, 0));
        TestAssert.Equal(232, sub.getStack().getProcessor(4).getPixel(0, 0));

        hs.setPosition(2, 1, 2);
        var reduced = hs.createHyperStack("reduced", 1, 3, 1, 8);
        new HyperStackReducer(hs).reduce(reduced);
        TestAssert.Equal(3, reduced.getStackSize());
        TestAssert.Equal(212, reduced.getStack().getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(222, reduced.getStack().getProcessor(2).getPixel(0, 0));
        TestAssert.Equal(232, reduced.getStack().getProcessor(3).getPixel(0, 0));
    }

    [TestCase("Animator navigates slices and Slicer reslices calibrated 3D volume")]
    public static void AnimatorAndSlicerNavigateAndReslice()
    {
        var stack = new ImageStack(6, 4);
        for (int z = 1; z <= 3; z++)
        {
            var bp = new ByteProcessor(6, 4);
            for (int x = 0; x < 6; x++)
                bp.putPixel(x, 2, z * 20);
            stack.addSlice("z" + z, bp);
        }
        var imp = new ImagePlus("vol", stack);
        imp.getCalibration().pixelWidth = 0.5;
        imp.getCalibration().pixelHeight = 0.5;
        imp.getCalibration().pixelDepth = 0.5;
        imp.getCalibration().setUnit("um");

        IJ.run(imp, "Next Slice [>]", null);
        TestAssert.Equal(2, imp.getCurrentSlice());
        IJ.run(imp, "Set Slice...", "slice=3");
        TestAssert.Equal(3, imp.getCurrentSlice());
        IJ.run(imp, "Previous Slice [<]", null);
        TestAssert.Equal(2, imp.getCurrentSlice());

        bool prevAvoid = Prefs.avoidResliceInterpolation;
        try
        {
            Prefs.avoidResliceInterpolation = true;
            var resliced = new Slicer().reslice(imp);
            TestAssert.Equal(true, resliced != null);
            TestAssert.Equal(6, resliced.getWidth());
            TestAssert.Equal(3, resliced.getHeight());
            TestAssert.Equal(4, resliced.getStackSize());
            // Input row y=2 becomes output slice 3; rows 0..2 correspond to input slices 1..3
            var outSlice = resliced.getStack().getProcessor(3);
            TestAssert.Equal(20, outSlice.getPixel(3, 0));
            TestAssert.Equal(40, outSlice.getPixel(3, 1));
            TestAssert.Equal(60, outSlice.getPixel(3, 2));
        }
        finally
        {
            Prefs.avoidResliceInterpolation = prevAvoid;
        }
    }

    [TestCase("Stack_Statistics records 3D metrics and StackLabeler creates overlay and pixel labels")]
    public static void StackStatisticsAndLabelerProduceExpectedOutput()
    {
        var st = new ImageStack(4, 4);
        var s1 = new ByteProcessor(4, 4); s1.set(10);
        var s2 = new ByteProcessor(4, 4); s2.set(30);
        st.addSlice("1", s1);
        st.addSlice("2", s2);
        var imp = new ImagePlus("statsStack", st);
        imp.getCalibration().pixelWidth = 2.0;
        imp.getCalibration().pixelHeight = 2.0;
        imp.getCalibration().pixelDepth = 3.0;
        imp.getCalibration().setUnit("um");

        Analyzer.resetCounter();
        IJ.run(imp, "Statistics", "");
        ResultsTable rt = Analyzer.getResultsTable();
        int row = rt.size() - 1;
        TestAssert.Equal(32.0, rt.getValue("Voxels", row));
        TestAssert.Equal(true, Math.Abs(rt.getValue("Mean", row) - 20.0) < 1e-4);
        TestAssert.Equal(10.0, rt.getValue("Min", row));
        TestAssert.Equal(30.0, rt.getValue("Max", row));

        var labelStack = new ImageStack(60, 30);
        labelStack.addSlice("a", new ByteProcessor(60, 30));
        labelStack.addSlice("b", new ByteProcessor(60, 30));
        labelStack.addSlice("c", new ByteProcessor(60, 30));
        var labelImp = new ImagePlus("lbl", labelStack);
        IJ.run(labelImp, "Label...", "format=0 starting=10 interval=5 x=2 y=20 font=12 text=ms range=1-3 use");
        Overlay ov = labelImp.getOverlay();
        TestAssert.Equal(true, ov != null);
        TestAssert.Equal(3, ov.size());
        TestAssert.Equal("10 ms", ((TextRoi)ov.get(0)).getText().Trim());
        TestAssert.Equal("15 ms", ((TextRoi)ov.get(1)).getText().Trim());
        TestAssert.Equal("20 ms", ((TextRoi)ov.get(2)).getText().Trim());
    }
}
