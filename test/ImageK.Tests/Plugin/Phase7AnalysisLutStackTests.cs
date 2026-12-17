using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Tests.Plugin;

internal static class Phase7AnalysisLutStackTests
{
    [TestCase("FloatArray supports dynamic growth get set removeLast trimToSize and bounds checks")]
    public static void FloatArrayCrudAndBounds()
    {
        var arr = new FloatArray(2);
        arr.add(1.5f);
        arr.add(new[] { 2.5f, 3.5f, 4.5f }, 2);
        TestAssert.Equal(3, arr.size());
        TestAssert.Equal(3.5f, arr.getLast());
        TestAssert.Equal(2.5f, arr.set(1, 9.5f));
        TestAssert.Equal(9.5f, arr.get(1));

        arr.removeLast(1);
        TestAssert.Equal(2, arr.size());
        arr.trimToSize();
        float[] copy = arr.toArray();
        TestAssert.Equal(2, copy.Length);
        TestAssert.Equal(1.5f, copy[0]);
        TestAssert.Equal(9.5f, copy[1]);

        TestAssert.Throws<ArgumentOutOfRangeException>(() => arr.get(2));
        arr.clear();
        TestAssert.Equal(0, arr.size());
    }

    [TestCase("LutApplier remaps display range via Apply LUT and LutViewer renders LUT and table")]
    public static void LutApplierAndLutViewerWork()
    {
        var bp = new ByteProcessor(3, 1, new byte[] { 50, 100, 150 }, null);
        var imp = new ImagePlus("lut-apply", bp);
        imp.setDisplayRange(50, 150);
        IJ.run(imp, "Apply LUT", "");
        TestAssert.Equal(0, bp.get(0));
        TestAssert.Equal(128, bp.get(1));
        TestAssert.Equal(255, bp.get(2));

        var viewer = new LutViewer();
        ImagePlus lutImg = viewer.createLutImage(bp);
        TestAssert.True(lutImg != null && lutImg.getWidth() > 256 && lutImg.getHeight() > 128);
        ResultsTable lutTable = LutWindow.list(bp);
        TestAssert.Equal(256, lutTable.size());
        TestAssert.Equal(255.0, lutTable.getValue("Red", 255));
    }

    [TestCase("FractalBoxCounter estimates fractal dimension near 1 for line and 2 for filled square")]
    public static void FractalBoxCounterComputesExpectedDimension()
    {
        var rt = Analyzer.getResultsTable();
        rt.reset();
        try
        {
            var lineBp = new ByteProcessor(64, 64);
            for (int x = 0; x < 64; x++)
                lineBp.set(x, 32, 255);
            var lineImp = new ImagePlus("line64", lineBp);
            IJ.run(lineImp, "Fractal Box Count...", "box=2,4,8,16 black");
            TestAssert.Equal(1, rt.size());
            double dLine = rt.getValue("D", 0);
            TestAssert.True(Math.Abs(dLine - 1.0) < 0.05, $"Expected D~1.0 for horizontal line, got {dLine}");

            var squareBp = new ByteProcessor(64, 64);
            squareBp.set(255);
            var squareImp = new ImagePlus("square64", squareBp);
            IJ.run(squareImp, "Fractal Box Count...", "box=2,4,8,16 black");
            TestAssert.Equal(2, rt.size());
            double dSquare = rt.getValue("D", 1);
            TestAssert.True(Math.Abs(dSquare - 2.0) < 0.05, $"Expected D~2.0 for solid square, got {dSquare}");
        }
        finally
        {
            rt.reset();
        }
    }

    [TestCase("LineGraphAnalyzer extracts monotone curve from dark line on bright background")]
    public static void LineGraphAnalyzerExtractsCurve()
    {
        var bp = new ByteProcessor(40, 40);
        bp.set(255);
        for (int x = 4; x < 34; x++)
        {
            int y = 30 - (x - 4) / 2;
            bp.set(x, y, 0);
        }
        var imp = new ImagePlus("graph", bp);
        Plot plot = new LineGraphAnalyzer().analyzeToPlot(imp);
        TestAssert.True(plot != null, "Expected Plot from LineGraphAnalyzer");
        float[] ys = plot!.getYValues();
        TestAssert.True(ys != null && ys.Length >= 25, $"Expected >=25 curve points, got {ys?.Length ?? 0}");
        TestAssert.True(ys![ys.Length - 1] > ys[0], $"Expected upward curve Y increase: {ys[0]} -> {ys[ys.Length - 1]}");
    }

    [TestCase("Grid creates ShapeRoi overlay named |GRID| and clears on None")]
    public static void GridCreatesAndRemovesOverlay()
    {
        var imp = new ImagePlus("grid-src", new ByteProcessor(100, 100));
        IJ.run(imp, "Grid...", "grid=Lines area=100 color=Cyan");
        Overlay ov = imp.getOverlay();
        TestAssert.True(ov != null && ov.getIndex("|GRID|") >= 0, "Expected |GRID| ROI in overlay");
        TestAssert.True(ov!.get("|GRID|") is ShapeRoi, "Expected |GRID| to be ShapeRoi");

        IJ.run(imp, "Grid...", "grid=None");
        TestAssert.True(imp.getOverlay() == null || imp.getOverlay().getIndex("|GRID|") < 0, "Expected |GRID| cleared");
    }

    [TestCase("Coordinates updates pixel scale origin and units for image and point modes")]
    public static void CoordinatesUpdatesCalibration()
    {
        var imp = new ImagePlus("coords", new ByteProcessor(10, 10));
        IJ.run(imp, "Coordinates...", "left=0 right=10 top=0 bottom=20 x_unit=mm y_unit=mm");
        Calibration cal = imp.getCalibration();
        TestAssert.Equal(1.0, cal.pixelWidth);
        TestAssert.Equal(2.0, cal.pixelHeight);
        TestAssert.Equal("mm", cal.getXUnit());
        TestAssert.Equal("mm", cal.getYUnit());

        imp.setRoi(new PointRoi(2, 4));
        IJ.run(imp, "Coordinates...", "x=10 y=20 x_unit=cm y_unit=cm");
        TestAssert.Equal("cm", cal.getXUnit());
        TestAssert.True(Math.Abs(cal.getX(2) - 10.0) < 1e-6);
        TestAssert.True(Math.Abs(cal.getY(4, 10) - 20.0) < 1e-6);
    }

    [TestCase("ChannelArranger reorders hyperstack channels and preserves composite mode")]
    public static void ChannelArrangerReordersChannels()
    {
        var stack = new ImageStack(4, 4);
        for (int c = 1; c <= 3; c++)
        {
            var bp = new ByteProcessor(4, 4);
            bp.set(c * 10);
            stack.addSlice("c" + c, bp);
        }
        var baseImp = new ImagePlus("arr-src", stack);
        var hs = HyperStackConverter.toHyperStack(baseImp, 3, 1, 1, "composite");

        ImagePlus reordered = ChannelArranger.run(hs, new[] { 3, 1, 2 });
        TestAssert.True(reordered is CompositeImage);
        TestAssert.Equal(IJ.COMPOSITE, ((CompositeImage)reordered).getMode());
        TestAssert.Equal(3, reordered.getNChannels());
        TestAssert.Equal(30, reordered.getStack().getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(10, reordered.getStack().getProcessor(2).getPixel(0, 0));
        TestAssert.Equal(20, reordered.getStack().getProcessor(3).getPixel(0, 0));
    }

    [TestCase("GroupedZProjector StackInserter StackMaker StackPlotter CircularRoiMaker RGBStackSplitter and Duplicater work")]
    public static void StackAndRoiUtilitiesWork()
    {
        // GroupedZProjector: 6 slices -> group 2 AVG -> 3 slices
        var gStack = new ImageStack(4, 4);
        int[] vals = { 10, 30, 50, 70, 90, 110 };
        for (int i = 0; i < vals.Length; i++)
        {
            var bp = new ByteProcessor(4, 4);
            bp.set(vals[i]);
            gStack.addSlice("s" + (i + 1), bp);
        }
        ImagePlus gProj = new GroupedZProjector().groupZProject(new ImagePlus("g", gStack), ZProjector.AVG_METHOD, 2);
        TestAssert.Equal(3, gProj.getStackSize());
        TestAssert.Equal(20, gProj.getStack().getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(60, gProj.getStack().getProcessor(2).getPixel(0, 0));
        TestAssert.Equal(100, gProj.getStack().getProcessor(3).getPixel(0, 0));

        // StackInserter
        var srcBp = new ByteProcessor(2, 2);
        srcBp.set(99);
        var dstStack = new ImageStack(6, 6);
        dstStack.addSlice("d1", new ByteProcessor(6, 6));
        dstStack.addSlice("d2", new ByteProcessor(6, 6));
        var dstImp = new ImagePlus("dst", dstStack);
        new StackInserter().insert(new ImagePlus("src", srcBp), dstImp, 2, 2);
        TestAssert.Equal(99, dstImp.getStack().getProcessor(1).getPixel(2, 2));
        TestAssert.Equal(99, dstImp.getStack().getProcessor(2).getPixel(3, 3));
        TestAssert.Equal(0, dstImp.getStack().getProcessor(1).getPixel(0, 0));

        // StackMaker: 2x2 montage -> 4 slices
        var montage = new ByteProcessor(4, 4);
        montage.setValue(11); montage.fill(new Roi(0, 0, 2, 2));
        montage.setValue(22); montage.fill(new Roi(2, 0, 2, 2));
        montage.setValue(33); montage.fill(new Roi(0, 2, 2, 2));
        montage.setValue(44); montage.fill(new Roi(2, 2, 2, 2));
        ImageStack unmontaged = new StackMaker().makeStack(montage, 2, 2, 0);
        TestAssert.Equal(4, unmontaged.getSize());
        TestAssert.Equal(11, unmontaged.getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(22, unmontaged.getProcessor(2).getPixel(0, 0));
        TestAssert.Equal(33, unmontaged.getProcessor(3).getPixel(0, 0));
        TestAssert.Equal(44, unmontaged.getProcessor(4).getPixel(0, 0));

        // StackPlotter
        var pStack = new ImageStack(16, 8);
        for (int i = 1; i <= 3; i++)
        {
            var bp = new ByteProcessor(16, 8);
            bp.set(i * 40);
            pStack.addSlice("p" + i, bp);
        }
        var pImp = new ImagePlus("plot-src", pStack);
        pImp.setRoi(new Line(0, 4, 15, 4));
        ImagePlus plotStack = new StackPlotter().createPlotStack(pImp);
        TestAssert.True(plotStack != null && plotStack.getStackSize() == 3);

        // CircularRoiMaker
        var cImp = new ImagePlus("circ", new ByteProcessor(50, 50));
        IJ.run(cImp, "Make Circular Selection...", "radius=10");
        Roi roi = cImp.getRoi();
        TestAssert.True(roi is OvalRoi, "Expected OvalRoi from CircularRoiMaker");
        Rectangle bounds = roi.getBounds();
        TestAssert.Equal(20, bounds.Width);
        TestAssert.Equal(20, bounds.Height);

        // RGBStackSplitter & Duplicater
        var rgbStack = new ImageStack(2, 2);
        var cp = new ColorProcessor(2, 2);
        cp.setColor(Color.FromArgb(12, 34, 56));
        cp.fill();
        rgbStack.addSlice("rgb", cp);
        var splitter = new RGBStackSplitter();
        splitter.split(rgbStack, true);
        TestAssert.Equal(12, splitter.red.getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(34, splitter.green.getProcessor(1).getPixel(0, 0));
        TestAssert.Equal(56, splitter.blue.getProcessor(1).getPixel(0, 0));

        ImagePlus subDup = new Duplicater().duplicateSubstack(gProj, "subdup", 2, 3);
        TestAssert.Equal("subdup", subDup.getTitle());
        TestAssert.Equal(2, subDup.getStackSize());
        TestAssert.Equal(60, subDup.getStack().getProcessor(1).getPixel(0, 0));
    }
}
