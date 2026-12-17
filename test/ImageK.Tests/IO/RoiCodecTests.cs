using System.Drawing;
using ImageK.Gui;
using ImageK.IO;

namespace ImageK.Tests.IO;

internal static class RoiCodecTests
{
    [TestCase("Roi codec round-trips rectangle metadata")]
    public static void RectangleRoundTripPreservesMetadata()
    {
        var roi = new Roi(7, 11, 13, 17);
        roi.setName("rectangle-sample");
        roi.setPosition(3);
        roi.setStrokeColor(Color.FromArgb(255, 10, 20, 30));
        roi.setFillColor(Color.FromArgb(128, 40, 50, 60));
        roi.setStrokeWidth(3.5f);

        var bytes = RoiEncoder.saveAsByteArray(roi);
        TestAssert.True(bytes is { Length: > 0 }, "ROI encoder should produce bytes.");

        var decoded = RoiDecoder.openFromByteArray(bytes!);
        TestAssert.True(decoded != null, "ROI decoder should read encoded bytes.");

        var bounds = decoded!.getBounds();
        TestAssert.Equal(7, bounds.X);
        TestAssert.Equal(11, bounds.Y);
        TestAssert.Equal(13, bounds.Width);
        TestAssert.Equal(17, bounds.Height);
        TestAssert.Equal("rectangle-sample", decoded.getName());
        TestAssert.Equal(3, decoded.getPosition());
        TestAssert.Equal(Color.FromArgb(255, 10, 20, 30).ToArgb(), decoded.getStrokeColor().ToArgb());
        TestAssert.Equal(Color.FromArgb(128, 40, 50, 60).ToArgb(), decoded.getFillColor().ToArgb());
        TestAssert.Equal(3.5f, decoded.getStrokeWidth());
    }

    [TestCase("Roi codec round-trips straight line metadata")]
    public static void StraightLineRoundTripPreservesGeometryAndMetadata()
    {
        var roi = new Line(1, 2, 7, 8);
        roi.setName("line-sample");
        roi.setPosition(5);

        var expectedBounds = roi.getBounds();
        var bytes = RoiEncoder.saveAsByteArray(roi);
        TestAssert.True(bytes is { Length: > 0 }, "ROI encoder should produce bytes.");

        var decoded = new RoiDecoder(bytes!, "line.roi").getRoi();
        TestAssert.True(decoded != null, "ROI decoder should read encoded line bytes.");
        TestAssert.Equal(Roi.LINE, decoded!.getType());
        TestAssert.True(decoded is Line, "Decoded ROI should be a straight line.");

        var decodedLine = (Line)decoded;
        var bounds = decodedLine.getBounds();
        TestAssert.Equal(expectedBounds.X, bounds.X);
        TestAssert.Equal(expectedBounds.Y, bounds.Y);
        TestAssert.Equal(expectedBounds.Width, bounds.Width);
        TestAssert.Equal(expectedBounds.Height, bounds.Height);
        TestAssert.Equal(1.0, decodedLine.x1d);
        TestAssert.Equal(2.0, decodedLine.y1d);
        TestAssert.Equal(7.0, decodedLine.x2d);
        TestAssert.Equal(8.0, decodedLine.y2d);
        TestAssert.Equal("line-sample", decodedLine.getName());
        TestAssert.Equal(5, decodedLine.getPosition());
    }
}
