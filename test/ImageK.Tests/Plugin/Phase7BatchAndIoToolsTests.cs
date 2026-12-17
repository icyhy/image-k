using System;
using System.Drawing;
using System.IO;
using System.Threading;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Tests.Plugin;

internal static class Phase7BatchAndIoToolsTests
{
    private static string CreateTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "imagek-phase73-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteSolidTiff(string path, int w, int h, byte value)
    {
        var bp = new ByteProcessor(w, h);
        bp.setValue(value);
        bp.fill();
        var imp = new ImagePlus(Path.GetFileName(path), bp);
        IJ.saveAs(imp, "TIFF", path);
    }

    [TestCase("WildcardMatch and ThreadUtil support patterns, escapes, threads, and task fan-out")]
    public static void TestWildcardMatchAndThreadUtil()
    {
        var wm = new WildcardMatch();
        TestAssert.True(wm.match("CfgOptions.class", "C*.class"));
        TestAssert.True(!wm.match("CfgOptions.class", "?gOpti*c?as?"));
        TestAssert.True(wm.match("CfgOptions.class", "??gOpti*c?ass"));
        TestAssert.True(wm.match("What's this?", "What*\\?"));
        TestAssert.True(wm.match("What's this?", "What*?"));
        TestAssert.True(wm.match("A \\ backslash", "*\\\\?back*"));
        TestAssert.True(!wm.match("a", "??"));
        TestAssert.True(!wm.match("abc", "ABC"));

        wm.setCaseSensitive(false);
        TestAssert.True(wm.match("abc", "ABC"));
        wm.setWildcardChars('#', '%');
        TestAssert.Equal('#', wm.getSingleWildcardChar());
        TestAssert.Equal('%', wm.getMultipleWildcardChar());
        TestAssert.True(wm.match("item_04.tif", "item_##.%"));

        TestAssert.True(ThreadUtil.getNbCpus() >= 1);
        Thread[] threads = ThreadUtil.createThreadArray(3);
        int sum = 0;
        object gate = new object();
        for (int i = 0; i < threads.Length; i++)
        {
            int val = i + 1;
            threads[i] = new Thread(() =>
            {
                lock (gate) sum += val;
            });
        }
        ThreadUtil.startAndJoin(threads);
        TestAssert.Equal(6, sum);

        var single = ThreadUtil.startAndJoin(new Func<int>[] { () => 42 });
        TestAssert.Equal(42, single[0].Result);

        var multi = ThreadUtil.startAndJoin(new Func<int>[] { () => 10, () => 20, () => 12 });
        TestAssert.Equal(42, multi[0].Result + multi[1].Result + multi[2].Result);
    }

    [TestCase("DirectoryChooser and IJ.getDirectory resolve macro options and special folders")]
    public static void TestDirectoryChooserAndIJGetDirectory()
    {
        string tempDir = CreateTempDir();
        string prevDefault = OpenDialog.getDefaultDirectory();
        try
        {
            DirectoryChooser.setDefaultDirectory(tempDir);
            TestAssert.Equal(IJ.addSeparator(tempDir), OpenDialog.getDefaultDirectory());

            Macro.setOptions("choose=[" + tempDir + "]");
            try
            {
                var dc = new DirectoryChooser("Choose Folder");
                TestAssert.Equal(IJ.addSeparator(tempDir), dc.getDirectory());
            }
            finally
            {
                Macro.setOptions(null);
            }

            string ijTemp = IJ.getDirectory("temp");
            TestAssert.True(!string.IsNullOrEmpty(ijTemp) && (ijTemp.EndsWith("\\") || ijTemp.EndsWith("/")));
            string ijCwd = IJ.getDirectory("cwd");
            TestAssert.True(!string.IsNullOrEmpty(ijCwd) && (ijCwd.EndsWith("\\") || ijCwd.EndsWith("/")));
        }
        finally
        {
            OpenDialog.setDefaultDirectory(prevDefault);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestCase("ListVirtualStack opens file path list in virtual and real stack modes")]
    public static void TestListVirtualStack()
    {
        string tempDir = CreateTempDir();
        try
        {
            string f1 = Path.Combine(tempDir, "s1.tif");
            string f2 = Path.Combine(tempDir, "s2.tif");
            string f3 = Path.Combine(tempDir, "s3.tif");
            WriteSolidTiff(f1, 8, 6, 15);
            WriteSolidTiff(f2, 8, 6, 95);
            WriteSolidTiff(f3, 8, 6, 175);

            string listPath = Path.Combine(tempDir, "list.txt");
            File.WriteAllLines(listPath, new[] { f1, f2, f3 });

            WindowManager.setTempCurrentImage(null);
            IJ.run("Stack From List...", "open=[" + listPath + "] use");
            ImagePlus imp = WindowManager.getTempCurrentImage();
            TestAssert.True(imp != null, "Expected ListVirtualStack virtual ImagePlus");
            TestAssert.True(imp!.getStack().isVirtual(), "Expected virtual stack");
            TestAssert.Equal(3, imp.getStackSize());
            TestAssert.Equal(8, imp.getWidth());
            TestAssert.Equal(6, imp.getHeight());
            TestAssert.Equal(95, imp.getStack().getProcessor(2).get(2, 2));
            TestAssert.True(imp.getStack().getSliceLabel(2).StartsWith("s2.tif"));

            var lvs = (ListVirtualStack)imp.getStack();
            lvs.deleteSlice(1);
            TestAssert.Equal(2, lvs.getSize());
            TestAssert.Equal(95, lvs.getProcessor(1).get(0, 0));

            lvs.reduce(2);
            TestAssert.Equal(1, lvs.getSize());

            // Real stack mode
            WindowManager.setTempCurrentImage(null);
            IJ.run("Stack From List...", "open=[" + listPath + "]");
            ImagePlus realImp = WindowManager.getTempCurrentImage();
            TestAssert.True(realImp != null, "Expected ListVirtualStack real ImagePlus");
            TestAssert.True(!realImp!.getStack().isVirtual(), "Expected non-virtual stack");
            TestAssert.Equal(3, realImp.getStackSize());
            TestAssert.Equal(175, realImp.getStack().getProcessor(3).get(1, 1));
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestCase("RoiReader and XY_Reader load ROI outlines and XY coordinate polygons")]
    public static void TestRoiReaderAndXYReader()
    {
        string tempDir = CreateTempDir();
        try
        {
            string roiPath = Path.Combine(tempDir, "box.roi");
            var srcRoi = new Roi(5, 7, 14, 12);
            TestAssert.True(RoiEncoder.save(srcRoi, roiPath));

            var target = new ImagePlus("roi-host", new ByteProcessor(32, 32));
            WindowManager.setTempCurrentImage(target);
            new RoiReader().run(roiPath);
            Roi loadedRoi = target.getRoi();
            TestAssert.True(loadedRoi != null, "Expected ROI loaded onto target");
            Rectangle b = loadedRoi!.getBounds();
            TestAssert.Equal(5, b.X);
            TestAssert.Equal(7, b.Y);
            TestAssert.Equal(14, b.Width);
            TestAssert.Equal(12, b.Height);

            // Auto-create host image when current image is absent
            WindowManager.setTempCurrentImage(null);
            new RoiReader().run(roiPath);
            ImagePlus autoImp = WindowManager.getTempCurrentImage();
            TestAssert.True(autoImp != null && autoImp.getRoi() != null, "Expected auto-created image with ROI");
            TestAssert.Equal(5 + 14 + 10, autoImp!.getWidth());

            // XY_Reader
            string xyPath = Path.Combine(tempDir, "coords.txt");
            File.WriteAllLines(xyPath, new[]
            {
                "2\t3",
                "18\t3",
                "18\t15",
                "2\t15"
            });
            var xyHost = new ImagePlus("xy-host", new ByteProcessor(32, 32));
            WindowManager.setTempCurrentImage(xyHost);
            IJ.run("XY Coordinates... ", "open=[" + xyPath + "]");
            TestAssert.True(xyHost.getRoi() is PolygonRoi, "Expected PolygonRoi on xyHost from XY_Reader");
            Rectangle xb = xyHost.getRoi().getBounds();
            TestAssert.Equal(2, xb.X);
            TestAssert.Equal(3, xb.Y);
            TestAssert.Equal(16, xb.Width);
            TestAssert.Equal(12, xb.Height);

            // Auto-create host image when current image is too small
            var tinyHost = new ImagePlus("tiny-host", new ByteProcessor(4, 4));
            WindowManager.setTempCurrentImage(tinyHost);
            IJ.run("XY Coordinates... ", "open=[" + xyPath + "]");
            ImagePlus xyAutoImp = WindowManager.getTempCurrentImage();
            TestAssert.True(xyAutoImp != null && xyAutoImp != tinyHost && xyAutoImp.getRoi() is PolygonRoi,
                "Expected auto-created image with PolygonRoi from XY_Reader");
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestCase("NextImageOpener advances forward, backward, skips non-images, and wraps around")]
    public static void TestNextImageOpener()
    {
        string tempDir = CreateTempDir();
        try
        {
            string a = Path.Combine(tempDir, "img01.tif");
            string txt = Path.Combine(tempDir, "img02_notes.txt");
            string b = Path.Combine(tempDir, "img03.tif");
            string c = Path.Combine(tempDir, "img04.tif");
            WriteSolidTiff(a, 6, 6, 11);
            File.WriteAllText(txt, "not an image");
            WriteSolidTiff(b, 6, 6, 22);
            WriteSolidTiff(c, 6, 6, 33);

            ImagePlus imp = IJ.openImage(a);
            TestAssert.True(imp != null);
            WindowManager.setTempCurrentImage(imp);

            var opener = new NextImageOpener();
            opener.run("");
            TestAssert.Equal("img03.tif", imp!.getTitle());
            TestAssert.Equal(22, imp.getProcessor().get(0, 0));

            new NextImageOpener().run("");
            TestAssert.Equal("img04.tif", imp.getTitle());
            TestAssert.Equal(33, imp.getProcessor().get(0, 0));

            new NextImageOpener().run("");
            TestAssert.Equal("img01.tif", imp.getTitle());
            TestAssert.Equal(11, imp.getProcessor().get(0, 0));

            new NextImageOpener().run("backward");
            TestAssert.Equal("img04.tif", imp.getTitle());
            TestAssert.Equal(33, imp.getProcessor().get(0, 0));
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestCase("BatchMeasure, BatchConverter, and BatchProcessor process folders and virtual stacks end-to-end")]
    public static void TestBatchMeasureConvertAndProcess()
    {
        string tempDir = CreateTempDir();
        string inDir = Path.Combine(tempDir, "in");
        string convOutDir = Path.Combine(tempDir, "conv");
        string procOutDir = Path.Combine(tempDir, "proc");
        string vstackOutDir = Path.Combine(tempDir, "vstack");
        Directory.CreateDirectory(inDir);
        Directory.CreateDirectory(convOutDir);
        Directory.CreateDirectory(procOutDir);
        Directory.CreateDirectory(vstackOutDir);

        int prevMeas = Analyzer.getMeasurements();
        string prevIn = Prefs.get("batch.input", "");
        string prevOut = Prefs.get("batch.output", "");
        string prevFmt = Prefs.get("batch.format", "TIFF");
        ResultsTable rt = ResultsTable.getResultsTable();
        try
        {
            rt?.reset();
            Analyzer.setMeasurements(Measurements.AREA | Measurements.MEAN | Measurements.LABELS);

            WriteSolidTiff(Path.Combine(inDir, "a.tif"), 10, 10, 50);
            WriteSolidTiff(Path.Combine(inDir, "b.tif"), 10, 10, 150);

            // 1. BatchMeasure
            IJ.run("Measure...", "choose=[" + inDir + "]");
            rt = ResultsTable.getResultsTable();
            TestAssert.True(rt != null && rt.size() == 2, $"Expected 2 measured rows, got {rt?.size()}");
            TestAssert.True(Math.Abs(50.0 - rt!.getValue("Mean", 0)) < 1e-6, $"Expected Mean 50, got {rt.getValue("Mean", 0)}");
            TestAssert.True(Math.Abs(150.0 - rt.getValue("Mean", 1)) < 1e-6, $"Expected Mean 150, got {rt.getValue("Mean", 1)}");
            TestAssert.True(rt.getLabel(0).Contains("a.tif"));

            // 2. BatchConverter (10x10 TIFF -> 5x5 PNG)
            IJ.run("Convert...", "input=[" + inDir + "] output=[" + convOutDir + "] output_format=PNG interpolation=Bilinear scale=0.50");
            string[] pngs = Directory.GetFiles(convOutDir, "*.png");
            TestAssert.Equal(2, pngs.Length);
            ImagePlus pngImp = IJ.openImage(pngs[0]);
            TestAssert.True(pngImp != null);
            TestAssert.Equal(5, pngImp!.getWidth());
            TestAssert.Equal(5, pngImp.getHeight());

            // 3. BatchProcessor (folder macro)
            Macro.setOptions("input=[" + inDir + "] output=[" + procOutDir + "] output_format=TIFF code=[run(\"Add...\", \"value=25\");]");
            try
            {
                new BatchProcessor().run("");
            }
            finally
            {
                Macro.setOptions(null);
            }
            string[] tifs = Directory.GetFiles(procOutDir, "*.tif*");
            TestAssert.Equal(2, tifs.Length);
            ImagePlus p1 = IJ.openImage(Path.Combine(procOutDir, "a.tif"));
            TestAssert.True(p1 != null);
            TestAssert.Equal(75, p1!.getProcessor().get(0, 0));

            // 4. BatchProcessor (virtual stack / stack arg)
            var stack = new ImageStack(6, 6);
            var s1 = new ByteProcessor(6, 6); s1.setValue(10); s1.fill();
            var s2 = new ByteProcessor(6, 6); s2.setValue(20); s2.fill();
            stack.addSlice("s1", s1);
            stack.addSlice("s2", s2);
            var vImp = new ImagePlus("vstack-src", stack);
            WindowManager.setTempCurrentImage(vImp);
            Macro.setOptions("output=[" + vstackOutDir + "] output_format=TIFF code=[run(\"Invert\");]");
            try
            {
                new BatchProcessor().run("stack");
            }
            finally
            {
                Macro.setOptions(null);
            }
            ImagePlus vo1 = IJ.openImage(Path.Combine(vstackOutDir, "00001.tif"));
            ImagePlus vo2 = IJ.openImage(Path.Combine(vstackOutDir, "00002.tif"));
            TestAssert.True(vo1 != null && vo2 != null, "Expected 00001.tif & 00002.tif");
            TestAssert.Equal(245, vo1!.getProcessor().get(0, 0));
            TestAssert.Equal(235, vo2!.getProcessor().get(0, 0));
        }
        finally
        {
            ResultsTable.getResultsTable()?.reset();
            Analyzer.setMeasurements(prevMeas);
            Prefs.set("batch.input", prevIn);
            Prefs.set("batch.output", prevOut);
            Prefs.set("batch.format", prevFmt);
            WindowManager.setTempCurrentImage(null);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }
}
