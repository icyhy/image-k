using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class FloatHistogramRangeTests
{
    [TestCase("FloatProcessor custom histogram range maps max boundary to last bin")]
    public static void CustomHistogramRangeMapsMaxBoundaryToLastBin()
    {
        var processor = new FloatProcessor(4, 1, new[] { 0f, 2f, 4f, 8f });
        processor.setHistogramSize(4);
        processor.setHistogramRange(0.0, 8.0);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MODE, null);

        TestAssert.Equal(4, stats.Histogram.Length);
        TestAssert.Equal(1, stats.Histogram[0]);
        TestAssert.Equal(1, stats.Histogram[1]);
        TestAssert.Equal(1, stats.Histogram[2]);
        TestAssert.Equal(1, stats.Histogram[3]);
        TestAssert.Equal(4, stats.pixelCount);
        TestAssert.Equal(0.0, stats.histMin);
        TestAssert.Equal(8.0, stats.histMax);
        TestAssert.Equal(2.25, stats.binSize);
    }

    [TestCase("FloatProcessor custom histogram range excludes outside pixels and clamps min max")]
    public static void CustomHistogramRangeExcludesOutsidePixelsAndClampsMinMax()
    {
        var processor = new FloatProcessor(3, 1, new[] { -4f, 2f, 10f });
        processor.setHistogramSize(4);
        processor.setHistogramRange(0.0, 8.0);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MEAN | Measurements.MIN_MAX | Measurements.MODE, null);

        TestAssert.Equal(1, stats.pixelCount);
        TestAssert.Equal(1, stats.Histogram.Sum());
        TestAssert.Equal(0.0, stats.min);
        TestAssert.Equal(8.0, stats.max);
        TestAssert.Equal(2.0, stats.mean);
        TestAssert.Equal(0, stats.Histogram[0]);
        TestAssert.Equal(1, stats.Histogram[1]);
        TestAssert.Equal(0, stats.Histogram[2]);
        TestAssert.Equal(0, stats.Histogram[3]);
    }
}
