using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class CompositeAndPanelsTests
{
    [TestCase("CompositeImage Sum/Max modes Channels active toggle CompositeConverter and RGBStackConverter")]
    public static void CompositeImageModesChannelsAndRgbConversion()
    {
        var stack = new ImageStack(16, 16);
        var ch1 = new ByteProcessor(16, 16);
        var ch2 = new ByteProcessor(16, 16);
        var ch3 = new ByteProcessor(16, 16);
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                if (x < 8) ch1.set(x, y, 200);
                if (y < 8) ch2.set(x, y, 150);
                ch3.set(x, y, 100);
            }
        }
        ch1.setMinAndMax(0, 255);
        ch2.setMinAndMax(0, 255);
        ch3.setMinAndMax(0, 255);
        stack.addSlice("Red", ch1);
        stack.addSlice("Green", ch2);
        stack.addSlice("Blue", ch3);

        var baseImp = new ImagePlus("multi3", stack);
        baseImp.setDimensions(3, 1, 1);
        var ci = new CompositeImage(baseImp, IJ.COMPOSITE);
        TestAssert.True(ci.isComposite());
        TestAssert.Equal(3, ci.getNChannels());
        TestAssert.Equal(3, ci.getLuts().Length);
        TestAssert.Equal(768, ci.getChannelLut(1).getBytes().Length);

        var rendered = new ColorProcessor(ci.getImage());
        Color topLeft = rendered.getColor(2, 2);
        TestAssert.Equal(200, topLeft.R);
        TestAssert.Equal(150, topLeft.G);
        TestAssert.Equal(100, topLeft.B);

        // Toggle Channel 2 off via Channels dialog controller
        WindowManager.setTempCurrentImage(ci);
        var channelsDlg = new Channels();
        try
        {
            channelsDlg.setChannelActive(1, false);
            var renderedNoGreen = new ColorProcessor(ci.getImage());
            Color cNoG = renderedNoGreen.getColor(2, 2);
            TestAssert.Equal(200, cNoG.R);
            TestAssert.Equal(0, cNoG.G);
            TestAssert.Equal(100, cNoG.B);

            channelsDlg.setChannelActive(1, true);
        }
        finally
        {
            channelsDlg.close();
            WindowManager.setTempCurrentImage(null);
        }

        // Composite Max vs Sum on two white-LUT channels (180 + 120 -> Sum clips at 255, Max = 180)
        var wStack = new ImageStack(8, 8);
        var w1 = new ByteProcessor(8, 8); w1.setValue(180); w1.fill(); w1.setMinAndMax(0, 255);
        var w2 = new ByteProcessor(8, 8); w2.setValue(120); w2.fill(); w2.setMinAndMax(0, 255);
        wStack.addSlice("c1", w1);
        wStack.addSlice("c2", w2);
        var wImp = new ImagePlus("white2", wStack);
        wImp.setDimensions(2, 1, 1);
        var wCi = new CompositeImage(wImp, IJ.COMPOSITE);
        wCi.setChannelLut(LUT.createLutFromColor(Color.White), 1);
        wCi.setChannelLut(LUT.createLutFromColor(Color.White), 2);
        wCi.updateImage();
        TestAssert.Equal(255, new ColorProcessor(wCi.getImage()).getColor(2, 2).R);

        wCi.setProp("CompositeProjection", "Max");
        wCi.updateImage();
        TestAssert.Equal(180, new ColorProcessor(wCi.getImage()).getColor(2, 2).R);

        // Convert CompositeImage to 24-bit RGB via StackConverter -> RGBStackConverter, then back via CompositeConverter
        new StackConverter(ci).convertToRGB();
        TestAssert.Equal(ImagePlus.COLOR_RGB, ci.getType());
        Color rgbPx = ((ColorProcessor)ci.getProcessor()).getColor(2, 2);
        TestAssert.Equal(200, rgbPx.R);
        TestAssert.Equal(150, rgbPx.G);
        TestAssert.Equal(100, rgbPx.B);

        ImagePlus roundTripComp = CompositeConverter.makeComposite(ci);
        TestAssert.True(roundTripComp != null && roundTripComp.isComposite());
        TestAssert.Equal(3, roundTripComp!.getNChannels());
    }

    [TestCase("ColorChooser YesNoCancelDialog HTMLDialog PasteController ColorPicker and Fitter")]
    public static void DialogsPasteControllerColorPickerAndFitter()
    {
        try
        {
            Macro.setOptions("red=15 green=140 blue=245");
            Color chosen = new ColorChooser("Pick", Color.Black, false).getColor();
            TestAssert.Equal(15, chosen.R);
            TestAssert.Equal(140, chosen.G);
            TestAssert.Equal(245, chosen.B);

            Macro.setOptions("yes");
            var yncYes = new YesNoCancelDialog(null, "Confirm", "Proceed?");
            TestAssert.True(yncYes.yesPressed() && !yncYes.cancelPressed());

            Macro.setOptions("cancel");
            var yncCancel = new YesNoCancelDialog(null, "Confirm", "Proceed?");
            TestAssert.True(yncCancel.cancelPressed() && !yncCancel.yesPressed());
        }
        finally
        {
            Macro.setOptions(null);
        }

        string plainHelp = HTMLDialog.FormatHtmlAsText(Channels.help);
        TestAssert.True(plainHelp.Contains("Composite Display Modes") && !plainHelp.Contains("<h1>"));

        int prevPaste = Roi.getCurrentPasteMode();
        var pc = new PasteController();
        try
        {
            pc.selectPasteMode("Difference");
            TestAssert.Equal(Blitter.DIFFERENCE, Roi.getCurrentPasteMode());
            pc.selectPasteMode("Add");
            TestAssert.Equal(Blitter.ADD, Roi.getCurrentPasteMode());
            pc.selectPasteMode("Copy");
            TestAssert.Equal(Blitter.COPY, Roi.getCurrentPasteMode());
        }
        finally
        {
            Roi.setPasteMode(prevPaste);
            pc.close();
        }

        Color savedFg = ToolBar.getForegroundColor();
        Color savedBg = ToolBar.getBackgroundColor();
        var cp = new ColorPicker();
        try
        {
            // Solid red block is at (55..76, ybase+32..ybase+47)
            cp.clickAt(60, ColorPicker.ybase + 36);
            TestAssert.Equal(255, ToolBar.getForegroundColor().R);
            TestAssert.Equal(0, ToolBar.getForegroundColor().G);
            TestAssert.Equal(0, ToolBar.getForegroundColor().B);

            // Reset button at (88, ybase+298) -> White fg, Black bg
            cp.clickAt(90, ColorPicker.ybase + 298);
            TestAssert.Equal(255, ToolBar.getForegroundColor().R);
            TestAssert.Equal(0, ToolBar.getBackgroundColor().R);

            // Flipper at (90, ybase+274) -> swaps fg and bg
            cp.clickAt(90, ColorPicker.ybase + 274);
            TestAssert.Equal(0, ToolBar.getForegroundColor().R);
            TestAssert.Equal(255, ToolBar.getBackgroundColor().R);
        }
        finally
        {
            ToolBar.setForegroundColor(savedFg);
            ToolBar.setBackgroundColor(savedBg);
            cp.close();
        }

        var fitter = new Fitter();
        try
        {
            fitter.setDataText("0 1\n1 3\n2 5\n3 7\n4 9");
            TestAssert.True(fitter.doFit(CurveFitter.STRAIGHT_LINE));
            TestAssert.True(fitter.getCurveFitter().getFitGoodness() > 0.99999);

            var srcBp = new ByteProcessor(4, 4);
            srcBp.set(1, 1, 10);
            ImagePlus transformed = fitter.applyFunction(new ImagePlus("src", srcBp));
            TestAssert.True(transformed != null);
            TestAssert.True(Math.Abs(transformed!.getProcessor().getf(1, 1) - 21f) < 1e-3f);
        }
        finally
        {
            fitter.close();
        }
    }

    [TestCase("ThresholdAdjuster auto/apply and ColorThresholder ROI sample/select Lab/YUV")]
    public static void ThresholdAdjusterAndColorThresholderOperations()
    {
        var bp = new ByteProcessor(32, 32);
        bp.setValue(20);
        bp.fill();
        bp.setValue(220);
        bp.fillRect(8, 8, 12, 12);
        var grayImp = new ImagePlus("bimodal", bp);

        WindowManager.setTempCurrentImage(grayImp);
        var ta = new ThresholdAdjuster();
        try
        {
            ThresholdAdjuster.setMethod("Otsu");
            IJ.setAutoThreshold(grayImp, "Otsu dark");
            double minT = grayImp.getProcessor().getMinThreshold();
            double maxT = grayImp.getProcessor().getMaxThreshold();
            TestAssert.True(minT > 20 && minT <= 220 && maxT == 255, $"Unexpected Otsu threshold: {minT}..{maxT}");

            bool saveBlackBg = Prefs.blackBackground;
            Prefs.blackBackground = true;
            try
            {
                ta.apply(grayImp);
                TestAssert.Equal(0, grayImp.getProcessor().get(2, 2));
                TestAssert.Equal(255, grayImp.getProcessor().get(12, 12));
            }
            finally
            {
                Prefs.blackBackground = saveBlackBg;
            }
        }
        finally
        {
            ta.close();
            WindowManager.setTempCurrentImage(null);
        }

        // ColorThresholder: Red square at (6..15, 6..15), Blue square at (20..27, 20..27)
        var rgbProc = new ColorProcessor(32, 32);
        rgbProc.setColor(Color.Black);
        rgbProc.fill();
        rgbProc.setColor(Color.Red);
        rgbProc.fillRect(6, 6, 10, 10);
        rgbProc.setColor(Color.Blue);
        rgbProc.fillRect(20, 20, 8, 8);
        var rgbImp = new ImagePlus("rgbShapes", rgbProc);

        WindowManager.setTempCurrentImage(rgbImp);
        var ct = new ColorThresholder();
        try
        {
            ct.setColorSpace(ColorThresholder.RGB);
            rgbImp.setRoi(new Roi(8, 8, 6, 6));
            ct.sampleFromRoi(rgbImp);
            Roi sel = ct.selectOn(rgbImp);
            TestAssert.True(sel != null);
            TestAssert.True(sel!.contains(10, 10), "Expected Red square pixel inside selection");
            TestAssert.True(!sel.contains(23, 23), "Expected Blue square pixel outside selection");

            byte[] L = new byte[1024], a = new byte[1024], b = new byte[1024];
            ColorThresholder.getLab(rgbImp.getProcessor(), L, a, b);
            TestAssert.True((L[10 * 32 + 10] & 0xff) > (L[0] & 0xff));

            ImageProcessor yuvProc = rgbImp.getProcessor().duplicate();
            ColorThresholder.RGBtoYUV(yuvProc);
            TestAssert.True(yuvProc.getPixel(10, 10) != yuvProc.getPixel(23, 23));
        }
        finally
        {
            ct.close();
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("SyncWindows synchronizes hyperstack C/Z/T navigation calibrated coordinates and cursor overlay")]
    public static void SyncWindowsSynchronizesHyperstackCoordsAndCursor()
    {
        ImagePlus hs1 = IJ.createHyperStack("hs1.tif", 32, 32, 2, 4, 3, 8);
        ImagePlus hs2 = IJ.createHyperStack("hs2.tiff", 32, 32, 2, 4, 3, 8);

        var sw = new SyncWindows();
        try
        {
            sw.syncImages(hs1, hs2);
            TestAssert.Equal(0, sw.getIndexOfImage(hs1));
            TestAssert.Equal("hs1", sw.getImageTitleFromVector(0));
            TestAssert.Equal("hs2", sw.getImageTitleFromVector(1));

            sw.displayChanged(new DisplayChangeEvent(hs1, DisplayChangeEvent.CHANNEL, 2));
            TestAssert.Equal(2, hs2.getChannel());

            sw.displayChanged(new DisplayChangeEvent(hs1, DisplayChangeEvent.Z, 3));
            TestAssert.Equal(3, hs2.getSlice());

            sw.displayChanged(new DisplayChangeEvent(hs1, DisplayChangeEvent.T, 2));
            TestAssert.Equal(2, hs2.getFrame());

            var cal1 = new Calibration { pixelWidth = 0.5, pixelHeight = 0.5 };
            var cal2 = new Calibration { pixelWidth = 1.0, pixelHeight = 2.0 };
            Point mapped = SyncWindows.mapCalibratedPoint(cal1, cal2, 20.0, 40.0);
            TestAssert.Equal(10, mapped.X);
            TestAssert.Equal(10, mapped.Y);

            sw.drawSyncCursor(hs2, 16, 16);
            TestAssert.True(hs2.getOverlay() != null && hs2.getOverlay().size() == 1);
            TestAssert.True(hs2.getOverlay().get(0).isCursor());

            sw.setCursor(hs2, null);
            TestAssert.Equal(0, hs2.getOverlay().size());
        }
        finally
        {
            sw.close();
        }
    }

    [TestCase("ImagePlus.getStatistics returns valid 256-bin histogram for 8-bit 16-bit and 32-bit images")]
    public static void ImagePlusGetStatisticsReturnsValidHistogram()
    {
        var imp8 = new ImagePlus("u8", new ByteProcessor(4, 4, new byte[]
        {
            0, 10, 20, 30,
            40, 50, 60, 70,
            80, 90, 100, 110,
            120, 130, 140, 200
        }));
        var stats8 = imp8.getStatistics();
        TestAssert.True(stats8 != null && stats8.Histogram != null && stats8.Histogram.Length == 256);
        TestAssert.Equal(0.0, stats8!.min);
        TestAssert.Equal(200.0, stats8.max);

        var imp16 = new ImagePlus("u16", new ShortProcessor(2, 2, new short[] { 9000, 10000, 12000, 16000 }, null));
        var stats16 = imp16.getStatistics();
        TestAssert.True(stats16 != null && stats16.Histogram != null && stats16.Histogram.Length == 256);
        TestAssert.Equal(9000.0, stats16!.min);
        TestAssert.Equal(16000.0, stats16.max);

        var imp32 = new ImagePlus("f32", new FloatProcessor(2, 2, new float[] { -1.5f, 0.5f, 2.5f, 4.5f }));
        var stats32 = imp32.getStatistics();
        TestAssert.True(stats32 != null && stats32.Histogram != null && stats32.Histogram.Length == 256);
        TestAssert.Equal(-1.5, stats32!.min);
        TestAssert.Equal(4.5, stats32.max);
    }

    [TestCase("ContrastAdjuster opens and adjusts 16-bit TIFF 8-bit and flat images without crashing")]
    public static void ContrastAdjusterHandlesSixteenBitTiffEightBitAndFlatImages()
    {
        // 1) Synthetic 16-bit TIFF stack (with outlier and saved display range [9026, 16123])
        var stack16 = new ImageStack(8, 8);
        var px16 = new short[64];
        for (int i = 0; i < px16.Length; i++)
            px16[i] = (short)(9026 + (i * 110) % 7000);
        px16[63] = unchecked((short)48269);
        stack16.addSlice("s1", new ShortProcessor(8, 8, px16, null));
        var imp16 = new ImagePlus("bc_16bit", stack16);
        imp16.setDisplayRange(9026.0, 16123.0);
        ExerciseContrastAdjusterOnImage(imp16, testAutoReset: true);

        // 2) Real test-data/Substack (1-200).tif if present
        string? sampleTiff = FindRepoTestDataFile("Substack (1-200).tif");
        if (sampleTiff != null)
        {
            var sampleImp = IJ.openImage(sampleTiff);
            TestAssert.True(sampleImp != null, "Expected Substack (1-200).tif to open.");
            ExerciseContrastAdjusterOnImage(sampleImp!, testAutoReset: true);
        }

        // 3) 8-bit image (tests TrackBar Maximum when newSliderRange == 256 == sliderRange)
        var px8 = new byte[64];
        for (int i = 0; i < px8.Length; i++)
            px8[i] = (byte)(i * 4);
        var imp8 = new ImagePlus("bc_8bit", new ByteProcessor(8, 8, px8));
        ExerciseContrastAdjusterOnImage(imp8, testAutoReset: false);

        // 4) Flat all-zero 16-bit image (tests defaultMin == defaultMax == 0 guard in ContrastPlot/ContrastAdjuster)
        var flatImp = new ImagePlus("bc_flat", new ShortProcessor(8, 8, new short[64], null));
        ExerciseContrastAdjusterOnImage(flatImp, testAutoReset: true);
    }

    private static void ExerciseContrastAdjusterOnImage(ImagePlus imp, bool testAutoReset)
    {
        WindowManager.setTempCurrentImage(imp);
        var ca = new ContrastAdjuster();
        try
        {
            ca.run("");
            Application.DoEvents();
            TestAssert.True(!ca.IsDisposed, "ContrastAdjuster should remain open after run().");

            ContrastPlot? plot = FindChildControl<ContrastPlot>(ca);
            TestAssert.True(plot != null, "Expected ContrastPlot child control.");
            using (var bmp = new Bitmap(plot!.Width, plot.Height))
            {
                plot.DrawToBitmap(bmp, new Rectangle(0, 0, plot.Width, plot.Height));
            }

            if (testAutoReset)
            {
                double beforeMin = imp.getDisplayRangeMin();
                double beforeMax = imp.getDisplayRangeMax();

                Button? autoB = FindChildControl<Button>(ca, "AutoB");
                Button? resetB = FindChildControl<Button>(ca, "ResetB");
                TestAssert.True(autoB != null && resetB != null, "Expected AutoB and ResetB buttons.");

                autoB!.PerformClick();
                PumpEventsFor(150);

                using (var bmp2 = new Bitmap(plot.Width, plot.Height))
                {
                    plot.DrawToBitmap(bmp2, new Rectangle(0, 0, plot.Width, plot.Height));
                }

                resetB!.PerformClick();
                PumpEventsFor(150);

                using (var bmp3 = new Bitmap(plot.Width, plot.Height))
                {
                    plot.DrawToBitmap(bmp3, new Rectangle(0, 0, plot.Width, plot.Height));
                }

                TestAssert.True(imp.getDisplayRangeMax() >= imp.getDisplayRangeMin(),
                    $"Expected valid display range after Auto/Reset, got [{imp.getDisplayRangeMin()}, {imp.getDisplayRangeMax()}] (was [{beforeMin}, {beforeMax}]).");
            }
        }
        finally
        {
            if (!ca.IsDisposed)
                ca.Close();
            ca.Dispose();
            PumpEventsFor(40);
            WindowManager.setTempCurrentImage(null);
        }
    }

    private static T? FindChildControl<T>(Control root, string? name = null) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T typed && (name == null || child.Name == name))
                return typed;
            T? nested = FindChildControl<T>(child, name);
            if (nested != null)
                return nested;
        }
        return null;
    }

    private static void PumpEventsFor(int milliseconds)
    {
        var deadline = Environment.TickCount64 + milliseconds;
        while (Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        Application.DoEvents();
    }

    private static string? FindRepoTestDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "test-data", fileName);
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
