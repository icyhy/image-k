using System;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Plugin;
using ImageK.Process;
using FileInfo = ImageK.IO.FileInfo;

namespace ImageK.Tests.IO;

internal static class RawAndExportTests
{
    [TestCase("Raw save reopen and ImportDialog filename dimension guessing round-trip")]
    public static void RawSaveReopenAndImportDialogRoundTrip()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ImageKRaw_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        bool savedIntel = Prefs.intelByteOrder;
        try
        {
            Prefs.intelByteOrder = true;
            // 1. 16-bit single image saveAs("raw") + ImportDialog auto-guess + Raw.open
            var sp = new ShortProcessor(4, 3, new short[]
            {
                10, 200, 3000, unchecked((short)40000),
                50, 600, 7000, 5000,
                90, 100, 1100, 12000
            }, null);
            var imp16 = new ImagePlus("sample_4x3le", sp);
            var rawPath = Path.Combine(tempDir, "sample_4x3le.raw");
            IJ.saveAs(imp16, "raw", rawPath);
            TestAssert.True(File.Exists(rawPath), "Expected raw 16-bit file to be written.");

            FileInfo guessedFi;
            try
            {
                Macro.setOptions("image=[16-bit Unsigned] width=4 height=3 little-endian");
                guessedFi = new ImportDialog("sample_4x3le.raw", tempDir).getFileInfo();
            }
            finally
            {
                Macro.setOptions(null);
            }
            TestAssert.True(guessedFi != null);
            TestAssert.Equal(4, guessedFi!.width);
            TestAssert.Equal(3, guessedFi.height);
            TestAssert.Equal(FileInfo.GRAY16_UNSIGNED, guessedFi.fileType);

            var reopened16 = Raw.open(rawPath, guessedFi);
            TestAssert.True(reopened16 != null);
            TestAssert.Equal(40000, reopened16!.getProcessor().getPixel(3, 0));
            TestAssert.Equal(12000, reopened16.getProcessor().getPixel(3, 2));

            // 2. Multi-slice 32-bit float stack saveAs("raw") + reopen
            var fStack = new ImageStack(2, 2);
            fStack.addSlice("s1", new FloatProcessor(2, 2, new float[] { 1.25f, -2.5f, 3.75f, 10f }));
            fStack.addSlice("s2", new FloatProcessor(2, 2, new float[] { 100f, 200f, -50f, 0.5f }));
            var stackImp = new ImagePlus("fstack", fStack);
            var rawStackPath = Path.Combine(tempDir, "fstack.raw");
            IJ.saveAs(stackImp, "raw", rawStackPath);

            var stackFi = new FileInfo
            {
                fileFormat = FileInfo.RAW,
                fileType = FileInfo.GRAY32_FLOAT,
                width = 2,
                height = 2,
                nImages = 2,
                intelByteOrder = true
            };
            var reopenedStack = Raw.open(rawStackPath, stackFi);
            TestAssert.True(reopenedStack != null && reopenedStack.getStackSize() == 2);
            TestAssert.Equal(-2.5f, reopenedStack!.getStack().getProcessor(1).getf(1, 0));
            TestAssert.Equal(-50f, reopenedStack.getStack().getProcessor(2).getf(0, 1));
        }
        finally
        {
            Prefs.intelByteOrder = savedIntel;
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("StackWriter RoiWriter XYWriter and XYCoordinates export image sequences selections and coordinates")]
    public static void StackWriterRoiWriterAndCoordinateExportersWriteExpectedFiles()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ImageKExport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // 1. StackWriter exports sequence of PNGs
            var seqDir = Path.Combine(tempDir, "seq");
            Directory.CreateDirectory(seqDir);
            var st = new ImageStack(3, 2);
            st.addSlice("one", new ByteProcessor(3, 2, new byte[] { 10, 20, 30, 40, 50, 60 }, null));
            st.addSlice("two", new ByteProcessor(3, 2, new byte[] { 70, 80, 90, 100, 110, 120 }, null));
            var stImp = new ImagePlus("movie", st);
            StackWriter.save(stImp, seqDir, "format=bmp name=frame_ digits=3");
            var f0 = Path.Combine(seqDir, "frame_000.bmp");
            var f1 = Path.Combine(seqDir, "frame_001.bmp");
            TestAssert.True(File.Exists(f0) && File.Exists(f1), "Expected StackWriter to export numbered BMP sequence.");
            TestAssert.Equal(120, IJ.openImage(f1)!.getProcessor().getPixel(2, 1));

            // 2. RoiWriter via IJ.saveAs(..., "selection", ...)
            var roiImp = new ImagePlus("roi_host", new ByteProcessor(10, 10));
            roiImp.setRoi(new Roi(2, 3, 4, 5));
            var roiPath = Path.Combine(tempDir, "box.roi");
            IJ.saveAs(roiImp, "selection", roiPath);
            TestAssert.True(File.Exists(roiPath), "Expected RoiWriter to write .roi file.");
            var loadedRoi = new Opener().openRoi(roiPath);
            TestAssert.True(loadedRoi != null);
            TestAssert.Equal(2, loadedRoi!.getBounds().X);
            TestAssert.Equal(5, loadedRoi.getBounds().Height);

            // 3. XYWriter via IJ.saveAs(..., "xy Coordinates", ...)
            var xyPath = Path.Combine(tempDir, "boundary.txt");
            IJ.saveAs(roiImp, "xy Coordinates", xyPath);
            TestAssert.True(File.Exists(xyPath));
            var xyLines = File.ReadAllLines(xyPath);
            TestAssert.Equal(4, xyLines.Length);
            TestAssert.Equal("2\t3", xyLines[0]);

            // 4. XYCoordinates with area selection exports CSV pixel values
            roiImp.getProcessor().putPixel(2, 3, 99);
            roiImp.setRoi(new Roi(2, 3, 2, 1));
            var csvPath = Path.Combine(tempDir, "pixels.csv");
            IJ.run(roiImp, "Save XY Coordinates...", "save=" + csvPath);
            TestAssert.True(File.Exists(csvPath), "Expected XYCoordinates to write CSV for area ROI.");
            var csvText = File.ReadAllText(csvPath);
            TestAssert.True(csvText.Contains("99"), "Expected exported CSV to include pixel value 99.");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }
}
