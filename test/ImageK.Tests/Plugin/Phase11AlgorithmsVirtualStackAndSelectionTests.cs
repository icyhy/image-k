using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using ImageK;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class Phase11AlgorithmsVirtualStackAndSelectionTests
{
    private static void DrawFilledDisk(ByteProcessor bp, int cx, int cy, int radius, int value)
    {
        int r2 = radius * radius;
        for (int y = Math.Max(0, cy - radius); y <= Math.Min(bp.getHeight() - 1, cy + radius); y++)
        {
            for (int x = Math.Max(0, cx - radius); x <= Math.Min(bp.getWidth() - 1, cx + radius); x++)
            {
                int dx = x - cx;
                int dy = y - cy;
                if (dx * dx + dy * dy <= r2)
                    bp.set(x, y, value);
            }
        }
    }

    [TestCase("MaximumFinder finds peaks across output modes, getMaxima polygon, and 1D arrays")]
    public static void TestMaximumFinderModesAnd1D()
    {
        var ip = new ByteProcessor(32, 32);
        ip.setColor(0);
        ip.fill();
        ip.putPixel(8, 8, 220);
        ip.putPixel(22, 20, 200);
        ip.putPixel(15, 15, 12); // below tolerance 30 when baseline is 0

        var mf = new MaximumFinder();
        Polygon poly = mf.getMaxima(ip, 30.0, false);
        TestAssert.Equal(2, poly.npoints, "getMaxima should find exactly 2 prominent maxima");

        ByteProcessor singlePts = mf.findMaxima(ip, 30.0, MaximumFinder.SINGLE_POINTS, false);
        TestAssert.Equal(255, singlePts.getPixel(8, 8), "SINGLE_POINTS should mark (8,8)");
        TestAssert.Equal(255, singlePts.getPixel(22, 20), "SINGLE_POINTS should mark (22,20)");
        TestAssert.Equal(0, singlePts.getPixel(15, 15), "SINGLE_POINTS should suppress low bump");

        // Flat plateau tolerance test
        var plateau = new ByteProcessor(20, 20);
        for (int y = 6; y <= 9; y++)
            for (int x = 6; x <= 9; x++)
                plateau.putPixel(x, y, 200);
        ByteProcessor inTol = mf.findMaxima(plateau, 10.0, MaximumFinder.IN_TOLERANCE, false);
        TestAssert.Equal(255, inTol.getPixel(7, 7), "IN_TOLERANCE should include plateau pixel");

        // Segmented particles mode partitions image into watershed basins
        ByteProcessor seg = mf.findMaxima(ip, 30.0, MaximumFinder.SEGMENTED, false);
        TestAssert.True(seg != null && seg.getWidth() == 32 && seg.getHeight() == 32, "SEGMENTED should return binary boundary mask");

        // LIST and COUNT via ResultsTable
        ResultsTable.getResultsTable().reset();
        mf.findMaxima(ip, 30.0, MaximumFinder.COUNT, false);
        TestAssert.Equal(2.0, ResultsTable.getResultsTable().getValue("Count", 0), "COUNT should record 2 maxima");

        ResultsTable.getResultsTable().reset();
        mf.findMaxima(ip, 30.0, MaximumFinder.LIST, false);
        TestAssert.Equal(2, ResultsTable.getResultsTable().getCounter(), "LIST should record 2 coordinate rows");

        // 1D maxima (returned sorted descending by peak intensity)
        double[] wave = { 0, 5, 10, 4, 1, 8, 12, 3, 0 };
        int[] peaks1D = MaximumFinder.findMaxima(wave, 3.0, 1);
        TestAssert.Equal(2, peaks1D.Length, "1D findMaxima should detect 2 peaks");
        TestAssert.Equal(6, peaks1D[0], "First 1D peak index (highest peak)");
        TestAssert.Equal(2, peaks1D[1], "Second 1D peak index");
    }

    [TestCase("EDM executes Distance Map, Watershed separation, Ultimate Points, and Voronoi")]
    public static void TestEdmDistanceMapWatershedVoronoiAndUep()
    {
        bool prevBlackBg = Prefs.blackBackground;
        int prevEdmOut = EDM.getOutputType();
        try
        {
            Prefs.blackBackground = true;
            var bp = new ByteProcessor(60, 40);
            bp.setColor(0);
            bp.fill();
            DrawFilledDisk(bp, 18, 20, 10, 255);
            DrawFilledDisk(bp, 34, 20, 10, 255); // touches/overlaps at x=26..28

            // Distance Map
            EDM edm = new EDM();
            FloatProcessor fEdm = edm.makeFloatEDM(bp, 0, false);
            TestAssert.True(fEdm.getPixelValue(18, 20) > 8.0f, "Center of left disk should have distance > 8");
            TestAssert.Equal(0.0f, fEdm.getPixelValue(2, 2), "Background pixel should have distance 0");

            var byteEdmIp = (ByteProcessor)bp.duplicate();
            edm.toEDM(byteEdmIp);
            TestAssert.True(byteEdmIp.getPixel(18, 20) > 8, "toEDM should populate distance values");

            // Watershed splits overlapping disks along neck around x=26
            var wsIp = (ByteProcessor)bp.duplicate();
            edm.toWatershed(wsIp);
            TestAssert.True(wsIp.getPixel(18, 20) == 255 && wsIp.getPixel(34, 20) == 255, "Watershed preserves centers");
            TestAssert.Equal(0, wsIp.getPixel(26, 20), "Watershed should cut the neck at x=26");

            // Ultimate Points & Voronoi via PlugInFilterRunner
            EDM.setOutputType(EDM.BYTE_OVERWRITE);
            var uepImp = new ImagePlus("UEP", (ByteProcessor)bp.duplicate());
            var uepEdm = new EDM();
            new PlugInFilterRunner(uepEdm, "Ultimate Points", "points");
            if (uepEdm.setup("points", uepImp) != BasePlugInFilter.DONE)
            {
                uepEdm.run(uepImp.getProcessor());
                uepEdm.setup("final", uepImp);
            }
            TestAssert.True(uepImp.getProcessor().getPixel(18, 20) > 0 || uepImp.getProcessor().getStatistics().max > 0, "Ultimate Points should mark peak radius");

            var vorImp = new ImagePlus("VoronoiSrc", (ByteProcessor)bp.duplicate());
            var vorEdm = new EDM();
            if (vorEdm.setup("voronoi", vorImp) != BasePlugInFilter.DONE)
            {
                vorEdm.run(vorImp.getProcessor());
                vorEdm.setup("final", vorImp);
            }
            TestAssert.True(vorImp.getProcessor().getStatistics().max > 0, "Voronoi output should draw boundary lines");
        }
        finally
        {
            Prefs.blackBackground = prevBlackBg;
            EDM.setOutputType(prevEdmOut);
        }
    }

    [TestCase("FileInfoVirtualStack reads multi-slice TIFF lazily, FileSaver.saveAsZip + Opener.openZip round-trip TIFF and ROIs")]
    public static void TestFileInfoVirtualStackAndZipRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "ImageK_Phase11_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // Build 3-slice TIFF stack
            var stack = new ImageStack(16, 12);
            for (int s = 1; s <= 3; s++)
            {
                var p = new ByteProcessor(16, 12);
                p.set(s, s, s * 40);
                stack.addSlice($"Slice-{s}", p);
            }
            var stackImp = new ImagePlus("VirtualSrc", stack);
            string tiffPath = Path.Combine(tempDir, "multi.tif");
            TestAssert.True(new FileSaver(stackImp).saveAsTiffStack(tiffPath), "saveAsTiffStack should succeed");

            // Open via FileInfoVirtualStack
            ImagePlus vImp = FileInfoVirtualStack.openVirtual(tiffPath);
            TestAssert.True(vImp != null, "openVirtual should open multi-page TIFF");
            var fivs = vImp!.getStack() as FileInfoVirtualStack;
            TestAssert.True(fivs != null, "Stack should be FileInfoVirtualStack");
            TestAssert.Equal(3, fivs!.getSize(), "Virtual stack slice count");
            TestAssert.Equal(16, fivs.getWidth(), "Virtual stack width");
            TestAssert.Equal(12, fivs.getHeight(), "Virtual stack height");
            TestAssert.Equal(80, fivs.getProcessor(2).getPixel(2, 2), "Slice 2 pixel mismatch");
            TestAssert.True(fivs.getDirectory() != null && fivs.getFileName(1) != null, "Directory and slice filename should be non-null");

            fivs.deleteSlice(2);
            TestAssert.Equal(2, fivs.getSize(), "deleteSlice should remove virtual slice");
            TestAssert.Equal(120, fivs.getProcessor(2).getPixel(3, 3), "Original slice 3 becomes slice 2");

            // FileSaver.saveAsZip + Opener.openZip round-trip for TIFF
            string zipTiffPath = Path.Combine(tempDir, "stack.zip");
            TestAssert.True(new FileSaver(stackImp).saveAsZip(zipTiffPath), "saveAsZip should succeed");
            ImagePlus? reopened = new Opener().openZip(zipTiffPath);
            TestAssert.True(reopened != null, "openZip should reopen zipped TIFF");
            TestAssert.Equal(3, reopened!.getStackSize(), "Reopened zipped TIFF should have 3 slices");
            TestAssert.Equal(120, reopened.getStack().getProcessor(3).getPixel(3, 3), "Zipped slice 3 pixel value");

            // Opener.openZip for multi-ROI zip
            string roiZipPath = Path.Combine(tempDir, "rois.zip");
            byte[] r1 = RoiEncoder.saveAsByteArray(new Roi(1, 2, 5, 6));
            byte[] r2 = RoiEncoder.saveAsByteArray(new OvalRoi(3, 4, 6, 6));
            using (var fs = File.Create(roiZipPath))
            using (var za = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var e1 = za.CreateEntry("rect.roi");
                using (var s = e1.Open()) s.Write(r1, 0, r1.Length);
                var e2 = za.CreateEntry("oval.roi");
                using (var s = e2.Open()) s.Write(r2, 0, r2.Length);
            }
            RoiManager.getInstance2()?.reset();
            new Opener().openZip(roiZipPath);
            RoiManager? rm = RoiManager.getInstance2();
            TestAssert.True(rm != null && rm.getCount() == 2, "openZip with .roi entries should populate RoiManager");
            rm?.reset();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("RoiEnlarger, Selection (createMask/makeBand/fitCircle), Duplicator, Scaler, Colors, and Clipboard work end-to-end")]
    public static void TestRoiEnlargerSelectionDuplicatorScalerColorsAndClipboard()
    {
        bool prevBlackBg = Prefs.blackBackground;
        try
        {
            Prefs.blackBackground = true;

            // RoiEnlarger rectangle + polygon enlarge/shrink
            Roi rect = new Roi(10, 10, 10, 10);
            Roi enlargedRect = RoiEnlarger.enlarge(rect, 3);
            TestAssert.Equal(new Rectangle(7, 7, 16, 16), enlargedRect.getBounds(), "Rect enlarge +3px");
            Roi shrunkRect = RoiEnlarger.enlarge(enlargedRect, -2);
            TestAssert.Equal(new Rectangle(9, 9, 12, 12), shrunkRect.getBounds(), "Rect shrink -2px");

            Roi poly = new PolygonRoi(new[] { 15, 35, 35, 15 }, new[] { 15, 15, 35, 35 }, 4, Roi.POLYGON);
            Roi polyBigger = RoiEnlarger.enlarge(poly, 4);
            TestAssert.True(polyBigger.getBounds().Width >= 26, "Polygon enlarge should grow width");
            Roi polySmaller = RoiEnlarger.enlarge(poly, -3);
            TestAssert.True(polySmaller.getBounds().Width <= 16, "Polygon shrink should shrink width");

            // Selection: fitCircle, makeBand, createMask
            var imp = new ImagePlus("SelTest", new ByteProcessor(64, 64));
            Roi tri = new PolygonRoi(new[] { 20, 40, 30 }, new[] { 30, 30, 20 }, 3, Roi.POLYGON);
            imp.setRoi(tri);
            WindowManager.setTempCurrentImage(imp);
            new Selection().run("circle");
            TestAssert.True(imp.getRoi() is OvalRoi, "Fit Circle should produce OvalRoi");

            imp.setRoi(new Roi(20, 20, 16, 16));
            Macro.setOptions("band=4");
            new Selection().run("band");
            Macro.setOptions(null);
            TestAssert.True(imp.getRoi() is ShapeRoi, "Make Band should produce ring ShapeRoi");
            TestAssert.True(imp.getRoi().getBounds().Width > 16, "Band outer width should exceed inner ROI");

            // Selection createMask via macro-safe Overlay/Roi call
            imp.setRoi(new Roi(10, 10, 12, 12));
            ByteProcessor roiMask = imp.createRoiMask();
            TestAssert.Equal(255, roiMask.getPixel(12, 12), "ROI mask interior should be 255");
            TestAssert.Equal(0, roiMask.getPixel(2, 2), "ROI mask exterior should be 0");

            // Duplicator hyperstack subset + overlay crop (CZT slice ordering)
            var hsStack = new ImageStack(30, 30);
            for (int z = 1; z <= 3; z++)
                for (int c = 1; c <= 2; c++)
                {
                    var bp = new ByteProcessor(30, 30);
                    bp.setValue(c * 10 + z);
                    bp.fill();
                    hsStack.addSlice($"c{c}z{z}", bp);
                }
            var hsImp = new ImagePlus("HS", hsStack);
            hsImp.setDimensions(2, 3, 1);
            hsImp.setRoi(new Roi(5, 5, 10, 10));
            var ov = new Overlay(new Roi(6, 6, 4, 4));
            hsImp.setOverlay(ov);
            ImagePlus dup = new Duplicator().run(hsImp, 2, 2, 2, 3, 1, 1);
            TestAssert.Equal(10, dup.getWidth(), "Duplicator cropped width");
            TestAssert.Equal(2, dup.getStackSize(), "Duplicator channel 2 slices 2-3 => 2 slices");
            TestAssert.Equal(22, dup.getStack().getProcessor(1).getPixel(0, 0), "Duplicator hyperstack slice pixel");
            TestAssert.True(dup.getOverlay() != null && dup.getOverlay().size() == 1, "Duplicator crops overlay");

            // Scaler overlay propagation + Clipboard internal copy/paste
            ImagePlus scaled = Scaler.resize(hsImp, 20, 20, 1, "bilinear");
            TestAssert.Equal(20, scaled.getWidth(), "Scaler width");
            TestAssert.True(scaled.getOverlay() != null && scaled.getOverlay().size() == 1, "Scaler scales overlay");

            var cbImp = new ImagePlus("ClipSrc", new ByteProcessor(20, 20));
            cbImp.getProcessor().set(5, 5, 177);
            cbImp.setRoi(new Roi(4, 4, 6, 6));
            cbImp.copy(false);
            TestAssert.True(ImagePlus.getClipboard() != null, "Internal clipboard should store copied ROI");
            TestAssert.Equal(177, ImagePlus.getClipboard().getProcessor().getPixel(1, 1), "Internal clipboard pixel mismatch");

            // Colors plugin helpers
            TestAssert.Equal(0xff, Colors.getRed("#ff8040"), "Colors.getRed");
            TestAssert.Equal(0x80, Colors.getGreen("#ff8040"), "Colors.getGreen");
            TestAssert.Equal(0x40, Colors.getBlue("#ff8040"), "Colors.getBlue");
            TestAssert.Equal(Color.FromArgb(255, 18, 52, 86), Colors.hexToColor("123456"), "Colors.hexToColor");
            TestAssert.Equal(Color.FromArgb(128, 18, 52, 86), Colors.hexToColor2("#80123456"), "Colors.hexToColor2");
            TestAssert.Equal(Color.Red.ToArgb(), Colors.toColor("red").ToArgb(), "Colors.toColor");
            TestAssert.True(Colors.wavelengthToColor(532).G > 180, "532nm should map to bright green");
        }
        finally
        {
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
            Prefs.blackBackground = prevBlackBg;
        }
    }
}
