using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Tests.Gui;

internal static class ProfilePlotTests
{
    [TestCase("ProfilePlot rectangular ROI averages columns by default")]
    public static void RectangularRoiAveragesColumnsByDefault()
    {
        var imp = CreateProfileImage();
        imp.setRoi(new Roi(1, 0, 2, 3));

        var profile = new ProfilePlot(imp).getProfile();

        TestAssert.Equal(2, profile.Length);
        TestAssert.Equal(5.0, profile[0]);
        TestAssert.Equal(6.0, profile[1]);
    }

    [TestCase("ProfilePlot vertical rectangular ROI averages rows")]
    public static void VerticalRectangularRoiAveragesRows()
    {
        var imp = CreateProfileImage();
        imp.setRoi(new Roi(1, 0, 2, 3));

        var profile = new ProfilePlot(imp, true).getProfile();

        TestAssert.Equal(3, profile.Length);
        TestAssert.Equal(1.5, profile[0]);
        TestAssert.Equal(5.5, profile[1]);
        TestAssert.Equal(9.5, profile[2]);
    }

    [TestCase("ProfilePlot straight horizontal line ROI samples pixels")]
    public static void StraightHorizontalLineRoiSamplesPixels()
    {
        var imp = CreateProfileImage();
        imp.setRoi(new Line(0, 0, 3, 0));

        var profile = new ProfilePlot(imp).getProfile();

        TestAssert.Equal(4, profile.Length);
        TestAssert.Equal(0.0, profile[0]);
        TestAssert.Equal(1.0, profile[1]);
        TestAssert.Equal(2.0, profile[2]);
        TestAssert.Equal(3.0, profile[3]);
    }

    [TestCase("ProfilePlot diagonal straight line ROI matches ImageProcessor getLine")]
    public static void DiagonalStraightLineRoiMatchesImageProcessorGetLine()
    {
        var imp = CreateProfileImage();
        var ip = imp.getProcessor();
        ip.setInterpolate(PlotWindow.interpolate);
        var expected = ip.getLine(0, 0, 3, 2);
        imp.setRoi(new Line(0, 0, 3, 2));

        var profile = new ProfilePlot(imp).getProfile();

        TestAssert.Equal(expected.Length, profile.Length);
        for (int i = 0; i < expected.Length; i++)
            TestAssert.Equal(expected[i], profile[i]);
    }

    [TestCase("ProfilePlot wide horizontal line ROI averages perpendicular samples")]
    public static void WideHorizontalLineRoiAveragesPerpendicularSamples()
    {
        var imp = CreateProfileImage();
        var line = new Line(0, 1, 3, 1);
        line.setStrokeWidth(3f);
        imp.setRoi(line);

        var profile = new ProfilePlot(imp).getProfile();

        TestAssert.Equal(4, profile.Length);
        TestAssert.Equal(4.0, profile[0]);
        TestAssert.Equal(5.0, profile[1]);
        TestAssert.Equal(6.0, profile[2]);
        TestAssert.Equal(7.0, profile[3]);
    }

    [TestCase("ProfilePlot wide vertical line ROI averages perpendicular samples")]
    public static void WideVerticalLineRoiAveragesPerpendicularSamples()
    {
        var imp = CreateProfileImage();
        var line = new Line(1, 0, 1, 2);
        line.setStrokeWidth(3f);
        imp.setRoi(line);

        var profile = new ProfilePlot(imp).getProfile();

        TestAssert.Equal(3, profile.Length);
        TestAssert.Equal(1.0, profile[0]);
        TestAssert.Equal(5.0, profile[1]);
        TestAssert.Equal(9.0, profile[2]);
    }

    [TestCase("ProfilePlot rotated rectangle ROI reuses wide line profile")]
    public static void RotatedRectRoiReusesWideLineProfile()
    {
        var imp = CreateProfileImage();
        imp.setRoi(new RotatedRectRoi(0.0, 1.0, 3.0, 1.0, 3.0));

        var profile = new ProfilePlot(imp).getProfile();

        AssertProfile(profile, new[] { 4.0, 5.0, 6.0, 7.0 });
    }

    [TestCase("ProfilePlot wide polyline ROI averages perpendicular samples")]
    public static void WidePolylineRoiAveragesPerpendicularSamples()
    {
        var imp = CreateProfileImage();
        var roi = new PolygonRoi(new[] { 0, 3 }, new[] { 1, 1 }, 2, Roi.POLYLINE);
        roi.setStrokeWidth(3f);
        imp.setRoi(roi);

        var profile = new ProfilePlot(imp).getProfile();

        AssertProfile(profile, new[] { 4.0, 5.0, 6.0, 7.0 });
    }

    [TestCase("ProfilePlot wide freeline ROI averages perpendicular samples")]
    public static void WideFreelineRoiAveragesPerpendicularSamples()
    {
        var imp = CreateProfileImage();
        var roi = new PolygonRoi(new[] { 0, 3 }, new[] { 1, 1 }, 2, Roi.FREELINE);
        roi.setStrokeWidth(3f);
        imp.setRoi(roi);

        var profile = new ProfilePlot(imp).getProfile();

        AssertProfile(profile, new[] { 4.0, 5.0, 6.0, 7.0 });
    }

    [TestCase("ProfilePlot polyline ROI samples irregular profile")]
    public static void PolylineRoiSamplesIrregularProfile()
    {
        var imp = CreateLargeProfileImage();
        imp.setRoi(new PolygonRoi(
            new[] { 1, 3, 3 },
            new[] { 1, 1, 3 },
            3,
            Roi.POLYLINE));

        var profile = new ProfilePlot(imp).getProfile();

        AssertProfile(profile, new[] { 6.0, 7.0, 8.0, 13.0 });
    }

    [TestCase("ProfilePlot freeline ROI samples irregular profile")]
    public static void FreelineRoiSamplesIrregularProfile()
    {
        var imp = CreateLargeProfileImage();
        imp.setRoi(new PolygonRoi(
            new[] { 1, 3, 3 },
            new[] { 1, 1, 3 },
            3,
            Roi.FREELINE));

        var profile = new ProfilePlot(imp).getProfile();

        AssertProfile(profile, new[] { 6.0, 7.0, 8.0, 13.0 });
    }

    private static void AssertProfile(double[]? profile, double[] expected)
    {
        TestAssert.True(profile != null, "Expected a profile, got null.");
        double[] actual = profile!;
        TestAssert.Equal(expected.Length, actual.Length, $"Expected length {expected.Length}, got {actual.Length}: [{string.Join(", ", actual)}].");
        for (int i = 0; i < expected.Length; i++)
            TestAssert.True(System.Math.Abs(expected[i] - actual[i]) < 1e-6, $"Expected {expected[i]}, got {actual[i]} at index {i}.");
    }

    private static ImagePlus CreateProfileImage()
    {
        var processor = new FloatProcessor(4, 3, new[]
        {
            0f, 1f, 2f, 3f,
            4f, 5f, 6f, 7f,
            8f, 9f, 10f, 11f
        });
        return new ImagePlus("profile.tif", processor);
    }

    private static ImagePlus CreateLargeProfileImage()
    {
        var processor = new FloatProcessor(5, 5, new[]
        {
            0f, 1f, 2f, 3f, 4f,
            5f, 6f, 7f, 8f, 9f,
            10f, 11f, 12f, 13f, 14f,
            15f, 16f, 17f, 18f, 19f,
            20f, 21f, 22f, 23f, 24f
        });
        return new ImagePlus("large-profile.tif", processor);
    }
}
