using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Tool;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class WindowToolsAndMenusTests
{
    [TestCase("Zoom levels and WindowOrganizer tile/cascade layouts")]
    public static void ZoomAndWindowOrganizerLayouts()
    {
        var ip = new ByteProcessor(100, 80);
        var imp = new ImagePlus("zoom-test", ip);
        var ic = new ImageCanvas(imp);

        TestAssert.True(Math.Abs(ic.getMagnification() - 1.0) < 1e-6);
        ic.zoomIn(50, 40);
        TestAssert.True(ic.getMagnification() > 1.0, "zoomIn should increase magnification");
        double zoomed = ic.getMagnification();
        ic.zoomOut(50, 40);
        TestAssert.True(ic.getMagnification() < zoomed, "zoomOut should decrease magnification");
        ic.unzoom();
        TestAssert.True(Math.Abs(ic.getMagnification() - 1.0) < 1e-6, "unzoom should restore 1.0");
        ic.zoomIn(50, 40);
        ic.zoom100Percent();
        TestAssert.True(Math.Abs(ic.getMagnification() - 1.0) < 1e-6, "zoom100Percent should restore 1.0");
        ic.fitToWindow();

        var screen = new Rectangle(0, 0, 800, 600);
        var sizes = new[]
        {
            new Size(200, 150),
            new Size(200, 150),
            new Size(200, 150),
            new Size(200, 150),
        };
        var tiles = WindowOrganizer.computeTileLayout(sizes, screen);
        TestAssert.Equal(4, tiles.Length);
        for (int i = 0; i < tiles.Length; i++)
        {
            TestAssert.True(tiles[i].X >= screen.X && tiles[i].Right <= screen.Right);
            TestAssert.True(tiles[i].Y >= screen.Y && tiles[i].Bottom <= screen.Bottom);
            for (int j = i + 1; j < tiles.Length; j++)
                TestAssert.True(!tiles[i].IntersectsWith(tiles[j]), "Tiled windows should not overlap");
        }

        var cascade = WindowOrganizer.computeCascadeLayout(sizes, screen);
        TestAssert.Equal(4, cascade.Length);
        for (int i = 1; i < cascade.Length; i++)
        {
            TestAssert.True(cascade[i].X > cascade[i - 1].X, "Cascade X should step right");
            TestAssert.True(cascade[i].Y > cascade[i - 1].Y, "Cascade Y should step down");
        }
    }

    [TestCase("SimpleCommands slice label removal Prefs transparent index and ResultsTable image round-trip")]
    public static void SimpleCommandsRenameLabelsAndTableImageRoundTrip()
    {
        int prevIndex = Prefs.getTransparentIndex();
        try
        {
            Prefs.setTransparentIndex(7);
            TestAssert.Equal(7, Prefs.getTransparentIndex());

            var fpSrc = new FloatProcessor(4, 3);
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 4; x++)
                    fpSrc.setf(x, y, y * 10f + x + 0.5f);

            var rt = ResultsTable.createTableFromImage(fpSrc);
            TestAssert.Equal(3, rt.size());
            rt.saveColumnHeaders(false);

            var fpBack = rt.getTableAsImage();
            TestAssert.True(fpBack != null);
            TestAssert.Equal(4, fpBack!.getWidth());
            TestAssert.Equal(3, fpBack.getHeight());
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 4; x++)
                    TestAssert.True(Math.Abs(fpBack.getPixelValue(x, y) - fpSrc.getPixelValue(x, y)) < 1e-4f);

            var stack = new ImageStack(8, 8);
            stack.addSlice("L1", new ByteProcessor(8, 8));
            stack.addSlice("L2", new ByteProcessor(8, 8));
            stack.addSlice("L3", new ByteProcessor(8, 8));
            var stackImp = new ImagePlus("labeled-stack", stack);
            WindowManager.setTempCurrentImage(stackImp);
            new SimpleCommands().run("remove");
            TestAssert.Equal<string?>(null, stack.getSliceLabel(1));
            TestAssert.Equal<string?>(null, stack.getSliceLabel(2));
            TestAssert.Equal<string?>(null, stack.getSliceLabel(3));
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
            Prefs.setTransparentIndex(prevIndex);
        }
    }

    [TestCase("CommandFinder builds menu index and filters multi-word queries")]
    public static void CommandFinderMultiWordSearch()
    {
        new Menus(null).addMenuBar();
        var all = CommandFinder.buildCommandIndex();
        TestAssert.True(all.Count > 20, "Menu bar command index should be populated");

        var zoomMatches = CommandFinder.findMatchingCommands("zoom in");
        TestAssert.True(zoomMatches.Exists(m => m.Command == "In [+]" && m.MenuLocation.Contains("Zoom")),
            "Multi-word query 'zoom in' should match Image>Zoom>In [+]");

        var cascadeMatches = CommandFinder.findMatchingCommands("cascade");
        TestAssert.True(cascadeMatches.Exists(m => m.Command == "Cascade" && m.MenuLocation == "Window"),
            "Query 'cascade' should match Window>Cascade");

        var none = CommandFinder.findMatchingCommands("nonexistent_xyz_command");
        TestAssert.Equal(0, none.Count);
    }

    [TestCase("Arrow ROI styles/geometry and five PlugInTool implementations")]
    public static void ArrowGeometryAndPlugInTools()
    {
        int[] styles = { Arrow.FILLED, Arrow.NOTCHED, Arrow.OPEN, Arrow.HEADLESS, Arrow.BAR };
        foreach (int style in styles)
        {
            var arrow = new Arrow(8.0, 32.0, 52.0, 32.0);
            arrow.setStyle(style);
            arrow.setHeadSize(10.0);
            arrow.setStrokeWidth(2.0);
            arrow.setDoubleHeaded(style == Arrow.FILLED);

            var path = arrow.getPath();
            TestAssert.True(path != null);
            var sroi = arrow.getShapeRoi();
            TestAssert.True(sroi != null);

            var ip = new ByteProcessor(64, 64);
            ip.setValue(255);
            arrow.drawPixels(ip);
            int nonZero = 0;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    if (ip.get(x, y) > 0) nonZero++;
            TestAssert.True(nonZero > 10, $"Arrow style {style} should paint pixels");
            TestAssert.True(arrow.contains(20, 32), $"Arrow style {style} should contain shaft midpoint");
            TestAssert.True(!arrow.contains(2, 2), $"Arrow style {style} should not contain corner");

            var cloned = (Arrow)arrow.clone();
            TestAssert.Equal(style, cloned.getStyle());
        }

        var arrowTool = new ArrowTool();
        TestAssert.Equal("Arrow Tool", arrowTool.getToolName());
        TestAssert.Equal(false, arrowTool.consumesEvents());

        var brushImp = new ImagePlus("brush", new ByteProcessor(32, 32));
        var brush = new BrushTool();
        TestAssert.Equal("Paintbrush Tool", brush.getToolName());
        BrushTool.setWidth(3);
        brush.paintStroke(brushImp, 4, 16, 26, 16, Color.White);
        TestAssert.True(brushImp.getProcessor().getPixel(15, 16) > 0, "BrushTool should paint horizontal line");

        var overlayImp = new ImagePlus("overlay", new ByteProcessor(32, 32));
        var oBrush = new OverlayBrushTool();
        TestAssert.Equal("Overlay Brush Tool", oBrush.getToolName());
        OverlayBrushTool.setWidth(4f);
        OverlayBrushTool.setTransparency(50);
        oBrush.beginStroke(overlayImp, 5f, 5f, Color.Red);
        oBrush.continueStroke(overlayImp, 20f, 15f);
        oBrush.endStroke();
        TestAssert.True(overlayImp.getOverlay() != null && overlayImp.getOverlay().size() == 1);
        TestAssert.Equal(Roi.FREELINE, overlayImp.getOverlay().get(0).getType());

        var inspector = new PixelInspectionTool();
        TestAssert.Equal("Pixel Inspector", inspector.getToolName());
        inspector.setRadius(1);
        var byteIp = new ByteProcessor(5, 5);
        byteIp.set(2, 2, 170);
        var byteImp = new ImagePlus("gray-inspect", byteIp);
        inspector.setGrayDisplayType(PixelInspectionTool.GRAY_RAW);
        var rawGrid = inspector.inspectPixels(byteImp, 2, 2);
        TestAssert.Equal("170", rawGrid[2, 2]);
        inspector.setGrayDisplayType(PixelInspectionTool.GRAY_HEX);
        var hexGrid = inspector.inspectPixels(byteImp, 2, 2);
        TestAssert.Equal("xAA", hexGrid[2, 2]);

        var cp = new ColorProcessor(5, 5);
        cp.set(2, 2, 0x123456);
        var rgbImp = new ImagePlus("rgb-inspect", cp);
        inspector.setRgbDisplayType(PixelInspectionTool.RGB_RGB);
        var rgbGrid = inspector.inspectPixels(rgbImp, 2, 2);
        TestAssert.Equal("18,52,86", rgbGrid[2, 2]);
        inspector.setRgbDisplayType(PixelInspectionTool.RGB_HEX);
        var rgbHex = inspector.inspectPixels(rgbImp, 2, 2);
        TestAssert.Equal("123456", rgbHex[2, 2]);

        var rotImp = new ImagePlus("rot", new ByteProcessor(64, 64));
        rotImp.setRoi(new Roi(10, 20, 30, 10));
        var rotTool = new RoiRotationTool();
        TestAssert.Equal("ROI Rotate Tool", rotTool.getToolName());
        rotTool.rotateBy(rotImp, 90.0);
        var rotatedBounds = rotImp.getRoi().getBounds();
        TestAssert.True(rotatedBounds.Height > rotatedBounds.Width, "90 deg rotation should swap aspect");
    }

    [TestCase("Menus updateMenus Image/Type state Window menu tracking and shortcut codes")]
    public static void MenusUpdateMenusAndShortcutConversion()
    {
        TestAssert.Equal((int)Keys.F1, Menus.convertShortcutToCode("F1"));
        TestAssert.Equal((int)Keys.F12, Menus.convertShortcutToCode("F12"));
        TestAssert.Equal((int)Keys.A, Menus.convertShortcutToCode("a"));
        TestAssert.Equal((int)'A' + 200, Menus.convertShortcutToCode("A"));
        TestAssert.Equal((int)Keys.Add, Menus.convertShortcutToCode("N+"));
        TestAssert.Equal((int)Keys.OemOpenBrackets, Menus.convertShortcutToCode("["));
        TestAssert.Equal((int)Keys.OemCloseBrackets, Menus.convertShortcutToCode("]"));

        new Menus(null).addMenuBar();
        MenuStrip? mbar = Menus.getMenuBar();
        TestAssert.True(mbar != null);

        ToolStripMenuItem? imageMenu = null;
        foreach (ToolStripItem top in mbar!.Items)
        {
            if (top is ToolStripMenuItem mi && mi.Text == "Image")
                imageMenu = mi;
        }
        TestAssert.True(imageMenu != null);

        ToolStripMenuItem? typeMenu = null;
        bool hasZoom = false;
        bool hasRename = false;
        foreach (ToolStripItem sub in imageMenu!.DropDownItems)
        {
            if (sub.Text == "Type" && sub is ToolStripMenuItem tm) typeMenu = tm;
            if (sub.Text == "Zoom") hasZoom = true;
            if (sub.Text == "Rename...") hasRename = true;
        }
        TestAssert.True(typeMenu != null && hasZoom && hasRename);

        var grayImp = new ImagePlus("gray-menu", new ByteProcessor(8, 8));
        var rgbImp = new ImagePlus("rgb-menu", new ColorProcessor(8, 8));

        try
        {
            Menus.addWindowMenuItem(grayImp);
            Menus.updateWindowMenuItem(grayImp, "gray-menu", "gray-renamed");
            bool foundRenamed = false;
            foreach (ToolStripItem item in Menus.window.DropDownItems)
            {
                if (item.Text != null && item.Text.StartsWith("gray-renamed", StringComparison.Ordinal))
                    foundRenamed = true;
            }
            TestAssert.True(foundRenamed, "Window menu should contain updated title");
            Menus.removeWindowMenuItem(0);

            WindowManager.setTempCurrentImage(grayImp);
            Menus.updateMenus();
            TestAssert.True(IsTypeChecked(typeMenu!, "8-bit"));
            TestAssert.True(!IsTypeChecked(typeMenu!, "RGB Color"));

            WindowManager.setTempCurrentImage(rgbImp);
            Menus.updateMenus();
            TestAssert.True(IsTypeChecked(typeMenu!, "RGB Color"));
            TestAssert.True(!IsTypeChecked(typeMenu!, "8-bit"));
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
        }
    }

    private static bool IsTypeChecked(ToolStripMenuItem typeMenu, string label)
    {
        foreach (ToolStripItem item in typeMenu.DropDownItems)
        {
            if (item is ToolStripMenuItem mi && mi.Text == label)
                return mi.Checked;
        }
        return false;
    }
}
