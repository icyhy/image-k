using System.Drawing;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class ShortProcessorTests
{
    [TestCase("ShortProcessor treats short pixels as unsigned 16-bit values")]
    public static void ShortProcessorTreatsPixelsAsUnsigned16BitValues()
    {
        var processor = new ShortProcessor(3, 1, new[] { (short)0, unchecked((short)32768), unchecked((short)65535) }, null);

        TestAssert.Equal(0, processor.getPixel(0, 0));
        TestAssert.Equal(32768, processor.get(1, 0));
        TestAssert.Equal(65535, processor.get(2));

        processor.putPixel(0, 0, 70000);
        processor.putPixel(1, 0, -5);
        processor.putPixelValue(2, 0, 1234.6);

        TestAssert.Equal(65535, processor.get(0, 0));
        TestAssert.Equal(0, processor.get(1, 0));
        TestAssert.Equal(1235, processor.get(2, 0));
    }

    [TestCase("ShortProcessor min max follows unsigned values and display range reset")]
    public static void MinMaxFollowsUnsignedValuesAndDisplayRangeReset()
    {
        var processor = new ShortProcessor(2, 2, new[] { (short)30, unchecked((short)65535), (short)12, unchecked((short)40000) }, null);

        TestAssert.Equal(12.0, processor.getMin());
        TestAssert.Equal(65535.0, processor.getMax());

        processor.setMinAndMax(1.6, 65534.6);
        TestAssert.Equal(2.0, processor.getMin());
        TestAssert.Equal(65535.0, processor.getMax());

        processor.resetMinAndMax();
        TestAssert.Equal(12.0, processor.getMin());
        TestAssert.Equal(65535.0, processor.getMax());
    }

    [TestCase("ShortProcessor histogram uses 65536 bins and current rectangle ROI")]
    public static void HistogramUses65536BinsAndCurrentRectangleRoi()
    {
        var pixels = new[]
        {
            (short)1, (short)2, (short)3,
            (short)4, unchecked((short)65535), (short)4,
            (short)7, (short)8, (short)9
        };
        var processor = new ShortProcessor(3, 3, pixels, null);

        processor.setRoi(new Rectangle(1, 1, 2, 2));
        var histogram = processor.getHistogram();

        TestAssert.Equal(65536, histogram.Length);
        TestAssert.Equal(0, histogram[1]);
        TestAssert.Equal(1, histogram[4]);
        TestAssert.Equal(1, histogram[8]);
        TestAssert.Equal(1, histogram[9]);
        TestAssert.Equal(1, histogram[65535]);
    }

    [TestCase("ShortProcessor duplicate and crop copy pixels independently")]
    public static void DuplicateAndCropCopyPixelsIndependently()
    {
        var processor = new ShortProcessor(3, 2, new[]
        {
            (short)10, (short)20, (short)30,
            (short)40, unchecked((short)50000), (short)60
        }, null);

        var duplicate = processor.duplicate();
        duplicate.putPixel(1, 1, 111);

        TestAssert.Equal(50000, processor.get(1, 1));
        TestAssert.Equal(111, duplicate.get(1, 1));

        processor.setRoi(new Rectangle(1, 0, 2, 2));
        var crop = processor.crop();
        crop.putPixel(0, 1, 222);

        TestAssert.Equal(2, crop.getWidth());
        TestAssert.Equal(2, crop.getHeight());
        TestAssert.Equal(20, crop.get(0, 0));
        TestAssert.Equal(30, crop.get(1, 0));
        TestAssert.Equal(50000, processor.get(1, 1));
        TestAssert.Equal(222, crop.get(0, 1));
    }

    [TestCase("ShortProcessor background value is clipped to unsigned 16-bit range")]
    public static void BackgroundValueIsClippedToUnsigned16BitRange()
    {
        var processor = new ShortProcessor(1, 1);

        processor.setBackgroundValue(70000);
        TestAssert.Equal(65535.0, processor.getBackgroundValue());

        processor.setBackgroundValue(-1);
        TestAssert.Equal(0.0, processor.getBackgroundValue());
    }
}
