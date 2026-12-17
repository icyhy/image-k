using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class ShortStatisticsTests
{
    [TestCase("ShortStatistics mode dmode and maxCount use most frequent 16-bit value")]
    public static void ModeDmodeAndMaxCountUseMostFrequent16BitValue()
    {
        var processor = new ShortProcessor(5, 1, new[]
        {
            (short)12,
            unchecked((short)40000),
            (short)12,
            unchecked((short)40000),
            unchecked((short)40000)
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MODE, null);

        TestAssert.Equal(40000.0, stats.dmode);
        TestAssert.Equal(255, stats.mode);
        TestAssert.Equal(3, stats.maxCount);
    }

    [TestCase("ShortStatistics single-value image keeps ImageJ non-zero bin size")]
    public static void SingleValueImageKeepsImageJNonZeroBinSize()
    {
        var processor = new ShortProcessor(3, 1, new[]
        {
            (short)1234,
            (short)1234,
            (short)1234
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MODE, null);

        TestAssert.Equal(1234.0, stats.dmode);
        TestAssert.Equal(0, stats.mode);
        TestAssert.Equal(3, stats.maxCount);
        TestAssert.Equal(1.0 / 256.0, stats.binSize);
    }

    [TestCase("ShortStatistics mode bin uses ImageJ inclusive 16-bit range")]
    public static void ModeBinUsesImageJInclusive16BitRange()
    {
        var processor = new ShortProcessor(3, 1, new[]
        {
            (short)0,
            (short)1,
            (short)1
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MODE, null);

        TestAssert.Equal(1.0, stats.dmode);
        TestAssert.Equal(128, stats.mode);
        TestAssert.Equal(2, stats.maxCount);
        TestAssert.Equal(2.0 / 256.0, stats.binSize);
    }

    [TestCase("ShortStatistics median uses ImageJ histogram behavior for odd full-image pixels")]
    public static void MedianUsesImageJHistogramBehaviorForOddFullImagePixels()
    {
        var processor = new ShortProcessor(5, 1, new[]
        {
            (short)7,
            unchecked((short)40000),
            (short)1,
            (short)300,
            (short)2
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MEDIAN, null);

        TestAssert.Equal(7.0, stats.median);
    }

    [TestCase("ShortStatistics median uses ImageJ upper-middle histogram behavior for even full-image pixels")]
    public static void MedianUsesImageJUpperMiddleHistogramBehaviorForEvenFullImagePixels()
    {
        var processor = new ShortProcessor(4, 1, new[]
        {
            (short)1,
            (short)2,
            (short)7,
            unchecked((short)40000)
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.MEDIAN, null);

        TestAssert.Equal(7.0, stats.median);
    }

    [TestCase("ShortStatistics area fraction without threshold counts non-zero histogram pixels")]
    public static void AreaFractionWithoutThresholdCountsNonZeroHistogramPixels()
    {
        var processor = new ShortProcessor(2, 2, new[]
        {
            (short)0,
            (short)2,
            (short)3,
            (short)4
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.AREA_FRACTION, null);

        TestAssert.Equal(75.0, stats.areaFraction);
    }

    [TestCase("ShortStatistics area fraction with threshold limit counts threshold pixels over ROI pixels")]
    public static void AreaFractionWithThresholdLimitCountsThresholdPixelsOverRoiPixels()
    {
        var processor = new ShortProcessor(2, 2, new[]
        {
            (short)0,
            (short)2,
            (short)3,
            (short)4
        }, null);
        processor.setThreshold(2.0, 3.0, ImageProcessor.NO_LUT_UPDATE);

        var stats = ImageStatistics.getStatistics(
            processor,
            Measurements.AREA_FRACTION | Measurements.LIMIT,
            null);

        TestAssert.Equal(50.0, stats.areaFraction);
    }

    [TestCase("ShortStatistics centroid without threshold uses full ROI pixel centers")]
    public static void CentroidWithoutThresholdUsesFullRoiPixelCenters()
    {
        var processor = new ShortProcessor(2, 2, new[]
        {
            (short)0,
            (short)2,
            (short)3,
            (short)4
        }, null);

        var stats = ImageStatistics.getStatistics(processor, Measurements.CENTROID, null);

        TestAssert.Equal(1.0, stats.xCentroid);
        TestAssert.Equal(1.0, stats.yCentroid);
    }

    [TestCase("ShortStatistics centroid with threshold limit uses threshold pixel centers")]
    public static void CentroidWithThresholdLimitUsesThresholdPixelCenters()
    {
        var processor = new ShortProcessor(2, 2, new[]
        {
            (short)2,
            (short)0,
            (short)0,
            (short)3
        }, null);
        processor.setThreshold(2.0, 2.0, ImageProcessor.NO_LUT_UPDATE);

        var stats = ImageStatistics.getStatistics(
            processor,
            Measurements.CENTROID | Measurements.LIMIT,
            null);

        TestAssert.Equal(0.5, stats.xCentroid);
        TestAssert.Equal(0.5, stats.yCentroid);
    }
}
