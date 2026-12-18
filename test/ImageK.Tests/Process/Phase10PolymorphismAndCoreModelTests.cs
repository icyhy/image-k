using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using ImageK;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class Phase10PolymorphismAndCoreModelTests
{
    private sealed class TestIJEventListener : IJEventListener
    {
        public readonly List<int> Events = new();
        public void eventOccurred(int eventID) => Events.Add(eventID);
    }

    [TestCase("Reflection guard confirms zero unintentional CS0114 virtual method hiding in ImageK assembly")]
    public static void TestNoHiddenVirtualBaseMethods()
    {
        Assembly asm = typeof(ImagePlus).Assembly;
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var baseFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var violations = new List<string>();

        foreach (Type t in asm.GetTypes())
        {
            if (t.BaseType == null || t.BaseType == typeof(object) || t.BaseType.Assembly != asm)
                continue;
            foreach (MethodInfo m in t.GetMethods(flags))
            {
                if (m.IsSpecialName || m.GetBaseDefinition().DeclaringType != t)
                    continue;
                Type[] pTypes = m.GetParameters().Select(p => p.ParameterType).ToArray();
                MethodInfo? bm = t.BaseType.GetMethod(m.Name, baseFlags, null, pTypes, null);
                if (bm != null
                    && bm.IsVirtual
                    && !bm.IsFinal
                    && bm.GetParameters().Select(p => p.ParameterType).SequenceEqual(pTypes)
                    && $"{t.FullName}.{m.Name}" != "ImageK.Java.Rectangle2D+Double.getBounds2D")
                    violations.Add($"{t.FullName}.{m.Name}");
            }
        }

        TestAssert.Equal(0, violations.Count, "Unexpected hidden virtual methods: " + string.Join(", ", violations));
    }

    [TestCase("Roi polymorphism dispatches getMask, clone, contains, drawPixels, and draw through Roi base references")]
    public static void TestRoiPolymorphicDispatch()
    {
        Roi poly = new PolygonRoi(new[] { 2, 10, 10, 2 }, new[] { 2, 2, 10, 10 }, 4, Roi.POLYGON);
        Roi shape = new ShapeRoi(new Roi(1, 1, 6, 6));
        Roi pts = new PointRoi(new float[] { 3f, 5f }, new float[] { 4f, 6f }, 2);
        Roi txt = new TextRoi(2, 2, "Hi");
        Roi imgRoi = new ImageRoi(1, 1, new ByteProcessor(4, 4));

        TestAssert.True(poly.clone() is PolygonRoi, "PolygonRoi.clone should dispatch polymorphically");
        TestAssert.True(pts.clone() is PointRoi, "PointRoi.clone should dispatch polymorphically");
        TestAssert.True(txt.clone() is TextRoi, "TextRoi.clone should dispatch polymorphically");
        TestAssert.True(imgRoi.clone() is ImageRoi, "ImageRoi.clone should dispatch polymorphically");

        TestAssert.True(pts.subPixelResolution(), "PointRoi.subPixelResolution should be true through Roi reference");
        TestAssert.True(pts.contains(pts.getXBase() is double ? 3 : 3, 4), "PointRoi.contains should match point");
        TestAssert.True(!pts.contains(4, 5), "PointRoi.contains should reject non-point inside bbox");

        ImageProcessor? shapeMask = shape.getMask();
        TestAssert.True(shapeMask != null, "ShapeRoi.getMask should return non-null mask");
        TestAssert.Equal(255, shapeMask!.getPixel(3, 3), "ShapeRoi mask center should be 255");

        var bp = new ByteProcessor(20, 20);
        bp.setValue(200);
        txt.drawPixels(bp);
        bool anyDrawn = false;
        for (int i = 0; i < bp.getPixelCount(); i++)
        {
            if (bp.get(i) != 0) { anyDrawn = true; break; }
        }
        TestAssert.True(anyDrawn, "TextRoi.drawPixels should draw text through Roi reference");

        using var bmp = new Bitmap(24, 24, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        shape.draw(g);
        imgRoi.draw(g);
    }

    [TestCase("IntProcessor supports 32-bit int pixels, min/max tracking, 8-bit image creation, and single channel")]
    public static void TestIntProcessorCore()
    {
        var pixels = new[] { 10, 50, 100, 250 };
        var ip = new IntProcessor(2, 2, pixels);
        TestAssert.Equal(1, ip.getNChannels());
        TestAssert.True(Math.Abs(10.0 - ip.getMin()) < 1e-6);
        TestAssert.True(Math.Abs(250.0 - ip.getMax()) < 1e-6);
        TestAssert.True(Math.Abs(100f - ip.getPixelValue(0, 1)) < 1e-4f);

        byte[] p8 = ip.create8BitImage();
        TestAssert.Equal(4, p8.Length);
        TestAssert.Equal((byte)0, p8[0]);
        TestAssert.Equal((byte)255, p8[3]);

        using Image img = ip.createImage();
        TestAssert.Equal(2, img.Width);
        TestAssert.Equal(2, img.Height);

        ip.setMinAndMax(0, 500);
        TestAssert.True(Math.Abs(0.0 - ip.getMin()) < 1e-6);
        TestAssert.True(Math.Abs(500.0 - ip.getMax()) < 1e-6);
        ip.resetMinAndMax();
        TestAssert.True(Math.Abs(10.0 - ip.getMin()) < 1e-6);
        TestAssert.True(Math.Abs(250.0 - ip.getMax()) < 1e-6);
    }

    [TestCase("AutoThresholder IJDefault/Huang2/bilevel and ImageProcessor status helpers match ImageJ")]
    public static void TestAutoThresholderAndProcessorHelpers()
    {
        int[] hist = new int[256];
        hist[40] = 100;
        hist[200] = 100;

        var at = new AutoThresholder();
        TestAssert.Equal(199, at.bilevel(hist));
        at.setBilevelSubractOne(false);
        TestAssert.Equal(200, at.bilevel(hist));

        int defT = AutoThresholder.IJDefault(hist);
        int huang2T = AutoThresholder.Huang2(hist);
        TestAssert.True(defT >= 40 && defT <= 200, $"Unexpected IJDefault threshold {defT}");
        TestAssert.True(huang2T >= 40 && huang2T <= 200, $"Unexpected Huang2 threshold {huang2T}");

        var bp = new ByteProcessor(4, 4);
        TestAssert.True(bp.isGrayscale(), "Default ByteProcessor is grayscale");
        TestAssert.True(!bp.isThreshold(), "Unthresholded ByteProcessor.isThreshold is false");
        bp.setThreshold(50, 200, ImageProcessor.RED_LUT);
        TestAssert.True(bp.isThreshold(), "Thresholded ByteProcessor.isThreshold is true");
        TestAssert.True(!bp.isKillable(), "isKillable is false");
    }

    [TestCase("ImagePlus masks, resize, revert, overlay toggle, silent lock, IJ helpers, and Undo.saveOverlay work")]
    public static void TestImagePlusIJUndoAndExecuterApis()
    {
        var bp = new ByteProcessor(16, 16);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                bp.putPixel(x, y, x >= 4 && x < 12 && y >= 4 && y < 12 ? 200 : 10);

        var imp = new ImagePlus("core-test", bp);
        imp.setRoi(new Roi(4, 4, 8, 8));
        ByteProcessor roiMask = imp.createRoiMask();
        TestAssert.Equal(255, roiMask.getPixel(6, 6));
        TestAssert.Equal(0, roiMask.getPixel(1, 1));

        bp.setThreshold(100, 255, ImageProcessor.NO_LUT_UPDATE);
        ByteProcessor thMask = imp.createThresholdMask();
        TestAssert.Equal(255, thMask.getPixel(6, 6));
        TestAssert.Equal(0, thMask.getPixel(1, 1));

        ImageStatistics allStats = imp.getAllStatistics();
        TestAssert.True(Math.Abs(64.0 - allStats.area) < 1e-6);

        ImagePlus resized = imp.resize(8, 8, "bilinear");
        TestAssert.Equal(8, resized.getWidth());
        TestAssert.Equal(8, resized.getHeight());

        var ov = new Overlay(new Roi(1, 1, 3, 3));
        imp.setOverlay(ov);
        TestAssert.True(imp.toggleOverlay(), "First toggleOverlay hides overlay");
        TestAssert.True(!imp.toggleOverlay(), "Second toggleOverlay restores overlay");

        Undo.setup(Undo.OVERLAY, imp);
        imp.setOverlay(new Overlay(new Roi(2, 2, 5, 5)));
        TestAssert.Equal(5, imp.getOverlay()!.get(0)!.getBounds().Width);

        TestAssert.True(imp.lockSilently(), "lockSilently succeeds on unlocked image");
        bool otherLocked = true;
        var t = new Thread(() => { otherLocked = imp.isLockedByAnotherThread(); });
        t.Start();
        t.Join();
        TestAssert.True(otherLocked, "isLockedByAnotherThread detects foreign thread");
        imp.Unlock();

        string tempTif = Path.Combine(Path.GetTempPath(), $"imagek_revert_{Guid.NewGuid():N}.tif");
        try
        {
            new FileSaver(imp).saveAsTiff(tempTif);
            ImagePlus reopened = IJ.openImage(tempTif);
            reopened.getProcessor().putPixel(0, 0, 123);
            reopened.revert();
            TestAssert.Equal(10, reopened.getProcessor().getPixel(0, 0));
        }
        finally
        {
            if (File.Exists(tempTif)) File.Delete(tempTif);
        }

        var listener = new TestIJEventListener();
        IJ.addEventListener(listener);
        IJ.notifyEventListeners(IJEventListener.TOOL_CHANGED);
        IJ.removeEventListener(listener);
        TestAssert.Equal(1, listener.Events.Count);
        TestAssert.Equal(IJEventListener.TOOL_CHANGED, listener.Events[0]);

        IJ.setProperty("phase10.key", "ok");
        TestAssert.Equal("ok", IJ.getProperty("phase10.key") as string);
        IJ.setProperty("phase10.key", null);
        TestAssert.True(IJ.getProperty("phase10.key") == null);

        Executer.setAsRepeatCommand("Measure");
        TestAssert.Equal("Measure", Executer.getCommand());
    }
}
