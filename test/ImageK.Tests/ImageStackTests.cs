using ImageK;

namespace ImageK.Tests;

internal static class ImageStackTests
{
    [TestCase("ImageStack getSliceLabels returns null when first slice label is null")]
    public static void GetSliceLabelsReturnsNullWhenFirstSliceLabelIsNull()
    {
        var stack = new ImageStack(1, 1);

        stack.addSlice(null, new byte[] { 1 });
        stack.addSlice("second", new byte[] { 2 });

        TestAssert.Equal<string[]?>(null, stack.getSliceLabels());
    }
}
