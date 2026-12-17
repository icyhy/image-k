using ImageK.Gui;
using ImageK.Java;
using ImageK.Process;

namespace ImageK.Tests.Gui;

internal static class LineTests
{
    [TestCase("Line getPixels samples thin line from associated image")]
    public static void GetPixelsSamplesThinLineFromAssociatedImage()
    {
        var imp = CreateProfileImage();
        var line = new Line(0, 0, 3, 0);
        imp.setRoi(line);

        var profile = line.getPixels();

        AssertProfile(profile, new[] { 0.0, 1.0, 2.0, 3.0 });
    }

    [TestCase("Line getPixels averages wide line perpendicular samples")]
    public static void GetPixelsAveragesWideLinePerpendicularSamples()
    {
        var imp = CreateProfileImage();
        var line = new Line(0, 1, 3, 1);
        line.setStrokeWidth(3f);
        imp.setRoi(line);

        var profile = line.getPixels();

        AssertProfile(profile, new[] { 4.0, 5.0, 6.0, 7.0 });
    }

    [TestCase("Line getFloatPolygon returns thin line endpoints")]
    public static void GetFloatPolygonReturnsThinLineEndpoints()
    {
        var line = new Line(0, 1, 3, 1);

        var polygon = line.getFloatPolygon();

        AssertFloatPolygon(polygon, new[] { 0.0, 3.0 }, new[] { 1.0, 1.0 });
    }

    [TestCase("Line getFloatPolygon returns wide line outline")]
    public static void GetFloatPolygonReturnsWideLineOutline()
    {
        var line = new Line(0, 1, 3, 1);
        line.setStrokeWidth(3f);

        var polygon = line.getFloatPolygon();

        AssertFloatPolygon(polygon, new[] { 0.0, 0.0, 4.0, 4.0 }, new[] { 0.0, 3.0, 3.0, 0.0 });
    }

    [TestCase("Line getPolygon dispatches through Roi reference")]
    public static void GetPolygonDispatchesThroughRoiReference()
    {
        Roi roi = new Line(0, 1, 3, 1);
        roi.setStrokeWidth(3f);

        var polygon = roi.getPolygon();

        AssertPolygon(polygon, new[] { 0, 0, 4, 4 }, new[] { 0, 3, 3, 0 });
    }

    [TestCase("Line contains uses wide line outline")]
    public static void ContainsUsesWideLineOutline()
    {
        var line = new Line(0, 1, 3, 1);
        line.setStrokeWidth(3f);

        TestAssert.True(line.contains(0, 1), "Expected a wide line to contain its first endpoint.");
        TestAssert.True(line.contains(1, 1), "Expected a point inside the wide line outline to be contained.");
        TestAssert.True(!line.contains(1, 4), "Expected a point outside the wide line outline to be excluded.");
    }

    [TestCase("Line drawPixels draws thin line through Roi reference")]
    public static void DrawPixelsDrawsThinLineThroughRoiReference()
    {
        var actual = new ByteProcessor(5, 5);
        actual.setValue(255);
        actual.setLineWidth(3);
        var expected = new ByteProcessor(5, 5);
        expected.setValue(255);
        expected.drawLine(0, 0, 3, 3);
        Roi roi = new Line(0, 0, 3, 3);

        roi.drawPixels(actual);

        AssertPixelsEqual(expected, actual);
        TestAssert.Equal(1, actual.getLineWidth());
    }

    [TestCase("Line drawPixels fills wide line when global line width is one")]
    public static void DrawPixelsFillsWideLineWhenGlobalLineWidthIsOne()
    {
        Line.setWidth(1);
        var actual = new ByteProcessor(6, 5);
        actual.setValue(255);
        var expected = new ByteProcessor(6, 5);
        expected.setValue(255);
        expected.setLineWidth(3);
        expected.drawLine(0, 2, 4, 2);
        Roi roi = new Line(0, 2, 4, 2);
        roi.setStrokeWidth(3f);

        roi.drawPixels(actual);

        AssertPixelsEqual(expected, actual);
        TestAssert.Equal(3, actual.getLineWidth());
    }

    [TestCase("Line drawPixels draws wide outline when global line width is greater than one")]
    public static void DrawPixelsDrawsWideOutlineWhenGlobalLineWidthIsGreaterThanOne()
    {
        Line.setWidth(3);
        try
        {
            var actual = new ByteProcessor(6, 5);
            actual.setValue(255);
            var expected = new ByteProcessor(6, 5);
            expected.setValue(255);
            var line = new Line(0, 2, 4, 2);
            line.setStrokeWidth(3f);
            expected.drawPolygon(line.getPolygon());
            Roi roi = line;

            roi.drawPixels(actual);

            AssertPixelsEqual(expected, actual);
            TestAssert.Equal(1, actual.getLineWidth());
        }
        finally
        {
            Line.setWidth(1);
        }
    }

    private static void AssertProfile(double[]? profile, double[] expected)
    {
        TestAssert.True(profile != null, "Expected a profile, got null.");
        double[] actual = profile!;
        TestAssert.Equal(expected.Length, actual.Length, $"Expected length {expected.Length}, got {actual.Length}: [{string.Join(", ", actual)}].");
        for (int i = 0; i < expected.Length; i++)
            TestAssert.True(Math.Abs(expected[i] - actual[i]) < 1e-6, $"Expected {expected[i]}, got {actual[i]} at index {i}.");
    }

    private static void AssertFloatPolygon(FloatPolygon polygon, double[] expectedX, double[] expectedY)
    {
        TestAssert.Equal(expectedX.Length, polygon.npoints, $"Expected {expectedX.Length} points, got {polygon.npoints}.");
        for (int i = 0; i < expectedX.Length; i++)
        {
            TestAssert.True(Math.Abs(expectedX[i] - polygon.xpoints[i]) < 1e-6, $"Expected x[{i}]={expectedX[i]}, got {polygon.xpoints[i]}.");
            TestAssert.True(Math.Abs(expectedY[i] - polygon.ypoints[i]) < 1e-6, $"Expected y[{i}]={expectedY[i]}, got {polygon.ypoints[i]}.");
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

    private static ImagePlus CreateProfileImage()
    {
        var processor = new FloatProcessor(4, 3, new[]
        {
            0f, 1f, 2f, 3f,
            4f, 5f, 6f, 7f,
            8f, 9f, 10f, 11f
        });
        return new ImagePlus("line-profile.tif", processor);
    }
}
