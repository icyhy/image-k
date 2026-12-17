using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Plugin;
using ImageK.Process;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Tests.Plugin;

internal static class Phase8HardeningAndPlotDialogsTests
{
    [TestCase("Plot clone, makeHighResolution, and PlotDialog/PlotContentsDialog APIs work headlessly")]
    public static void TestPlotDialogsAndHighResolution()
    {
        float[] x = new float[] { 0f, 1f, 2f, 3f };
        float[] y = new float[] { 1f, 3f, 2f, 5f };
        Plot plot = new Plot("HardeningPlot", "X", "Y", x, y);
        plot.savePlotPlotProperties();
        plot.savePlotObjects();
        plot.setLimits(0, 5, 0, 10);
        plot.restorePlotProperties();
        plot.restorePlotObjects();

        Plot cloned = plot.clone();
        TestAssert.True(cloned != null, "Plot.clone should return non-null shallow copy.");

        ImagePlus hires = plot.makeHighResolution("Plot_HiRes_Test", 2.0f, true, false);
        TestAssert.True(hires != null, "Plot.makeHighResolution should produce ImagePlus.");
        TestAssert.True(hires!.getWidth() > plot.getProcessor().getWidth(), "High-res width should exceed base plot width.");
        TestAssert.True(hires.getHeight() > plot.getProcessor().getHeight(), "High-res height should exceed base plot height.");

        var pd = new PlotDialog(plot, PlotDialog.SET_RANGE);
        MethodInfo getFlagMethod = typeof(PlotDialog).GetMethod("getFlag", BindingFlags.Instance | BindingFlags.NonPublic)!;
        MethodInfo setFlagMethod = typeof(PlotDialog).GetMethod("setFlag", BindingFlags.Instance | BindingFlags.NonPublic)!;
        TestAssert.True((bool)getFlagMethod.Invoke(pd, new object[] { Plot.X_GRID | Plot.Y_GRID, Plot.X_GRID })!, "PlotDialog.getFlag should inspect bit.");
        TestAssert.Equal(Plot.Y_GRID, (int)setFlagMethod.Invoke(pd, new object[] { Plot.X_GRID | Plot.Y_GRID, Plot.X_GRID, false })!);

        var pcd = new PlotContentsDialog(plot, PlotContentsDialog.ADD_FROM_ARRAYS);
        pcd.noErrorBars();
        _ = PlotContentsDialog.tableWindowExists();
        var emptyPlotDlg = new PlotDialog(plot, PlotDialog.TEMPLATE);
        emptyPlotDlg.showDialog(null);
    }

    [TestCase("GeneralPath, Polygon, BasicStroke, and Area general polygon booleans work without NotImplementedException")]
    public static void TestJava2DGeometryAndAreaBooleans()
    {
        GeneralPath triA = new GeneralPath(GeneralPath.WIND_EVEN_ODD);
        triA.moveTo(0, 0);
        triA.lineTo(20, 0);
        triA.lineTo(10, 20);
        triA.closePath();

        TestAssert.True(triA.contains(10, 5), "Triangle interior point should be contained.");
        TestAssert.True(!triA.contains(2, 18), "Exterior point should not be contained.");
        TestAssert.True(triA.intersects(8, 8, 4, 4), "Inner rect should intersect triangle.");
        TestAssert.True(triA.contains(9, 2, 2, 2), "Small interior rect should be contained in triangle.");

        Polygon poly = new Polygon(new[] { 0, 20, 20, 0 }, new[] { 0, 0, 20, 20 }, 4);
        TestAssert.True(poly.intersects(15, 15, 10, 10), "Polygon should intersect overlapping rect.");
        TestAssert.True(poly.contains(5, 5, 10, 10), "Polygon should contain inner rect.");

        var lineClone = new Line2D.Double(1, 2, 5, 6).Clone() as Line2D.Double;
        TestAssert.True(lineClone != null && lineClone.getX2() == 5, "Line2D.Clone should duplicate coordinates.");
        var rectClone = new Rectangle2D.Double(2, 3, 4, 5).Clone() as Rectangle2D.Double;
        TestAssert.True(rectClone != null && rectClone.getWidth() == 4, "RectangularShape.Clone should duplicate bounds.");

        var stroke = new BasicStroke(4.0f, BasicStroke.CAP_SQUARE, BasicStroke.JOIN_MITER);
        Shape stroked = stroke.createStrokedShape(new Line2D.Double(2, 10, 18, 10));
        TestAssert.True(stroked.contains(10, 10), "Stroked horizontal line should contain midpoint.");
        TestAssert.True(stroked.contains(10, 11.5), "Stroked line width 4 should cover y=11.5.");
        TestAssert.True(!stroked.contains(10, 14), "Point outside stroke width should not be contained.");

        Area triArea = new Area(triA);
        Area roundRectArea = new Area(new RoundRectangle2D.Double(5, 2, 12, 12, 4, 4));
        TestAssert.True(roundRectArea.contains(11, 8), "Curved RoundRectangle2D Area construction should work.");

        Area unionArea = new Area(triArea);
        unionArea.add(roundRectArea);
        TestAssert.True(unionArea.contains(10, 17) && unionArea.contains(16, 12), "Polygon Area.add union should include both shapes.");

        Area interArea = new Area(triArea);
        interArea.intersect(roundRectArea);
        TestAssert.True(interArea.contains(10, 6) && !interArea.contains(2, 1), "Polygon Area.intersect should keep overlap only.");

        Area subArea = new Area(triArea);
        subArea.subtract(roundRectArea);
        TestAssert.True(subArea.contains(4, 1) && !subArea.contains(10, 6), "Polygon Area.subtract should exclude overlap.");

        Area xorArea = new Area(triArea);
        xorArea.exclusiveOr(roundRectArea);
        TestAssert.True(xorArea.contains(4, 1) && xorArea.contains(16, 12) && !xorArea.contains(10, 6), "Polygon Area.exclusiveOr should implement symmetric difference.");
    }

    [TestCase("ShapeRoi curves, RoiBrush, Roi rounded/enumerator, NewImage int, RoiScaler, and LutLoader work")]
    public static void TestRoiShapeRoiNewImageAndPlugins()
    {
        var curvedShapeRoi = new ShapeRoi(new RoundRectangle2D.Double(4, 4, 20, 16, 6, 6));
        TestAssert.True(curvedShapeRoi.getLength() > 0, "Curved ShapeRoi getLength should return positive length.");
        TestAssert.True(curvedShapeRoi.getMask() != null, "Curved ShapeRoi getMask should produce mask.");
        TestAssert.True(curvedShapeRoi.getRois().Length >= 1, "Curved ShapeRoi getRois should convert without NotImplementedException.");

        Roi rounded = new Roi(10, 10, 20, 20, 8);
        TestAssert.True(rounded.containsPoint(20, 20), "Rounded Roi center should be inside.");
        TestAssert.True(!rounded.containsPoint(10.1, 10.1), "Rounded corner outside arc should be excluded.");
        TestAssert.True(rounded.getMask() != null, "Rounded Roi getMask should return mask.");

        int pointCount = 0;
        foreach (Point pt in new Roi(2, 3, 3, 2).iterator())
            pointCount += pt.X >= 2 ? 1 : 0;
        TestAssert.Equal(6, pointCount);

        var line = new Line(0, 0, 10, 0);
        FloatPolygon interp = line.getInterpolatedPolygon(2.5, false);
        TestAssert.True(interp.npoints >= 4, "Line getInterpolatedPolygon should resample vertices.");

        ImagePlus brushImp = new ImagePlus("BrushTest", new ByteProcessor(40, 40));
        var brush = (RoiBrush)RuntimeHelpers.GetUninitializedObject(typeof(RoiBrush));
        MethodInfo addCircleMethod = typeof(RoiBrush).GetMethod("addCircle", BindingFlags.Instance | BindingFlags.NonPublic)!;
        MethodInfo subCircleMethod = typeof(RoiBrush).GetMethod("subtractCircle", BindingFlags.Instance | BindingFlags.NonPublic)!;
        addCircleMethod.Invoke(brush, new object[] { brushImp, 15, 15, 10 });
        addCircleMethod.Invoke(brush, new object[] { brushImp, 22, 15, 10 });
        subCircleMethod.Invoke(brush, new object[] { brushImp, 18, 15, 4 });
        TestAssert.True(brushImp.getRoi() is ShapeRoi, "RoiBrush add/subtract should produce composite ShapeRoi.");

        ImagePlus intRamp = NewImage.createIntImage("IntRamp", 16, 8, 1, NewImage.FILL_RAMP);
        ImagePlus intNoise = NewImage.createIntImage("IntNoise", 16, 8, 1, NewImage.FILL_NOISE);
        TestAssert.True(intRamp != null && intRamp.getProcessor() is IntProcessor, "createIntImage FILL_RAMP should return IntProcessor.");
        TestAssert.True(intNoise != null && intNoise.getProcessor() is IntProcessor, "createIntImage FILL_NOISE should return IntProcessor.");

        ShapeRoi baseShape = new ShapeRoi(new Roi(2, 2, 10, 8));
        Roi scaled = RoiScaler.scale(baseShape, 2.0, 2.0, false);
        TestAssert.True(scaled is ShapeRoi && scaled.getBounds().Width == 20 && scaled.getBounds().Height == 16, "RoiScaler.scale(ShapeRoi) should scale bounds 2x.");

        var lutLoader = new LutLoader();
        MethodInfo specMethod = typeof(LutLoader).GetMethod("spectrum", BindingFlags.Instance | BindingFlags.NonPublic)!;
        byte[] reds = new byte[256], greens = new byte[256], blues = new byte[256];
        int nColors = (int)specMethod.Invoke(lutLoader, new object[] { reds, greens, blues })!;
        TestAssert.Equal(256, nColors);
        TestAssert.Equal((byte)255, reds[0]);

        MethodInfo valStrMethod = typeof(ImagePlus).GetMethod("getValueAsString", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var grayImp = new ImagePlus("GrayVal", new ByteProcessor(4, 4));
        grayImp.getProcessor().set(1, 1, 123);
        string valText = (string)valStrMethod.Invoke(grayImp, new object[] { 1, 1 })!;
        TestAssert.True(valText.Contains("123"), "ImagePlus.getValueAsString should format 8-bit pixel value.");
    }

    [TestCase("RandomAccessFile, ImageReader.zipUncompress, ColorModel GetR/G/B, Opener deserialize and openFFT work")]
    public static void TestIOColorModelAndOpener()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), "imagek_raf_" + Guid.NewGuid().ToString("N") + ".bin");
        string tifFile = Path.Combine(Path.GetTempPath(), "imagek_deser_" + Guid.NewGuid().ToString("N") + ".tif");
        try
        {
            byte[] payload = new byte[] { 10, 20, 30, 40, 50 };
            File.WriteAllBytes(tempFile, payload);
            using (var raf = new RandomAccessFile(tempFile, "r"))
            {
                TestAssert.Equal(5L, raf.length());
                raf.seek(2);
                TestAssert.Equal(2L, raf.getFilePointer());
                byte[] buf = new byte[4];
                int n = raf.read(buf, 0, 4);
                TestAssert.Equal(3, n);
                TestAssert.Equal((byte)30, buf[0]);
                TestAssert.Equal((byte)50, buf[2]);
                int eof = raf.read(buf, 0, 1);
                TestAssert.Equal(-1, eof);
            }

            byte[] raw = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                using (var z = new ZLibStream(ms, CompressionMode.Compress, true))
                    z.Write(raw, 0, raw.Length);
                compressed = ms.ToArray();
            }
            var reader = new ImageReader(new IOFileInfo());
            byte[] uncompressed = reader.zipUncompress(compressed);
            TestAssert.Equal(raw.Length, uncompressed.Length);
            TestAssert.Equal(raw[9], uncompressed[9]);

            byte[] r = new byte[256], g = new byte[256], b = new byte[256];
            r[7] = 111; g[7] = 222; b[7] = 44;
            var cm = new IndexColorModel(8, 256, r, g, b);
            TestAssert.Equal((byte)111, cm.GetR(7));
            TestAssert.Equal((byte)222, cm.GetG(7));
            TestAssert.Equal((byte)44, cm.GetB(7));

            var srcImp = new ImagePlus("SerTest", new ByteProcessor(8, 8));
            srcImp.getProcessor().set(2, 2, 77);
            TestAssert.True(new FileSaver(srcImp).saveAsTiff(tifFile), "FileSaver.saveAsTiff should succeed.");
            byte[] tifBytes = File.ReadAllBytes(tifFile);
            ImagePlus? deser = new Opener().deserialize(tifBytes);
            TestAssert.True(deser != null, "Opener.deserialize should restore TIFF bytes.");
            TestAssert.Equal(77, deser!.getProcessor().get(2, 2));

            var fftSrc = new ImagePlus("FFTSrc", new FloatProcessor(16, 16));
            fftSrc.getProcessor().setf(4, 4, 255.0f);
            var fht = new FHT(fftSrc.getProcessor());
            fht.transform();
            ImagePlus psImp = new ImagePlus("FFT of FFTSrc", fht);
            psImp.setProperty("Info", "width=16\nheight=16\nbitdepth=32\n");
            MethodInfo openFftMethod = typeof(Opener).GetMethod("openFFT", BindingFlags.Instance | BindingFlags.NonPublic)!;
            ImagePlus fftOut = (ImagePlus)openFftMethod.Invoke(new Opener(), new object[] { psImp })!;
            TestAssert.True(fftOut.getProperty("FHT") is FHT, "Opener.openFFT should attach FHT property.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
            try { if (File.Exists(tifFile)) File.Delete(tifFile); } catch { }
        }
    }

    [TestCase("ImageK core library contains zero NotImplementedException occurrences")]
    public static void TestZeroNotImplementedExceptionGuard()
    {
        string dir = AppContext.BaseDirectory;
        string? repoRoot = null;
        while (!string.IsNullOrEmpty(dir))
        {
            if (Directory.Exists(Path.Combine(dir, "ImageK", "ImageK")))
            {
                repoRoot = dir;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName ?? "";
        }
        TestAssert.True(repoRoot != null, "Could not locate ImageK repository root.");
        string codeRoot = Path.Combine(repoRoot!, "ImageK", "ImageK");
        var hits = new List<string>();
        foreach (string file in Directory.EnumerateFiles(codeRoot, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            if (text.Contains("NotImplementedException", StringComparison.Ordinal))
                hits.Add(Path.GetRelativePath(codeRoot, file));
        }
        TestAssert.Equal(0, hits.Count, "Unexpected NotImplementedException found in: " + string.Join(", ", hits));
    }
}
