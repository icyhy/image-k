using System.Drawing;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class ProcessorImageConstructorTests
{
    [TestCase("ByteProcessor bitmap constructor copies grayscale bytes")]
    public static void ByteProcessorBitmapConstructorCopiesGrayscaleBytes()
    {
        using var bitmap = new Bitmap(2, 2);
        bitmap.SetPixel(0, 0, Color.FromArgb(10, 10, 10));
        bitmap.SetPixel(1, 0, Color.FromArgb(20, 20, 20));
        bitmap.SetPixel(0, 1, Color.FromArgb(30, 30, 30));
        bitmap.SetPixel(1, 1, Color.FromArgb(40, 40, 40));

        var processor = new ByteProcessor(bitmap);

        TestAssert.Equal(2, processor.getWidth());
        TestAssert.Equal(2, processor.getHeight());
        TestAssert.Equal(10, processor.getPixel(0, 0));
        TestAssert.Equal(20, processor.getPixel(1, 0));
        TestAssert.Equal(30, processor.getPixel(0, 1));
        TestAssert.Equal(40, processor.getPixel(1, 1));
    }

    [TestCase("ByteProcessor image constructor converts RGB to grayscale")]
    public static void ByteProcessorImageConstructorConvertsRgbToGrayscale()
    {
        using Image image = new Bitmap(2, 1);
        using var graphics = Graphics.FromImage(image);
        graphics.Clear(Color.Black);
        ((Bitmap)image).SetPixel(0, 0, Color.FromArgb(90, 30, 60));
        ((Bitmap)image).SetPixel(1, 0, Color.FromArgb(12, 24, 36));

        var processor = new ByteProcessor(image);

        TestAssert.Equal(60, processor.getPixel(0, 0));
        TestAssert.Equal(24, processor.getPixel(1, 0));
    }

    [TestCase("ColorProcessor image constructor preserves RGB pixels")]
    public static void ColorProcessorImageConstructorPreservesRgbPixels()
    {
        using Image image = new Bitmap(2, 1);
        ((Bitmap)image).SetPixel(0, 0, Color.FromArgb(1, 2, 3));
        ((Bitmap)image).SetPixel(1, 0, Color.FromArgb(17, 34, 51));

        var processor = new ColorProcessor(image);

        TestAssert.Equal(0x010203, processor.getPixel(0, 0));
        TestAssert.Equal(0x112233, processor.getPixel(1, 0));
    }
}
