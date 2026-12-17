using ImageK.Gui;
using ImageK.Plugin;
using ImageK.Process;
using ImageConverter = ImageK.Process.ImageConverter;

namespace ImageK.Tests.Plugin;

internal static class ConverterAndTransformTests
{
    [TestCase("Converter converts single image across 8-bit 16-bit 32-bit RGB and HSB stacks")]
    public static void ConverterHandlesSingleImageTypes()
    {
        var bp = new ByteProcessor(2, 2, new byte[] { 0, 64, 128, 255 }, null);
        var imp = new ImagePlus("conv", bp);

        IJ.run(imp, "16-bit", null);
        TestAssert.Equal(ImagePlus.GRAY16, imp.getType());
        TestAssert.Equal(255, imp.getProcessor().get(3));

        IJ.run(imp, "32-bit", null);
        TestAssert.Equal(ImagePlus.GRAY32, imp.getType());
        TestAssert.Equal(128.0f, imp.getProcessor().getf(2));

        ImageConverter.setDoScaling(false);
        try
        {
            IJ.run(imp, "8-bit", null);
            TestAssert.Equal(ImagePlus.GRAY8, imp.getType());
            TestAssert.Equal(128, imp.getProcessor().get(2));
        }
        finally
        {
            ImageConverter.setDoScaling(true);
        }

        IJ.run(imp, "RGB Color", null);
        TestAssert.Equal(ImagePlus.COLOR_RGB, imp.getType());

        IJ.run(imp, "RGB Stack", null);
        TestAssert.Equal(3, imp.getStackSize());
        TestAssert.True(imp.getStack().isRGB());

        IJ.run(imp, "RGB Color", null);
        TestAssert.Equal(ImagePlus.COLOR_RGB, imp.getType());
        TestAssert.Equal(1, imp.getStackSize());

        IJ.run(imp, "HSB Stack", null);
        TestAssert.Equal(3, imp.getStackSize());
        TestAssert.True(imp.getStack().isHSB());

        IJ.run(imp, "RGB Color", null);
        TestAssert.Equal(ImagePlus.COLOR_RGB, imp.getType());
    }

    [TestCase("StackConverter converts multi-slice stack across 8-bit 16-bit 32-bit and RGB")]
    public static void ConverterHandlesStacks()
    {
        var stack = new ImageStack(2, 2);
        stack.addSlice("s1", new ByteProcessor(2, 2, new byte[] { 10, 20, 30, 40 }, null));
        stack.addSlice("s2", new ByteProcessor(2, 2, new byte[] { 50, 60, 70, 80 }, null));
        var imp = new ImagePlus("stack-conv", stack);

        IJ.run(imp, "16-bit", null);
        TestAssert.Equal(ImagePlus.GRAY16, imp.getType());
        TestAssert.Equal(80, imp.getStack().getProcessor(2).get(3));

        IJ.run(imp, "32-bit", null);
        TestAssert.Equal(ImagePlus.GRAY32, imp.getType());
        TestAssert.Equal(80.0f, imp.getStack().getProcessor(2).getf(3));

        ImageConverter.setDoScaling(false);
        try
        {
            IJ.run(imp, "8-bit", null);
            TestAssert.Equal(ImagePlus.GRAY8, imp.getType());
            TestAssert.Equal(80, imp.getStack().getProcessor(2).get(3));
        }
        finally
        {
            ImageConverter.setDoScaling(true);
        }

        IJ.run(imp, "RGB Color", null);
        TestAssert.Equal(ImagePlus.COLOR_RGB, imp.getType());
        TestAssert.Equal(2, imp.getStackSize());
    }

    [TestCase("Transformer flips and rotates images while updating spatial calibration")]
    public static void TransformerFlipsAndRotates90Degrees()
    {
        var bp = new ByteProcessor(3, 2, new byte[] { 1, 2, 3, 4, 5, 6 }, null);
        var imp = new ImagePlus("xform", bp);
        var cal = imp.getCalibration();
        cal.pixelWidth = 2.0;
        cal.pixelHeight = 5.0;
        cal.setXUnit("mm");
        cal.setYUnit("cm");
        var overlay = new Overlay();
        overlay.add(new Roi(0, 0, 1, 1));
        imp.setOverlay(overlay);

        IJ.run(imp, "Flip Vertically", null);
        TestAssert.Equal(4, imp.getProcessor().get(0, 0));
        TestAssert.Equal(1, imp.getProcessor().get(0, 1));

        IJ.run(imp, "Rotate 90 Degrees Right", null);
        TestAssert.Equal(2, imp.getWidth());
        TestAssert.Equal(3, imp.getHeight());
        TestAssert.Equal(1, imp.getProcessor().get(0, 0));
        TestAssert.Equal(4, imp.getProcessor().get(1, 0));
        TestAssert.Equal(5.0, cal.pixelWidth);
        TestAssert.Equal(2.0, cal.pixelHeight);
        TestAssert.Equal("cm", cal.getXUnit());
        TestAssert.Equal("mm", cal.getYUnit());
        TestAssert.Equal(1, imp.getOverlay().size());

        IJ.run(imp, "Rotate 90 Degrees Left", null);
        TestAssert.Equal(3, imp.getWidth());
        TestAssert.Equal(2, imp.getHeight());
        TestAssert.Equal(4, imp.getProcessor().get(0, 0));
    }

    [TestCase("StackReverser reverses stack slice order and labels via Flip Z")]
    public static void StackReverserFlipsZOrder()
    {
        var stack = new ImageStack(2, 1);
        stack.addSlice("first", new ByteProcessor(2, 1, new byte[] { 11, 12 }, null));
        stack.addSlice("second", new ByteProcessor(2, 1, new byte[] { 21, 22 }, null));
        stack.addSlice("third", new ByteProcessor(2, 1, new byte[] { 31, 32 }, null));
        var imp = new ImagePlus("zflip", stack);

        IJ.run(imp, "Flip Z", null);

        TestAssert.Equal("third", imp.getStack().getSliceLabel(1));
        TestAssert.Equal("first", imp.getStack().getSliceLabel(3));
        TestAssert.Equal(31, imp.getStack().getProcessor(1).get(0));
        TestAssert.Equal(12, imp.getStack().getProcessor(3).get(1));
    }
}
