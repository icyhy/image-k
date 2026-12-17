using ImageK.Gui;
using ImageK.Java;

namespace ImageK.Tests.Gui;

internal static class RoiStrokeTests
{
    [TestCase("Roi default stroke width is not exposed as an explicit stroke")]
    public static void DefaultStrokeWidthIsNotExplicit()
    {
        var roi = new Roi(0, 0, 4, 5);

        TestAssert.Equal(0f, roi.getStrokeWidth());
        TestAssert.True(roi.getStroke() == null);
    }

    [TestCase("Roi setStrokeWidth stores explicit scalable stroke")]
    public static void SetStrokeWidthStoresExplicitStroke()
    {
        var roi = new Roi(0, 0, 4, 5);

        roi.setStrokeWidth(3.5f);

        TestAssert.Equal(3.5f, roi.getStrokeWidth());
        TestAssert.True(roi.getStroke() != null);
        TestAssert.True(roi.getScaleStrokeWidth());
    }

    [TestCase("Roi setUnscalableStrokeWidth preserves width without scaling")]
    public static void SetUnscalableStrokeWidthDisablesScaling()
    {
        var roi = new Roi(0, 0, 4, 5);

        roi.setUnscalableStrokeWidth(2.5);

        TestAssert.Equal(2.5f, roi.getStrokeWidth());
        TestAssert.True(!roi.getScaleStrokeWidth());
    }

    [TestCase("Roi non-positive stroke width clears explicit stroke")]
    public static void NonPositiveStrokeWidthClearsExplicitStroke()
    {
        var roi = new Roi(0, 0, 4, 5);
        roi.setStrokeWidth(3f);

        roi.setStrokeWidth(-4f);

        TestAssert.Equal(0f, roi.getStrokeWidth());
        TestAssert.True(roi.getStroke() == null);
    }

    [TestCase("Roi setStroke exposes BasicStroke line width")]
    public static void SetStrokeExposesBasicStrokeLineWidth()
    {
        var roi = new Roi(0, 0, 4, 5);

        roi.setStroke(new BasicStroke(4f));

        TestAssert.Equal(4f, roi.getStrokeWidth());
    }
}
