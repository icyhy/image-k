using ImageK.Gui;
using ImageK.Java;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Tests.Gui;

internal static class PolygonRoiTests
{
    [TestCase("PolygonRoi getPolygon dispatches through Roi reference")]
    public static void GetPolygonDispatchesThroughRoiReference()
    {
        Roi roi = new PolygonRoi(
            new[] { 2, 5, 4 },
            new[] { 3, 3, 6 },
            3,
            Roi.POLYGON);

        var polygon = roi.getPolygon();

        AssertPolygon(polygon, new[] { 2, 5, 4 }, new[] { 3, 3, 6 });
    }

    [TestCase("PolygonRoi drawPixels dispatches through Roi reference")]
    public static void DrawPixelsDispatchesThroughRoiReference()
    {
        var actual = new ByteProcessor(7, 5);
        actual.setValue(255);
        actual.setLineWidth(5);
        var expected = new ByteProcessor(7, 5);
        expected.setValue(255);
        expected.setLineWidth(2);
        expected.moveTo(1, 1);
        expected.lineTo(5, 1);
        expected.lineTo(5, 3);
        Roi roi = new PolygonRoi(
            new[] { 1, 5, 5 },
            new[] { 1, 1, 3 },
            3,
            Roi.POLYLINE);
        roi.setStrokeWidth(2f);

        roi.drawPixels(actual);

        AssertPixelsEqual(expected, actual);
        TestAssert.Equal(5, actual.getLineWidth());
    }

    [TestCase("PointRoi drawPixels dispatches through Roi reference")]
    public static void PointRoiDrawPixelsDispatchesThroughRoiReference()
    {
        int saveMarkWidth = Analyzer.markWidth;
        Analyzer.markWidth = 3;
        try
        {
            var actual = new ByteProcessor(8, 6);
            actual.setValue(255);
            var expected = new ByteProcessor(8, 6);
            expected.setValue(255);
            expected.setLineWidth(3);
            expected.moveTo(2, 2);
            expected.lineTo(2, 2);
            expected.moveTo(5, 3);
            expected.lineTo(5, 3);
            Roi roi = new PointRoi(
                new[] { 2, 5 },
                new[] { 2, 3 },
                2);

            roi.drawPixels(actual);

            AssertPixelsEqual(expected, actual);
            TestAssert.Equal(3, actual.getLineWidth());
        }
        finally
        {
            Analyzer.markWidth = saveMarkWidth;
        }
    }

    private static void AssertPolygon(Polygon polygon, int[] expectedX, int[] expectedY)
    {
        TestAssert.Equal(expectedX.Length, polygon.npoints, $"Expected {expectedX.Length} points, got {polygon.npoints}.");
        for (int i = 0; i < expectedX.Length; i++)
        {
            TestAssert.Equal(expectedX[i], polygon.xpoints[i], $"Expected x[{i}]={expectedX[i]}, got {polygon.xpoints[i]}.");
            TestAssert.Equal(expectedY[i], polygon.ypoints[i], $"Expected y[{i}]={expectedY[i]}, got {polygon.ypoints[i]}.");
        }
    }

    private static void AssertPixelsEqual(ByteProcessor expected, ByteProcessor actual)
    {
        TestAssert.Equal(expected.getWidth(), actual.getWidth());
        TestAssert.Equal(expected.getHeight(), actual.getHeight());
        for (int y = 0; y < actual.getHeight(); y++)
        {
            for (int x = 0; x < actual.getWidth(); x++)
            {
                int expectedValue = expected.getPixel(x, y);
                TestAssert.Equal(expectedValue, actual.getPixel(x, y), $"Expected pixel ({x},{y}) to be {expectedValue}.");
            }
        }
    }
}
