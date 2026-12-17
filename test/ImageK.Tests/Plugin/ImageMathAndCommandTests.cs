using System.Reflection;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class ImageMathAndCommandTests
{
    [TestCase("ImageMath executes arithmetic logical reciprocal and NaN background commands via IJ.run")]
    public static void ImageMathRunsWithMacroOptions()
    {
        var bp = new ByteProcessor(2, 2, new byte[] { 10, 20, 30, 200 }, null);
        var imp = new ImagePlus("math8", bp);

        IJ.run(imp, "Add...", "value=15");
        TestAssert.Equal(25, imp.getProcessor().get(0));
        TestAssert.Equal(215, imp.getProcessor().get(3));

        IJ.run(imp, "Subtract...", "value=5");
        TestAssert.Equal(20, imp.getProcessor().get(0));

        IJ.run(imp, "Multiply...", "value=2");
        TestAssert.Equal(40, imp.getProcessor().get(0));

        IJ.run(imp, "Divide...", "value=4");
        TestAssert.Equal(10, imp.getProcessor().get(0));

        IJ.run(imp, "AND...", "value=00001100");
        TestAssert.Equal(8, imp.getProcessor().get(0));

        IJ.run(imp, "OR...", "value=00000011");
        TestAssert.Equal(11, imp.getProcessor().get(0));

        IJ.run(imp, "Min...", "value=15");
        TestAssert.Equal(15, imp.getProcessor().get(0));

        IJ.run(imp, "Max...", "value=12");
        TestAssert.Equal(12, imp.getProcessor().get(3));

        var fp = new FloatProcessor(3, 1, new float[] { 0f, 4f, -2f });
        var fImp = new ImagePlus("math32", fp);
        IJ.run(fImp, "Abs", null);
        TestAssert.Equal(2f, fImp.getProcessor().getf(2));

        IJ.run(fImp, "Square Root", null);
        TestAssert.Equal(2f, fImp.getProcessor().getf(1));

        IJ.run(fImp, "Reciprocal", null);
        TestAssert.True(float.IsNaN(fImp.getProcessor().getf(0)));
        TestAssert.Equal(0.5f, fImp.getProcessor().getf(1));

        var nanFp = new FloatProcessor(3, 1, new float[] { 1f, 5f, 10f });
        nanFp.setThreshold(2.0, 8.0, ImageProcessor.NO_LUT_UPDATE);
        var nanImp = new ImagePlus("nan32", nanFp);
        IJ.run(nanImp, "NaN Background", null);
        TestAssert.True(float.IsNaN(nanImp.getProcessor().getf(0)));
        TestAssert.Equal(5f, nanImp.getProcessor().getf(1));
        TestAssert.True(float.IsNaN(nanImp.getProcessor().getf(2)));
    }

    [TestCase("IJ.run honors stack and slice options on multi-slice stacks without blocking")]
    public static void IJRunHonorsStackOption()
    {
        var stack = new ImageStack(2, 1);
        stack.addSlice("s1", new ByteProcessor(2, 1, new byte[] { 10, 20 }, null));
        stack.addSlice("s2", new ByteProcessor(2, 1, new byte[] { 30, 40 }, null));
        var imp = new ImagePlus("stack-math", stack);
        imp.setSlice(1);

        IJ.run(imp, "Add...", "value=5 slice");
        TestAssert.Equal(15, imp.getStack().getProcessor(1).get(0));
        TestAssert.Equal(30, imp.getStack().getProcessor(2).get(0));

        IJ.run(imp, "Add...", "value=10 stack");
        TestAssert.Equal(25, imp.getStack().getProcessor(1).get(0));
        TestAssert.Equal(40, imp.getStack().getProcessor(2).get(0));
    }

    [TestCase("GaussianBlur reads sigma option via GenericDialog DialogListener")]
    public static void GaussianBlurReadsMacroSigma()
    {
        var fp = new FloatProcessor(5, 5);
        fp.setf(2, 2, 100f);
        var imp = new ImagePlus("blur", fp);

        IJ.run(imp, "Gaussian Blur...", "sigma=1.0");

        var center = imp.getProcessor().getf(2, 2);
        var neighbor = imp.getProcessor().getf(2, 1);
        TestAssert.True(center > 10f && center < 30f, $"Expected blurred center around 15.9, got {center}");
        TestAssert.True(neighbor > 5f && neighbor < center, $"Expected positive neighbor < center, got {neighbor}");
    }

    [TestCase("Prefs and Menus register clean command names and reload idempotently")]
    public static void MenusRegisterExpectedPortedCommands()
    {
        Prefs.load(null);
        Prefs.load(null);
        new Menus(null).addMenuBar();
        new Menus(null).addMenuBar();

        var commands = Menus.getCommands();
        var assembly = typeof(IJ).Assembly;

        string[] expectedWorkingCommands =
        {
            "Image...",
            "Image Sequence...",
            "Text Image... ",
            "LUT... ",
            "Clear Outside",
            "Select All",
            "Select None",
            "Enlarge...",
            "Scale... ",
            "8-bit",
            "16-bit",
            "32-bit",
            "RGB Color",
            "RGB Stack",
            "HSB Stack",
            "HSB (32-bit)",
            "Brightness/Contrast...",
            "Line Width... ",
            "Crop",
            "Duplicate...",
            "Make Montage...",
            "Z Project...",
            "Plot Z-axis Profile",
            "Flip Horizontally",
            "Flip Vertically",
            "Flip Z",
            "Rotate 90 Degrees Right",
            "Rotate 90 Degrees Left",
            "Find Maxima...",
            "Add Noise",
            "Add...",
            "Subtract...",
            "Multiply...",
            "Divide...",
            "Convolve...",
            "Gaussian Blur...",
            "Summarize",
            "Clear Results"
        };

        foreach (var cmd in expectedWorkingCommands)
        {
            TestAssert.True(commands.ContainsKey(cmd), $"Expected Menus.getCommands() to contain '{cmd}'.");
            var target = (string)commands[cmd];
            var className = target.Contains('(') ? target.Substring(0, target.IndexOf('(')) : target;
            var type = assembly.GetType(className);
            TestAssert.True(type != null, $"Command '{cmd}' points to missing type '{className}'.");
        }

        TestAssert.True(commands.ContainsKey("Next Slice [>]"), "Non-alphanumeric bracket '[>]' should stay in command label.");
    }
}
