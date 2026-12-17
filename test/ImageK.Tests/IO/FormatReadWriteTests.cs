using System;
using System.IO;
using System.Text;
using ImageK.IO;
using ImageK.Process;

namespace ImageK.Tests.IO;

internal static class FormatReadWriteTests
{
    [TestCase("PNG JPEG BMP PGM and Text Image formats round-trip through IJ.saveAs and IJ.openImage")]
    public static void FormatsRoundTripThroughSaveAsAndOpenImage()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ImageKFormats_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // 1. 24-bit RGB BMP round-trip (lossless)
            var rgb = new ColorProcessor(3, 2, new int[]
            {
                unchecked((int)0xffff1020), unchecked((int)0xff30ff40), unchecked((int)0xff5060ff),
                unchecked((int)0xff112233), unchecked((int)0xff445566), unchecked((int)0xff778899)
            });
            var rgbImp = new ImagePlus("rgb_sample", rgb);
            var bmpPath = Path.Combine(tempDir, "rgb_sample.bmp");
            IJ.saveAs(rgbImp, "bmp", bmpPath);
            TestAssert.True(File.Exists(bmpPath), "Expected BMP file to be written.");
            var openedBmp = IJ.openImage(bmpPath);
            TestAssert.True(openedBmp != null, "Expected IJ.openImage to read 24-bit BMP.");
            TestAssert.Equal(unchecked((int)0xffff1020), openedBmp!.getProcessor().getPixel(0, 0));
            TestAssert.Equal(unchecked((int)0xff778899), openedBmp.getProcessor().getPixel(2, 1));

            // 2. 8-bit grayscale BMP round-trip (lossless)
            var gray = new ByteProcessor(5, 2, new byte[] { 0, 50, 100, 150, 255, 10, 20, 30, 40, 60 }, null);
            var grayImp = new ImagePlus("gray_sample", gray);
            var bmp8Path = Path.Combine(tempDir, "gray_sample.bmp");
            IJ.saveAs(grayImp, "bmp", bmp8Path);
            var openedBmp8 = IJ.openImage(bmp8Path);
            TestAssert.True(openedBmp8 != null, "Expected IJ.openImage to read 8-bit BMP.");
            TestAssert.Equal(255, openedBmp8!.getProcessor().getPixel(4, 0));
            TestAssert.Equal(60, openedBmp8.getProcessor().getPixel(4, 1));

            // 3. PNG round-trip (lossless RGB)
            var pngPath = Path.Combine(tempDir, "rgb_sample.png");
            IJ.saveAs(rgbImp, "png", pngPath);
            TestAssert.True(File.Exists(pngPath), "Expected PNG file to be written.");
            var openedPng = IJ.openImage(pngPath);
            TestAssert.True(openedPng != null, "Expected IJ.openImage to read PNG.");
            TestAssert.Equal(0xff1020, openedPng!.getProcessor().getPixel(0, 0) & 0xffffff);
            TestAssert.Equal(0x778899, openedPng.getProcessor().getPixel(2, 1) & 0xffffff);

            // 4. JPEG round-trip (lossy, check dimensions and approximate luminance)
            FileSaver.setJpegQuality(95);
            var jpgPath = Path.Combine(tempDir, "solid.jpg");
            var solid = new ColorProcessor(4, 4);
            solid.setColor(System.Drawing.Color.FromArgb(200, 100, 50));
            solid.fill();
            IJ.saveAs(new ImagePlus("solid", solid), "jpg", jpgPath);
            TestAssert.True(File.Exists(jpgPath), "Expected JPEG file to be written.");
            var openedJpg = IJ.openImage(jpgPath);
            TestAssert.True(openedJpg != null && openedJpg.getWidth() == 4 && openedJpg.getHeight() == 4);
            int jpgPx = openedJpg!.getProcessor().getPixel(1, 1);
            TestAssert.True(Math.Abs(((jpgPx >> 16) & 0xff) - 200) <= 8);

            // 5. PGM ASCII (P2) and Raw PPM (P6) via IJ.openImage
            var pgmPath = Path.Combine(tempDir, "ascii.pgm");
            File.WriteAllText(pgmPath, "P2\n# comment line\n3 2\n255\n0 128 255\n10 20 30\n", Encoding.ASCII);
            var openedPgm = IJ.openImage(pgmPath);
            TestAssert.True(openedPgm != null, "Expected IJ.openImage to read ASCII P2 PGM.");
            TestAssert.Equal(128, openedPgm!.getProcessor().getPixel(1, 0));
            TestAssert.Equal(30, openedPgm.getProcessor().getPixel(2, 1));

            var ppmPath = Path.Combine(tempDir, "raw.ppm");
            using (var fs = File.Create(ppmPath))
            {
                byte[] header = Encoding.ASCII.GetBytes("P6\n2 1\n255\n");
                fs.Write(header, 0, header.Length);
                fs.Write(new byte[] { 255, 0, 128, 10, 20, 30 }, 0, 6);
            }
            var openedPpm = IJ.openImage(ppmPath);
            TestAssert.True(openedPpm != null && openedPpm.getType() == ImagePlus.COLOR_RGB);
            TestAssert.Equal(unchecked((int)0xffff0080), openedPpm!.getProcessor().getPixel(0, 0));

            // 6. Text Image save & reopen round-trip
            var txtPath = Path.Combine(tempDir, "matrix.txt");
            var floatImp = new ImagePlus("matrix", new FloatProcessor(2, 2, new float[] { 1.5f, 2.5f, -3.0f, 4.25f }));
            IJ.saveAs(floatImp, "text image", txtPath);
            TestAssert.True(File.Exists(txtPath), "Expected TextEncoder to write tab-delimited text image.");
            var openedTxt = IJ.openImage(txtPath);
            TestAssert.True(openedTxt != null, "Expected Opener to reopen .txt image via TextReader.");
            TestAssert.True(Math.Abs(openedTxt!.getProcessor().getf(0, 1) - (-3.0f)) < 0.01f);
            TestAssert.True(Math.Abs(openedTxt.getProcessor().getf(1, 1) - 4.25f) < 0.01f);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }
}
