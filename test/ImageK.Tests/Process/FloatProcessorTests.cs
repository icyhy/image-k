using ImageK.Process;
using ImageK.Measure;

namespace ImageK.Tests.Process;

internal static class FloatProcessorTests
{
    [TestCase("FloatProcessor min and max ignore NaN pixels")]
    public static void MinAndMaxIgnoreNaNPixels()
    {
        var processor = new FloatProcessor(4, 1, new[] { float.NaN, 3f, -2f, float.NaN });

        TestAssert.Equal(-2.0, processor.getMin());
        TestAssert.Equal(3.0, processor.getMax());
    }

    [TestCase("FloatProcessor all-NaN min and max stay NaN")]
    public static void AllNaNMinAndMaxStayNaN()
    {
        var processor = new FloatProcessor(2, 1, new[] { float.NaN, float.NaN });

        TestAssert.True(double.IsNaN(processor.getMin()));
        TestAssert.True(double.IsNaN(processor.getMax()));
    }

    [TestCase("FloatProcessor reads and writes float pixel values")]
    public static void ReadsAndWritesFloatPixelValues()
    {
        var processor = new FloatProcessor(2, 2);

        processor.putPixelValue(1, 0, 2.5);
        processor.setf(0, 1, -3.25f);
        processor.setf(3, 9.5f);

        TestAssert.Equal(2.5f, processor.getPixelValue(1, 0));
        TestAssert.Equal(-3.25f, processor.getf(0, 1));
        TestAssert.Equal(9.5f, processor.getf(3));
        TestAssert.True(float.IsNaN(processor.getPixelValue(-1, 0)));
        TestAssert.True(float.IsNaN(processor.getPixelValue(2, 0)));
    }

    [TestCase("FloatProcessor create8BitImage handles flat and NaN ranges")]
    public static void Create8BitImageHandlesFlatAndNaNRanges()
    {
        var flat = new FloatProcessor(3, 1, new[] { 5f, 5f, 5f });
        var allNaN = new FloatProcessor(2, 1, new[] { float.NaN, float.NaN });

        TestBytesEqual(new byte[] { 0, 0, 0 }, flat.create8BitImage());
        TestBytesEqual(new byte[] { 0, 0 }, allNaN.create8BitImage());
    }

    [TestCase("FloatProcessor statistics summarize simple finite pixels")]
    public static void StatisticsSummarizeSimpleFinitePixels()
    {
        var processor = new FloatProcessor(4, 1, new[] { 1f, 2f, 3f, 4f });

        var stats = processor.getStats();

        TestAssert.Equal(4, stats.pixelCount);
        TestAssert.Equal(4.0, stats.area);
        TestAssert.Equal(1.0, stats.min);
        TestAssert.Equal(4.0, stats.max);
        TestAssert.Equal(2.5, stats.mean);
        TestAssert.Equal(256, stats.Histogram.Length);
        TestAssert.Equal(4, stats.Histogram.Sum());
    }

    [TestCase("FloatProcessor histogram maps finite pixels into 256 bins")]
    public static void HistogramMapsFinitePixelsIntoBins()
    {
        var processor = new FloatProcessor(4, 1, new[] { 1f, 2f, 3f, 4f });

        var histogram = processor.getHistogram();

        TestAssert.Equal(256, histogram.Length);
        TestAssert.Equal(4, histogram.Sum());
        TestAssert.Equal(1, histogram[0]);
        TestAssert.Equal(1, histogram[255]);
    }

    [TestCase("FloatProcessor statistics ignore NaN pixels")]
    public static void StatisticsIgnoreNaNPixels()
    {
        var processor = new FloatProcessor(4, 1, new[] { float.NaN, 2f, 4f, float.NaN });

        var stats = processor.getStats();

        TestAssert.Equal(2, stats.pixelCount);
        TestAssert.Equal(2.0, stats.area);
        TestAssert.Equal(2.0, stats.min);
        TestAssert.Equal(4.0, stats.max);
        TestAssert.Equal(3.0, stats.mean);
    }

    [TestCase("FloatProcessor median ignores NaN pixels")]
    public static void MedianIgnoresNaNPixels()
    {
        var processor = new FloatProcessor(5, 1, new[] { float.NaN, 7f, 1f, 3f, float.NaN });

        var stats = ImageStatistics.getStatistics(processor, Measurements.MEDIAN, null);

        TestAssert.Equal(3.0, stats.median);
    }

    [TestCase("FloatProcessor area fraction with threshold limit counts threshold pixels over ROI pixels")]
    public static void AreaFractionWithThresholdLimitCountsThresholdPixelsOverRoiPixels()
    {
        var processor = new FloatProcessor(4, 1, new[] { 1f, 2f, 3f, 4f });
        processor.setThreshold(2.0, 3.0, ImageProcessor.NO_LUT_UPDATE);

        var stats = ImageStatistics.getStatistics(processor, Measurements.AREA_FRACTION | Measurements.LIMIT, null);

        TestAssert.Equal(50.0, stats.areaFraction);
    }

    [TestCase("FloatProcessor area fraction without threshold counts non-zero and NaN pixels")]
    public static void AreaFractionWithoutThresholdCountsNonZeroAndNaNPixels()
    {
        var processor = new FloatProcessor(4, 1, new[] { 0f, float.NaN, 2f, 0f });

        var stats = ImageStatistics.getStatistics(processor, Measurements.AREA_FRACTION, null);

        TestAssert.Equal(50.0, stats.areaFraction);
    }

    [TestCase("FloatProcessor advanced statistics still run when finite pixel count is zero")]
    public static void AdvancedStatisticsStillRunWhenFinitePixelCountIsZero()
    {
        var processor = new FloatProcessor(2, 1, new[] { float.NaN, float.NaN });

        var stats = ImageStatistics.getStatistics(
            processor,
            Measurements.CENTROID | Measurements.MEDIAN | Measurements.AREA_FRACTION,
            null);

        TestAssert.Equal(0, stats.pixelCount);
        TestAssert.True(double.IsNaN(stats.xCentroid));
        TestAssert.True(double.IsNaN(stats.yCentroid));
        TestAssert.True(double.IsNaN(stats.median));
        TestAssert.Equal(100.0, stats.areaFraction);
    }

    [TestCase("FloatProcessor centroid uses finite pixel centers")]
    public static void CentroidUsesFinitePixelCenters()
    {
        var processor = new FloatProcessor(2, 2, new[] { 1f, float.NaN, 3f, 5f });

        var stats = ImageStatistics.getStatistics(processor, Measurements.CENTROID, null);

        TestAssert.Equal(0.8333333333333333, stats.xCentroid);
        TestAssert.Equal(1.1666666666666665, stats.yCentroid);
    }

    [TestCase("FloatProcessor full statistics compute moments median and ellipse")]
    public static void FullStatisticsComputeMomentsMedianAndEllipse()
    {
        var processor = new FloatProcessor(3, 1, new[] { 1f, 2f, 3f });

        var stats = processor.getStatistics();
        TestAssert.Equal(2.0, stats.mean);
        TestAssert.Equal(2.0, stats.median);
        TestAssert.True(Math.Abs(stats.skewness) < 1e-6);
        TestAssert.True(Math.Abs(stats.xCenterOfMass - 1.8333333333333333) < 1e-6);
        TestAssert.True(stats.major > stats.minor);
    }

    private static void TestBytesEqual(byte[] expected, byte[] actual)
    {
        TestAssert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
            TestAssert.Equal(expected[i], actual[i], $"Expected byte {expected[i]} at index {i}, got {actual[i]}.");
    }
}
