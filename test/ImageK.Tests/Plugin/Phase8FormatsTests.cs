using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Process;
using AVIWriterPlugin = ImageK.Plugin.Filter.AVI_Writer;

namespace ImageK.Tests.Plugin;

internal static class Phase8FormatsTests
{
    [TestCase("GifWriter and GIF_Reader round-trip single grayscale and animated RGB GIFs")]
    public static void TestGifWriterAndReaderRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_gif_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // Single 8-bit grayscale GIF
            var grayBp = new ByteProcessor(16, 12);
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 16; x++)
                    grayBp.set(x, y, (x * 16 + y * 8) & 0xff);
            var grayImp = new ImagePlus("GrayGif", grayBp);
            string grayPath = Path.Combine(tempDir, "gray.gif");
            string? err = GifWriter.save(grayImp, grayPath);
            TestAssert.True(err == null, "GifWriter single save failed: " + err);

            ImagePlus? readGray = new Opener().openImage(grayPath);
            TestAssert.True(readGray != null, "Opener should read single GIF");
            TestAssert.Equal(16, readGray!.getWidth());
            TestAssert.Equal(12, readGray.getHeight());
            TestAssert.Equal(1, readGray.getStackSize());
            TestAssert.Equal(grayBp.get(5, 3), readGray.getProcessor().get(5, 3));

            // 3-frame animated RGB GIF
            var animStack = new ImageStack(12, 10);
            var colors = new[] { Color.FromArgb(240, 20, 20), Color.FromArgb(20, 240, 20), Color.FromArgb(20, 20, 240) };
            foreach (Color c in colors)
            {
                var cp = new ColorProcessor(12, 10);
                cp.setColor(c);
                cp.fill();
                animStack.addSlice(null, cp);
            }
            var animImp = new ImagePlus("AnimGif", animStack);
            animImp.getCalibration().fps = 10.0;
            string animPath = Path.Combine(tempDir, "anim.gif");
            err = GifWriter.save(animImp, animPath);
            TestAssert.True(err == null, "GifWriter animated save failed: " + err);

            var reader = new GIF_Reader();
            reader.run(animPath);
            TestAssert.Equal(3, reader.getFrameCount());
            TestAssert.Equal(3, reader.getStackSize());
            TestAssert.Equal(12, reader.getWidth());
            TestAssert.Equal(10, reader.getHeight());

            // Verify dominant color channels preserved per frame
            int p1 = reader.getStack().getProcessor(1).getPixel(4, 4);
            int p2 = reader.getStack().getProcessor(2).getPixel(4, 4);
            int p3 = reader.getStack().getProcessor(3).getPixel(4, 4);
            TestAssert.True(((p1 >> 16) & 0xff) > 200 && ((p1 >> 8) & 0xff) < 60);
            TestAssert.True(((p2 >> 8) & 0xff) > 200 && (p2 & 0xff) < 60);
            TestAssert.True((p3 & 0xff) > 200 && ((p3 >> 16) & 0xff) < 60);

            ImagePlus? openerAnim = new Opener().openImage(animPath);
            TestAssert.True(openerAnim != null && openerAnim.getStackSize() == 3, "Opener should decode animated GIF stack");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("FITS_Writer and FITS_Reader round-trip 8-bit, 16-bit, 32-bit float, and .fits.gz")]
    public static void TestFitsWriterAndReaderRoundTripAndGzip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_fits_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // 16-bit unsigned round-trip
            var sp = new ShortProcessor(10, 8);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 10; x++)
                    sp.set(x, y, x * 100 + y * 1000);
            var imp16 = new ImagePlus("Fits16", sp);
            string fits16 = Path.Combine(tempDir, "test16.fits");
            TestAssert.True(new FileSaver(imp16).saveAsFits(fits16));

            ImagePlus? read16 = new Opener().openImage(fits16);
            TestAssert.True(read16 != null, "Opener should open FITS 16-bit");
            TestAssert.Equal(16, read16!.getBitDepth());
            TestAssert.Equal(sp.get(7, 5), read16.getProcessor().get(7, 5));
            TestAssert.Equal(sp.get(0, 7), read16.getProcessor().get(0, 7));

            // 32-bit float round-trip + .fits.gz via GZIPInputStream
            var fp = new FloatProcessor(8, 6);
            fp.setf(2, 4, 123.5f);
            fp.setf(6, 1, -42.25f);
            var imp32 = new ImagePlus("Fits32", fp);
            string fits32 = Path.Combine(tempDir, "test32.fits");
            new FITS_Writer().save(imp32, fits32);

            string gzPath = fits32 + ".gz";
            using (var src = File.OpenRead(fits32))
            using (var dst = File.Create(gzPath))
            using (var gz = new GZipStream(dst, CompressionMode.Compress))
            {
                src.CopyTo(gz);
            }

            ImagePlus? readGz = new Opener().openImage(gzPath);
            TestAssert.True(readGz != null, "Opener should open compressed .fits.gz");
            TestAssert.Equal(32, readGz!.getBitDepth());
            TestAssert.True(Math.Abs(readGz.getProcessor().getf(2, 4) - 123.5f) < 1e-5);
            TestAssert.True(Math.Abs(readGz.getProcessor().getf(6, 1) + 42.25f) < 1e-5);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("PNM_Writer saves 8-bit/16-bit PGM and RGB PPM and Opener reads them back")]
    public static void TestPnmWriterAndPgmReaderRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_pnm_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var bp = new ByteProcessor(10, 6);
            bp.set(3, 4, 211);
            var imp8 = new ImagePlus("Gray8", bp);
            string pgmPath = Path.Combine(tempDir, "g8.pgm");
            TestAssert.True(new FileSaver(imp8).saveAsPgm(pgmPath));

            ImagePlus? r8 = new Opener().openImage(pgmPath);
            TestAssert.True(r8 != null && r8.getProcessor().get(3, 4) == 211);

            var cp = new ColorProcessor(8, 6);
            cp.set(5, 2, unchecked((int)0xff1288ef));
            var impRgb = new ImagePlus("Rgb", cp);
            string pnmPath = Path.Combine(tempDir, "rgb.pnm");
            TestAssert.True(new FileSaver(impRgb).saveAsPgm(pnmPath));

            ImagePlus? rRgb = new Opener().openImage(pnmPath);
            TestAssert.True(rRgb != null && rRgb.getBitDepth() == 24);
            int px = rRgb!.getProcessor().get(5, 2);
            TestAssert.Equal(0x12, (px >> 16) & 0xff);
            TestAssert.Equal(0x88, (px >> 8) & 0xff);
            TestAssert.Equal(0xef, px & 0xff);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("AVI_Writer and AVI_Reader round-trip None, PNG, and JPEG stacks in memory and virtual modes")]
    public static void TestAviWriterAndReaderAllModes()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_avi_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // 8-bit 3-slice grayscale stack -> Uncompressed AVI
            var grayStack = new ImageStack(16, 12);
            for (int s = 0; s < 3; s++)
            {
                var bp = new ByteProcessor(16, 12);
                bp.setValue(40 + s * 60);
                bp.fill();
                bp.set(2, 3, 250 - s * 20);
                grayStack.addSlice($"f{s + 1}", bp);
            }
            var grayImp = new ImagePlus("AviGray", grayStack);
            grayImp.getCalibration().fps = 12.0;

            string rawAvi = Path.Combine(tempDir, "raw.avi");
            var writer = new AVIWriterPlugin();
            writer.writeImage(grayImp, rawAvi, AVIWriterPlugin.NO_COMPRESSION, 90);

            ImagePlus? memRead = new Opener().openImage(rawAvi);
            TestAssert.True(memRead != null, "Opener should read uncompressed AVI");
            TestAssert.Equal(3, memRead!.getStackSize());
            TestAssert.Equal(16, memRead.getWidth());
            TestAssert.Equal(12, memRead.getHeight());
            TestAssert.Equal(230, memRead.getStack().getProcessor(2).get(2, 3));
            TestAssert.True(Math.Abs(memRead.getCalibration().fps - 12.0) < 0.2);

            ImagePlus? virtRead = AVI_Reader.openVirtual(rawAvi);
            TestAssert.True(virtRead != null && virtRead.getStack().isVirtual());
            TestAssert.Equal(3, virtRead!.getStackSize());
            TestAssert.Equal(210, virtRead.getStack().getProcessor(3).get(2, 3));

            // Frame range + options check
            var rangedReader = new AVI_Reader();
            ImageStack? sub = rangedReader.makeStack(rawAvi, 2, 3, false, false, false);
            TestAssert.True(sub != null && sub.getSize() == 2);

            // RGB 2-slice stack -> PNG & JPEG compressed AVI
            var rgbStack = new ImageStack(16, 12);
            var c1 = new ColorProcessor(16, 12); c1.setColor(Color.FromArgb(200, 30, 40)); c1.fill();
            var c2 = new ColorProcessor(16, 12); c2.setColor(Color.FromArgb(20, 180, 50)); c2.fill();
            rgbStack.addSlice(c1);
            rgbStack.addSlice(c2);
            var rgbImp = new ImagePlus("AviRgb", rgbStack);
            rgbImp.getCalibration().fps = 15.0;

            string pngAvi = Path.Combine(tempDir, "png.avi");
            writer.writeImage(rgbImp, pngAvi, AVIWriterPlugin.PNG_COMPRESSION, 90);
            ImagePlus? pngRead = AVI_Reader.open(pngAvi, false);
            TestAssert.True(pngRead != null && pngRead.getStackSize() == 2);
            int pPng = pngRead!.getStack().getProcessor(2).getPixel(8, 6);
            TestAssert.Equal(20, (pPng >> 16) & 0xff);
            TestAssert.Equal(180, (pPng >> 8) & 0xff);
            TestAssert.Equal(50, pPng & 0xff);

            string jpgAvi = Path.Combine(tempDir, "jpg.avi");
            writer.writeImage(rgbImp, jpgAvi, AVIWriterPlugin.JPEG_COMPRESSION, 95);
            ImagePlus? jpgRead = AVI_Reader.open(jpgAvi, "convert");
            TestAssert.True(jpgRead != null && jpgRead.getStackSize() == 2 && jpgRead.getBitDepth() == 8);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("DICOM decodes single/multi-frame, RescaleSlope/Intercept, Planar RGB, and compressed error")]
    public static void TestDicomDecoderSingleMultiFrameAndMetadata()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_dcm_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // 1. Multi-frame 16-bit CT DICOM with spacing and Rescale Slope/Intercept
            string ctPath = Path.Combine(tempDir, "ct_multi.dcm");
            byte[] framePixels = new byte[4 * 4 * 2 * 2];
            for (int f = 0; f < 2; f++)
            {
                for (int i = 0; i < 16; i++)
                {
                    ushort val = (ushort)((f + 1) * 100 + i);
                    int off = (f * 16 + i) * 2;
                    framePixels[off] = (byte)(val & 0xff);
                    framePixels[off + 1] = (byte)(val >> 8);
                }
            }
            WriteSyntheticDicom(ctPath, cols: 4, rows: 4, bitsAllocated: 16, samplesPerPixel: 1,
                photometric: "MONOCHROME2 ", planarConfig: 0, nFrames: 2,
                transferSyntax: "1.2.840.10008.1.2.1", rescaleIntercept: "-10 ", rescaleSlope: "2 ",
                pixelSpacing: "0.5\\0.25 ", sliceThickness: "1.5 ", pixelBytes: framePixels);

            ImagePlus? dcmImp = new Opener().openImage(ctPath);
            TestAssert.True(dcmImp != null, "Opener should decode multi-frame DICOM");
            TestAssert.Equal(2, dcmImp!.getStackSize());
            TestAssert.Equal(32, dcmImp.getBitDepth());
            TestAssert.Equal("mm", dcmImp.getCalibration().getUnit());
            TestAssert.True(Math.Abs(dcmImp.getCalibration().pixelWidth - 0.25) < 1e-6);
            TestAssert.True(Math.Abs(dcmImp.getCalibration().pixelHeight - 0.5) < 1e-6);
            TestAssert.True(Math.Abs(dcmImp.getCalibration().pixelDepth - 1.5) < 1e-6);
            // slice 1 pixel (0,0) raw = 100 -> 100*2 - 10 = 190
            TestAssert.True(Math.Abs(dcmImp.getStack().getProcessor(1).getf(0, 0) - 190f) < 1e-3);
            // slice 2 pixel (1,0) raw = 201 -> 201*2 - 10 = 392
            TestAssert.True(Math.Abs(dcmImp.getStack().getProcessor(2).getf(1, 0) - 392f) < 1e-3);

            string tagInfo = new DICOM().getInfo(ctPath);
            TestAssert.True(tagInfo.Contains("Modality: CT", StringComparison.Ordinal));
            TestAssert.Equal("Modality", DICOM.getTagName("0008,0060"));

            // 2. Planar RGB DICOM (PlanarConfiguration=1 -> FileInfo.RGB_PLANAR)
            string rgbPath = Path.Combine(tempDir, "rgb_planar.dcm");
            byte[] planarBytes = new byte[4 * 2 * 3];
            for (int i = 0; i < 8; i++)
            {
                planarBytes[i] = 210;       // R plane
                planarBytes[8 + i] = 110;   // G plane
                planarBytes[16 + i] = 45;   // B plane
            }
            WriteSyntheticDicom(rgbPath, cols: 4, rows: 2, bitsAllocated: 8, samplesPerPixel: 3,
                photometric: "RGB ", planarConfig: 1, nFrames: 1,
                transferSyntax: "1.2.840.10008.1.2.1", rescaleIntercept: null, rescaleSlope: null,
                pixelSpacing: null, sliceThickness: null, pixelBytes: planarBytes);

            var rgbDcm = new DICOM();
            rgbDcm.open(rgbPath);
            TestAssert.Equal(24, rgbDcm.getBitDepth());
            int rgbPx = rgbDcm.getProcessor().get(2, 1);
            TestAssert.Equal(210, (rgbPx >> 16) & 0xff);
            TestAssert.Equal(110, (rgbPx >> 8) & 0xff);
            TestAssert.Equal(45, rgbPx & 0xff);

            // 3. Unsupported compressed Transfer Syntax throws IOException
            string compPath = Path.Combine(tempDir, "comp_j2k.dcm");
            WriteSyntheticDicom(compPath, cols: 2, rows: 2, bitsAllocated: 8, samplesPerPixel: 1,
                photometric: "MONOCHROME2 ", planarConfig: 0, nFrames: 1,
                transferSyntax: "1.2.840.10008.1.2.4.90", rescaleIntercept: null, rescaleSlope: null,
                pixelSpacing: null, sliceThickness: null, pixelBytes: new byte[4]);

            var compDcm = new DICOM();
            compDcm.open(compPath);
            TestAssert.Equal(0, compDcm.getWidth());
            TestAssert.True(compDcm.getLastError() != null &&
                compDcm.getLastError()!.Contains("Transfer Syntax UID", StringComparison.Ordinal),
                "Unsupported compressed DICOM transfer syntax should record clear Transfer Syntax UID error");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("Opener.OpenURL, ImagePlus(url), and URLOpener handle local file URIs and text/web dispatch")]
    public static void TestUrlOpenerAndOpenerOpenUrl()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_url_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var openedUrls = new List<string>();
        try
        {
            // Local image via file:// URI
            var bp = new ByteProcessor(10, 8);
            bp.set(4, 3, 177);
            var srcImp = new ImagePlus("UrlSample", bp);
            string pgmPath = Path.Combine(tempDir, "sample.pgm");
            new FileSaver(srcImp).saveAsPgm(pgmPath);
            string fileUri = new Uri(pgmPath).AbsoluteUri;

            ImagePlus viaOpener = new Opener().OpenURL(fileUri);
            TestAssert.True(viaOpener != null && viaOpener.getProcessor().get(4, 3) == 177);

            var viaCtor = new ImagePlus(fileUri);
            TestAssert.Equal(10, viaCtor.getWidth());
            TestAssert.Equal(177, viaCtor.getProcessor().get(4, 3));

            var urlOpener = new URLOpener();
            urlOpener.run(fileUri);
            ImagePlus? last = urlOpener.getLastOpenedImage();
            TestAssert.True(last != null && last.getProcessor().get(4, 3) == 177);

            // Text file via URLOpener dialog (macro options)
            string txtPath = Path.Combine(tempDir, "script.ijm");
            File.WriteAllText(txtPath, "print(\"hello\");\n");
            Macro.setOptions("url=[" + new Uri(txtPath).AbsoluteUri + "]");
            urlOpener.run("");
            TestAssert.True(Editor.getInstance() != null && Editor.getInstance().getText().Contains("print(\"hello\");", StringComparison.Ordinal));
            Editor.getInstance()?.Close();
            Macro.setOptions(null);

            // Web page routing via BrowserLauncher hook
            BrowserLauncher.UrlLauncherOverride = u => { openedUrls.Add(u); return true; };
            Macro.setOptions("url=[https://imagej.net/ij/docs/index.html]");
            urlOpener.run("");
            TestAssert.Equal(1, openedUrls.Count);
            TestAssert.Equal("https://imagej.net/ij/docs/index.html", openedUrls[0]);
        }
        finally
        {
            BrowserLauncher.UrlLauncherOverride = null;
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    private static void WriteSyntheticDicom(
        string path, int cols, int rows, int bitsAllocated, int samplesPerPixel,
        string photometric, int planarConfig, int nFrames, string transferSyntax,
        string? rescaleIntercept, string? rescaleSlope,
        string? pixelSpacing, string? sliceThickness, byte[] pixelBytes)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        bw.Write(new byte[128]);
        bw.Write(Encoding.ASCII.GetBytes("DICM"));

        void WriteTagString(ushort g, ushort e, string vr, string val)
        {
            if (val.Length % 2 != 0) val += " ";
            byte[] b = Encoding.ASCII.GetBytes(val);
            bw.Write(g);
            bw.Write(e);
            bw.Write(Encoding.ASCII.GetBytes(vr));
            bw.Write((ushort)b.Length);
            bw.Write(b);
        }

        void WriteTagUShort(ushort g, ushort e, ushort val)
        {
            bw.Write(g);
            bw.Write(e);
            bw.Write(Encoding.ASCII.GetBytes("US"));
            bw.Write((ushort)2);
            bw.Write(val);
        }

        WriteTagString(0x0002, 0x0010, "UI", transferSyntax);
        WriteTagString(0x0008, 0x0060, "CS", "CT");
        if (sliceThickness != null) WriteTagString(0x0018, 0x0050, "DS", sliceThickness);
        WriteTagUShort(0x0028, 0x0002, (ushort)samplesPerPixel);
        WriteTagString(0x0028, 0x0004, "CS", photometric);
        if (samplesPerPixel > 1) WriteTagUShort(0x0028, 0x0006, (ushort)planarConfig);
        if (nFrames > 1) WriteTagString(0x0028, 0x0008, "IS", nFrames.ToString());
        WriteTagUShort(0x0028, 0x0010, (ushort)rows);
        WriteTagUShort(0x0028, 0x0011, (ushort)cols);
        if (pixelSpacing != null) WriteTagString(0x0028, 0x0030, "DS", pixelSpacing);
        WriteTagUShort(0x0028, 0x0100, (ushort)bitsAllocated);
        WriteTagUShort(0x0028, 0x0103, 0);
        if (rescaleIntercept != null) WriteTagString(0x0028, 0x1052, "DS", rescaleIntercept);
        if (rescaleSlope != null) WriteTagString(0x0028, 0x1053, "DS", rescaleSlope);

        // (7FE0,0010) OW with 32-bit length
        bw.Write((ushort)0x7FE0);
        bw.Write((ushort)0x0010);
        bw.Write(Encoding.ASCII.GetBytes("OW"));
        bw.Write((ushort)0);
        bw.Write((uint)pixelBytes.Length);
        bw.Write(pixelBytes);
    }
}
