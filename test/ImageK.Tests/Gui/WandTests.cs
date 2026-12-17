using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Tests.Gui;

internal static class WandTests
{
    [TestCase("Wand autoOutline traces single byte pixel threshold")]
    public static void WandAutoOutlineTracesSingleBytePixelThreshold()
    {
        var pixels = new byte[9];
        pixels[4] = 255;
        var mask = new ByteProcessor(3, 3, pixels);
        var wand = new Wand(mask);

        wand.autoOutline(1, 1, 255, 255);

        AssertOutline(wand, new[] { 2, 1, 1, 2 }, new[] { 2, 2, 1, 1 });
    }

    private static void AssertOutline(Wand wand, int[] expectedX, int[] expectedY)
    {
        TestAssert.Equal(expectedX.Length, wand.npoints, $"Expected {expectedX.Length} points, got {wand.npoints}.");
        for (int i = 0; i < expectedX.Length; i++)
        {
            TestAssert.Equal(expectedX[i], wand.xpoints[i], $"Expected x[{i}]={expectedX[i]}, got {wand.xpoints[i]}.");
            TestAssert.Equal(expectedY[i], wand.ypoints[i], $"Expected y[{i}]={expectedY[i]}, got {wand.ypoints[i]}.");
        }
    }
}
