using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class Phase7InteractiveAnalysisTests
{
    [TestCase("LUT_Editor LutColorPanel and Recorder suspend/resume manipulate and restore LUTs")]
    public static void LutEditorAndRecorderWork()
    {
        bool prevRecord = Recorder.OnRecord;
        try
        {
            Recorder.setRecording(true);
            TestAssert.True(Recorder.OnRecord);
            Recorder.suspendRecording();
            TestAssert.True(!Recorder.OnRecord);
            Recorder.resumeRecording();
            TestAssert.True(Recorder.OnRecord);

            var bp = new ByteProcessor(4, 4);
            var imp = new ImagePlus("lut-edit", bp);
            var panel = new LutColorPanel(imp);
            TestAssert.Equal(256, panel.getMapSize());

            panel.invert();
            TestAssert.Equal((byte)255, panel.getReds()[0]);
            TestAssert.Equal((byte)0, panel.getReds()[255]);
            var icm = (IndexColorModel)imp.getChannelProcessor().getColorModel();
            TestAssert.Equal(255, icm.getRed(0));

            panel.cancelLUT();
            TestAssert.Equal((byte)0, panel.getReds()[0]);
            TestAssert.Equal((byte)255, panel.getReds()[255]);

            panel.colorRamp(0, 10, Color.FromArgb(0, 0, 0), Color.FromArgb(110, 0, 0));
            TestAssert.Equal((byte)100, panel.getReds()[10]);
            TestAssert.True(panel.getReds()[5] == 50);

            panel.resizeTo(64, "Interpolation");
            TestAssert.Equal(64, panel.getMapSize());
            panel.applyLUT();
            icm = (IndexColorModel)imp.getChannelProcessor().getColorModel();
            TestAssert.Equal(256, icm.getMapSize());

            panel.resizeTo(32, "Replication");
            TestAssert.Equal(32, panel.getMapSize());
            panel.resizeTo(64, "Spline Fitting");
            TestAssert.Equal(64, panel.getMapSize());
        }
        finally
        {
            Recorder.setRecording(prevRecord);
        }
    }

    [TestCase("CalibrationBar adds |CB| overlay and renders Separate Image CBar")]
    public static void CalibrationBarOverlayAndSeparateImage()
    {
        try
        {
            var bp = new ByteProcessor(160, 160);
            for (int y = 0; y < 160; y++)
                for (int x = 0; x < 160; x++)
                    bp.set(x, y, Math.Min(255, x + y / 2));

            var imp = new ImagePlus("cb-src", bp);
            imp.setDisplayRange(0, 255);

            IJ.run(imp, "Calibration Bar...", "location=[Upper Right] fill=White label=Black number=5 decimal=0 font=12 zoom=1 overlay");
            Overlay ov = imp.getOverlay();
            TestAssert.True(ov != null && ov.isCalibrationBar(),
                $"Expected calibration bar overlay (ov={(ov == null ? "null" : $"size={ov.size()},isCB={ov.isCalibrationBar()}")})");
            TestAssert.True(ov!.getIndex("|CB|") >= 0, "Expected |CB| ROI items");

            WindowManager.setTempCurrentImage(imp);
            IJ.run("Calibration Bar...", "location=[Separate Image] fill=White label=Black number=3 decimal=0 font=10 zoom=1");
            ImagePlus cbar = WindowManager.getTempCurrentImage();
            TestAssert.True(cbar != null && cbar.getTitle() == "CBar" && cbar.getBitDepth() == 24, "Expected RGB CBar output");
        }
        finally
        {
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("SurfacePlotter generates shaded 3D surface plot with axes via API and IJ.run")]
    public static void SurfacePlotterGeneratesPlot()
    {
        try
        {
            var bp = new ByteProcessor(32, 32);
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    double dx = x - 16.0;
                    double dy = y - 16.0;
                    int val = (int)Math.Round(200.0 * Math.Exp(-(dx * dx + dy * dy) / 32.0));
                    bp.set(x, y, val);
                }
            }
            var imp = new ImagePlus("gauss32", bp);
            var plotter = new SurfacePlotter();
            ImageProcessor surf = plotter.makeSurfacePlot(imp, bp);
            TestAssert.True(surf != null && surf.getWidth() > 100 && surf.getHeight() > 100, "Expected non-trivial surface plot dimensions");
            var stats = surf!.getStats();
            TestAssert.True(stats.stdDev > 1.0, "Expected surface plot image to contain shaded geometry and axes");

            WindowManager.setTempCurrentImage(imp);
            IJ.run("Surface Plot...", "polygon=50 shade draw_axis");
            ImagePlus outImp = WindowManager.getTempCurrentImage();
            TestAssert.True(outImp != null && outImp.getTitle() == "Surface Plot", "Expected Surface Plot output image");
        }
        finally
        {
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("GelAnalyzer selects lanes plots profiles outlines lanes and computes peak percentages")]
    public static void GelAnalyzerWorkflowWorks()
    {
        ResultsTable rt = Analyzer.getResultsTable();
        rt.reset();
        new GelAnalyzer().run("reset");
        try
        {
            var bp = new ByteProcessor(80, 80);
            bp.set(255);
            for (int y = 20; y < 30; y++)
            {
                for (int x = 15; x < 25; x++) bp.set(x, y, 40);
                for (int x = 45; x < 55; x++) bp.set(x, y, 100);
            }
            for (int y = 50; y < 60; y++)
            {
                for (int x = 15; x < 25; x++) bp.set(x, y, 80);
                for (int x = 45; x < 55; x++) bp.set(x, y, 140);
            }

            var imp = new ImagePlus("gel", bp);
            WindowManager.setTempCurrentImage(imp);

            imp.setRoi(12, 5, 16, 70);
            new GelAnalyzer().run("first");
            imp.setRoi(42, 5, 16, 70);
            new GelAnalyzer().run("next");

            TestAssert.True(imp.getOverlay() != null && imp.getOverlay().size() == 2, "Expected 2 lane ROIs in overlay");

            new GelAnalyzer().run("plot");
            ImagePlus plots = GelAnalyzer.getPlotsImage();
            PlotsCanvas canvas = GelAnalyzer.getPlotsCanvas();
            TestAssert.True(plots != null && plots.getTitle() == "Plots of gel", "Expected Plots of gel image");
            TestAssert.True(plots!.getProcessor().getMinThreshold() == 0.0, "Expected 0 threshold for wand peak selection");
            TestAssert.True(canvas != null, "Expected PlotsCanvas instance");

            new GelAnalyzer().run("draw");
            ImagePlus lanes = GelAnalyzer.getLanesImage();
            TestAssert.True(lanes != null && lanes.getTitle() == "Lanes of gel", "Expected Lanes of gel image");

            GelAnalyzer.labelWithPercentages = true;
            canvas!.recordPeak(new Rectangle(10, 10, 20, 20), 300.0);
            canvas.recordPeak(new Rectangle(40, 10, 20, 20), 100.0);
            new GelAnalyzer().run("percent");
            TestAssert.Equal(2, rt.size());
            TestAssert.True(Math.Abs(rt.getValue("Percent", 0) - 75.0) < 1e-4);
            TestAssert.True(Math.Abs(rt.getValue("Percent", 1) - 25.0) < 1e-4);

            canvas.reset();
            canvas.recordPeak(new Rectangle(10, 10, 20, 20), 600.0);
            canvas.recordPeak(new Rectangle(40, 10, 20, 20), 400.0);
            new GelAnalyzer().run("label");
            TestAssert.Equal(2, rt.size());
            TestAssert.True(Math.Abs(rt.getValue("Percent", 0) - 60.0) < 1e-4);
        }
        finally
        {
            new GelAnalyzer().run("reset");
            rt.reset();
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
        }
    }
}
