using ImageK.Plugin;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class StackToolsTests
{
    [TestCase("StackEditor adds and deletes slices via IJ.run")]
    public static void StackEditorAddsAndDeletesSlices()
    {
        var imp = new ImagePlus("single", new ByteProcessor(4, 3));
        imp.getProcessor().putPixel(0, 0, 77);
        IJ.run(imp, "Add Slice", null);
        TestAssert.Equal(2, imp.getStackSize());
        TestAssert.Equal(2, imp.getCurrentSlice());
        imp.getProcessor().putPixel(0, 0, 88);

        IJ.run(imp, "Delete Slice", null);
        TestAssert.Equal(1, imp.getStackSize());
        TestAssert.Equal(77, imp.getProcessor().getPixel(0, 0));
    }

    [TestCase("ImagesToStack SubstackMaker Concatenator StackCombiner and StackReducer manipulate stacks")]
    public static void StackPluginsBuildSliceConcatenateCombineAndReduceStacks()
    {
        // 1. ImagesToStack combines 2D images of different sizes (centered)
        var i1 = new ImagePlus("sliceA", new ByteProcessor(2, 2, new byte[] { 10, 20, 30, 40 }, null));
        var i2 = new ImagePlus("sliceB", new ByteProcessor(4, 4));
        i2.getProcessor().set(90);
        var built = ImagesToStack.run(new[] { i1, i2 });
        TestAssert.Equal(2, built.getStackSize());
        TestAssert.Equal(4, built.getWidth());
        TestAssert.Equal("sliceA", built.getStack().getSliceLabel(1));
        TestAssert.Equal(10, built.getStack().getProcessor(1).getPixel(1, 1));
        TestAssert.Equal(90, built.getStack().getProcessor(2).getPixel(0, 0));

        // 2. Concatenator joins two stacks
        var stA = new ImageStack(2, 2);
        stA.addSlice("a1", new ByteProcessor(2, 2));
        stA.addSlice("a2", new ByteProcessor(2, 2));
        var stB = new ImageStack(2, 2);
        var bpB1 = new ByteProcessor(2, 2); bpB1.set(55);
        var bpB2 = new ByteProcessor(2, 2); bpB2.set(66);
        var bpB3 = new ByteProcessor(2, 2); bpB3.set(77);
        stB.addSlice("b1", bpB1);
        stB.addSlice("b2", bpB2);
        stB.addSlice("b3", bpB3);
        var joined = new Concatenator().concatenate(new ImagePlus("A", stA), new ImagePlus("B", stB), true);
        TestAssert.Equal(5, joined.getStackSize());
        TestAssert.Equal(66, joined.getStack().getProcessor(4).getPixel(0, 0));

        // 3. SubstackMaker extracts range with step ("2-5-2" -> slices 2 and 4) and list ("1,5")
        var subRange = SubstackMaker.run(joined, "2-5-2");
        TestAssert.Equal(2, subRange.getStackSize());
        TestAssert.Equal(0, subRange.getStack().getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(66, subRange.getStack().getProcessor(2).getPixel(0, 0));

        var subList = SubstackMaker.run(joined, "3,5");
        TestAssert.Equal(2, subList.getStackSize());
        TestAssert.Equal(55, subList.getStack().getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(77, subList.getStack().getProcessor(2).getPixel(0, 0));

        // 4. StackCombiner combines horizontally and vertically
        var combiner = new StackCombiner();
        var horiz = combiner.combineHorizontally(stA.duplicate(), stB.duplicate());
        TestAssert.Equal(4, horiz.getWidth());
        TestAssert.Equal(2, horiz.getHeight());
        TestAssert.Equal(3, horiz.getSize());
        TestAssert.Equal(55, horiz.getProcessor(1).getPixel(2, 0));

        var vert = combiner.combineVertically(stA.duplicate(), stB.duplicate());
        TestAssert.Equal(2, vert.getWidth());
        TestAssert.Equal(4, vert.getHeight());
        TestAssert.Equal(77, vert.getProcessor(3).getPixel(0, 2));

        // 5. StackReducer reduces stack slices and updates calibration pixelDepth
        joined.getCalibration().pixelDepth = 1.5;
        joined.getCalibration().setUnit("um");
        new StackReducer().reduceStack(joined, 2);
        TestAssert.Equal(3, joined.getStackSize()); // slices 1, 3, 5
        TestAssert.Equal(55, joined.getStack().getProcessor(2).getPixel(0, 0));
        TestAssert.Equal(77, joined.getStack().getProcessor(3).getPixel(0, 0));
        TestAssert.Equal(3.0, joined.getCalibration().pixelDepth);
    }
}
