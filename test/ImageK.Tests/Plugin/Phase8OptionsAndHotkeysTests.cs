using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class Phase8OptionsAndHotkeysTests
{
    [TestCase("AppearanceOptions updates Prefs, 16-bit range, menu font size, and GUI scale")]
    public static void TestAppearanceOptions()
    {
        bool prevInterp = Prefs.interpolateScaledImages;
        bool prev100 = Prefs.open100Percent;
        bool prevBlack = Prefs.blackCanvas;
        bool prevNoBorder = Prefs.noBorder;
        bool prevInv = Prefs.useInvertingLut;
        bool prevAuto = Prefs.autoContrast;
        int prevRangeIdx = ContrastAdjuster.get16bitRangeIndex();
        int prevFontSize = Menus.getFontSize();
        double prevScale = Prefs.getGuiScale();
        try
        {
            IJ.run("Appearance...",
                "interpolate open black no auto 16-bit=[10-bit (0-1023)] menu=16 gui=1.50");
            TestAssert.True(Prefs.interpolateScaledImages);
            TestAssert.True(Prefs.open100Percent);
            TestAssert.True(Prefs.blackCanvas);
            TestAssert.True(Prefs.noBorder);
            TestAssert.True(!Prefs.useInvertingLut);
            TestAssert.True(Prefs.autoContrast);
            TestAssert.Equal(10, ImagePlus.getDefault16bitRange());
            TestAssert.Equal(16, Menus.getFontSize());
            TestAssert.True(Math.Abs(1.50 - Prefs.getGuiScale()) < 1e-6);
        }
        finally
        {
            Prefs.interpolateScaledImages = prevInterp;
            Prefs.open100Percent = prev100;
            Prefs.blackCanvas = prevBlack;
            Prefs.noBorder = prevNoBorder;
            Prefs.useInvertingLut = prevInv;
            Prefs.autoContrast = prevAuto;
            ContrastAdjuster.set16bitRange(prevRangeIdx);
            Menus.setFontSize(prevFontSize);
            Prefs.setGuiScale(prevScale);
        }
    }

    [TestCase("ArrowToolOptions and RectToolOptions update defaults and active ROIs")]
    public static void TestArrowAndRectToolOptions()
    {
        double prevArrowW = Arrow.getDefaultWidth();
        double prevArrowSize = Arrow.getDefaultHeadSize();
        int prevArrowStyle = Arrow.getDefaultStyle();
        bool prevArrowOutline = Arrow.getDefaultOutline();
        bool prevArrowDouble = Arrow.getDefaultDoubleHeaded();
        bool prevKeepArrow = Prefs.keepArrowSelections;
        Color prevFg = ToolBar.getForegroundColor();

        float prevRectStroke = RectToolOptions.getDefaultStrokeWidth();
        Color prevRectColor = RectToolOptions.getDefaultStrokeColor();
        int prevArc = ToolBar.getRoundRectArcSize();
        try
        {
            var arrowImp = new ImagePlus("arrow-host", new ByteProcessor(40, 40));
            var arrow = new Arrow(5, 5, 25, 25);
            arrowImp.setRoi(arrow);
            WindowManager.setTempCurrentImage(arrowImp);

            IJ.run("Arrow Tool...", "width=4 size=18 color=Red style=Notched outline double keep");
            TestAssert.True(Math.Abs(4.0 - Arrow.getDefaultWidth()) < 1e-6, $"Arrow.getDefaultWidth={Arrow.getDefaultWidth()}");
            TestAssert.True(Math.Abs(18.0 - Arrow.getDefaultHeadSize()) < 1e-6, $"Arrow.getDefaultHeadSize={Arrow.getDefaultHeadSize()}");
            TestAssert.Equal(Arrow.NOTCHED, Arrow.getDefaultStyle());
            TestAssert.True(Arrow.getDefaultOutline(), "Arrow.getDefaultOutline");
            TestAssert.True(Arrow.getDefaultDoubleHeaded(), "Arrow.getDefaultDoubleHeaded");
            TestAssert.True(Prefs.keepArrowSelections, "Prefs.keepArrowSelections");
            TestAssert.True(Math.Abs(4.0f - arrow.getStrokeWidth()) < 1e-4, $"arrow.getStrokeWidth={arrow.getStrokeWidth()}");

            var rectImp = new ImagePlus("rect-host", new ByteProcessor(40, 40));
            var rect = new Roi(4, 4, 24, 20);
            rectImp.setRoi(rect);
            WindowManager.setTempCurrentImage(rectImp);

            IJ.run("Rounded Rect Tool...", "stroke=3 corner=12 color=blue fill=yellow");
            TestAssert.True(Math.Abs(3.0f - RectToolOptions.getDefaultStrokeWidth()) < 1e-4, $"RectToolOptions.width={RectToolOptions.getDefaultStrokeWidth()}");
            TestAssert.Equal(12, rect.getCornerDiameter());
            TestAssert.Equal(12, ToolBar.getRoundRectArcSize());
            TestAssert.Equal(Color.Blue.ToArgb(), rect.getStrokeColor().ToArgb());
            TestAssert.Equal(Color.Yellow.ToArgb(), rect.getFillColor().ToArgb());
        }
        finally
        {
            Arrow.setDefaultWidth(prevArrowW);
            Arrow.setDefaultHeadSize(prevArrowSize);
            Arrow.setDefaultStyle(prevArrowStyle);
            Arrow.setDefaultOutline(prevArrowOutline);
            Arrow.setDefaultDoubleHeaded(prevArrowDouble);
            Prefs.keepArrowSelections = prevKeepArrow;
            ToolBar.setForegroundColor(prevFg);
            ToolBar.setRoundRectArcSize(prevArc);
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("PointToolOptions and WandToolOptions update point styling and auto-wand tracing")]
    public static void TestPointAndWandToolOptions()
    {
        int prevPtType = PointRoi.getDefaultType();
        int prevPtSize = PointRoi.getDefaultSize();
        Color prevRoiColor = Roi.getColor();
        bool prevNoLabels = Prefs.noPointLabels;
        bool prevShowAll = Prefs.showAllPoints;
        bool prevSmooth = Prefs.smoothWand;
        try
        {
            var ptImp = new ImagePlus("pt-host", new ByteProcessor(30, 30));
            var ptRoi = new PointRoi(10, 12);
            ptImp.setRoi(ptRoi);
            WindowManager.setTempCurrentImage(ptImp);

            IJ.run("Point Tool...", "type=Crosshair selection=Cyan marker=Large");
            TestAssert.Equal(1, PointRoi.getDefaultType()); // Cross
            TestAssert.Equal(3, PointRoi.getDefaultSize()); // Large
            TestAssert.Equal(Color.Cyan.ToArgb(), ptRoi.getStrokeColor().ToArgb());
            TestAssert.True(Prefs.noPointLabels); // checkbox "Label points" false in macro without keyword

            // Wand tool on uniform bright square
            var bp = new ByteProcessor(20, 20);
            for (int y = 5; y <= 14; y++)
                for (int x = 5; x <= 14; x++)
                    bp.set(x, y, 220);
            var wandImp = new ImagePlus("wand-host", bp);
            WindowManager.setTempCurrentImage(wandImp);
            IJ.doWand(wandImp, 8, 8, 0.0, "Legacy");
            TestAssert.True(wandImp.getRoi() != null && wandImp.getRoi().getType() == Roi.TRACED_ROI,
                "Expected initial TRACED_ROI from IJ.doWand");
            IJ.run("Wand Tool...", "tolerance=15 mode=8-connected smooth");
            TestAssert.Equal("8-connected", WandToolOptions.getMode());
            TestAssert.True(Math.Abs(15.0 - WandToolOptions.getTolerance()) < 1e-6);
            TestAssert.True(Prefs.smoothWand);
            TestAssert.True(wandImp.getRoi() != null && wandImp.getRoi().getType() == Roi.TRACED_ROI,
                "Expected TRACED_ROI generated by WandToolOptions + IJ.doWand");
        }
        finally
        {
            PointRoi.setDefaultType(prevPtType);
            PointRoi.setDefaultSize(prevPtSize);
            Roi.setColor(prevRoiColor);
            Prefs.noPointLabels = prevNoLabels;
            Prefs.showAllPoints = prevShowAll;
            Prefs.smoothWand = prevSmooth;
            WandToolOptions.setStart(0, 0);
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("Text (Fonts...), Startup, Memory, and ProxySettings apply configuration cleanly")]
    public static void TestTextStartupMemoryAndProxy()
    {
        string prevFont = TextRoi.getDefaultFontName();
        int prevFontSize = TextRoi.getDefaultFontSize();
        FontStyle prevFontStyle = TextRoi.getDefaultFontStyle();
        int prevJust = TextRoi.getGlobalJustification();
        bool prevAA = TextRoi.isAntialiased();
        Color prevFg = ToolBar.getForegroundColor();

        int prevThreads = Prefs.getThreads();
        bool prevUndo = Prefs.keepUndoBuffers;
        bool prevNoGC = Prefs.noClickToGC;
        string prevProxySrv = Prefs.get("proxy.server", "");
        int prevProxyPort = (int)Prefs.get("proxy.port", 8080);
        bool prevSysProxy = Prefs.useSystemProxies;
        try
        {
            var txtImp = new ImagePlus("txt-host", new ByteProcessor(100, 60));
            var tRoi = new TextRoi(10, 10, "Hello");
            txtImp.setRoi(tRoi);
            WindowManager.setTempCurrentImage(txtImp);

            IJ.run("Fonts...", "font=Serif style=Bold just=Center color=Red bkgd=Yellow size=24 angle=15 antialiased");
            TestAssert.Equal("Serif", TextRoi.getDefaultFontName());
            TestAssert.Equal(24, TextRoi.getDefaultFontSize());
            TestAssert.Equal(FontStyle.Bold, TextRoi.getDefaultFontStyle());
            TestAssert.Equal(TextRoi.CENTER, TextRoi.getGlobalJustification());
            TestAssert.True(TextRoi.isAntialiased());
            TestAssert.True(Math.Abs(15.0 - tRoi.getAngle()) < 1e-6);

            // Startup plugin (headless macro execution without mutating existing workspace)
            IJ.run("Startup...", "code=[a=1+2;]");

            // Memory & Threads
            var mem = new Memory();
            TestAssert.True(mem.maxMemory() > 0);
            IJ.run("Memory & Threads...", "maximum=512 parallel=4 keep run");
            TestAssert.Equal(4, Prefs.getThreads());
            TestAssert.True(Prefs.keepUndoBuffers);
            TestAssert.True(!Prefs.noClickToGC);

            // Proxy Settings
            IJ.run("Proxy Settings...", "proxy=proxy.local port=3128");
            TestAssert.Equal("proxy.local", Prefs.get("proxy.server", ""));
            TestAssert.Equal(3128, (int)Prefs.get("proxy.port", 0));
            TestAssert.Equal("proxy.local", ProxySettings.getProperty("http.proxyHost"));
            TestAssert.Equal("3128", ProxySettings.getProperty("http.proxyPort"));
            TestAssert.Equal("true", ProxySettings.getProperty("proxySet"));
        }
        finally
        {
            TextRoi.setFont(prevFont, prevFontSize, prevFontStyle, prevAA);
            TextRoi.setGlobalJustification(prevJust);
            TextRoi.setDefaultFillColor(Color.Empty);
            TextRoi.setDefaultAngle(0.0);
            ToolBar.setForegroundColor(prevFg);

            Prefs.setThreads(prevThreads);
            Prefs.keepUndoBuffers = prevUndo;
            Prefs.noClickToGC = prevNoGC;
            Prefs.set("proxy.server", prevProxySrv);
            Prefs.set("proxy.port", prevProxyPort);
            Prefs.useSystemProxies = prevSysProxy;
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("Hotkeys install, execute, list, and remove dynamic command shortcuts")]
    public static void TestHotkeysInstallRemoveAndList()
    {
        try
        {
            if (Menus.getCommands() == null)
            {
                var m = new Menus(null);
                Prefs.load(m);
                m.addMenuBar();
            }
            var hk = new Hotkeys();
            string[] allCmds = hk.getAllCommands();
            TestAssert.True(allCmds != null && allCmds.Length > 20, "Expected registered commands list");

            // Install shortcut F9 -> Invert
            IJ.run("Add Shortcut by Name... ", "shortcut=F9 command=Invert");
            TestAssert.True(Menus.shortcutInUse("F9"), "Expected F9 shortcut to be registered");
            string[] sc = hk.getShortcuts();
            TestAssert.True(sc != null && Array.IndexOf(sc, "*Invert") >= 0, "Expected *Invert in installed shortcuts");

            // Execute hotkey command against a test image
            var bp = new ByteProcessor(4, 4);
            bp.setValue(10);
            bp.fill();
            var imp = new ImagePlus("hk-inv", bp);
            WindowManager.setTempCurrentImage(imp);
            hk.run("Invert");
            TestAssert.Equal(245, imp.getProcessor().get(0, 0));

            // List commands table
            var rt = hk.buildCommandsTable();
            TestAssert.True(rt != null && rt.size() == allCmds!.Length);

            // Remove shortcut
            IJ.run("Remove Shortcut...", "shortcut=*Invert");
            TestAssert.True(!Menus.shortcutInUse("F9"), "Expected F9 shortcut to be removed");
        }
        finally
        {
            Menus.uninstallPlugin("*Invert");
            WindowManager.setTempCurrentImage(null);
        }
    }
}
