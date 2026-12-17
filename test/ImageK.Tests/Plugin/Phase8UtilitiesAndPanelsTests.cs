using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Text;
using FilterBenchmark = ImageK.Plugin.Filter.Benchmark;
using FilterInfo = ImageK.Plugin.Filter.Info;
using FilterPrinter = ImageK.Plugin.Filter.Printer;
using FrameCommands = ImageK.Plugin.Frame.Commands;
using PluginBenchmark = ImageK.Plugin.Benchmark;

namespace ImageK.Tests.Plugin;

internal static class Phase8UtilitiesAndPanelsTests
{
    [TestCase("AboutBox renders image and BrowserLauncher normalizes and opens URLs")]
    public static void TestAboutBoxAndBrowserLauncher()
    {
        var launched = new List<string>();
        try
        {
            var about = new AboutBox();
            about.run("");
            ImagePlus? aboutImp = about.getAboutImage();
            TestAssert.True(aboutImp != null, "AboutBox should produce an ImagePlus");
            TestAssert.Equal(450, aboutImp!.getWidth());
            TestAssert.Equal(300, aboutImp.getHeight());
            TestAssert.Equal(24, aboutImp.getBitDepth());
            string[] lines = about.getAboutLines();
            TestAssert.True(lines.Length >= 7, "AboutBox should produce version/credit lines");
            TestAssert.True(lines[0].Contains(IJ.getFullVersion(), StringComparison.Ordinal));
            TestAssert.True(lines[^1].Contains("public domain", StringComparison.OrdinalIgnoreCase));

            BrowserLauncher.UrlLauncherOverride = url =>
            {
                launched.Add(url);
                return true;
            };
            var launcher = new BrowserLauncher();
            launcher.run("");
            launcher.run("imagej.nih.gov/ij/docs/?v=%version");
            TestAssert.Equal(2, launched.Count);
            TestAssert.Equal(IJ.URL, launched[0]);
            TestAssert.True(launched[1].StartsWith("http://", StringComparison.Ordinal));
            TestAssert.True(launched[1].Contains(IJ.getVersion(), StringComparison.Ordinal));
        }
        finally
        {
            BrowserLauncher.UrlLauncherOverride = null;
            WindowManager.setTempCurrentImage(null);
            Macro.setOptions(null);
        }
    }

    [TestCase("JavaProperties, ThreadLister, and CommandLister collect runtime, thread, and menu data")]
    public static void TestJavaPropertiesThreadListerAndCommandLister()
    {
        try
        {
            var propsPlugin = new JavaProperties();
            string propsText = propsPlugin.getPropertiesText();
            TestAssert.True(propsText.Contains(".NET Version:", StringComparison.Ordinal));
            TestAssert.True(propsText.Contains("IJ.getFullVersion():", StringComparison.Ordinal));
            propsPlugin.run("");
            TextWindow? propsWin = WindowManager.getWindow("Properties") as TextWindow;
            TestAssert.True(propsWin != null, "Properties TextWindow should be registered");
            TestAssert.True(propsWin!.getTextPanel().getLineCount() > 5, "Properties TextPanel should have lines");

            using (var sw = new StringWriter())
            {
                ThreadLister.listAllThreads(sw);
                string directThreads = sw.ToString();
                TestAssert.True(directThreads.Contains("Current Managed Thread:", StringComparison.Ordinal));
            }
            new ThreadLister().run("");
            TextWindow? threadsWin = WindowManager.getWindow("Threads") as TextWindow;
            TestAssert.True(threadsWin != null, "Threads TextWindow should be registered");
            TestAssert.True(threadsWin!.getTextPanel().getLineCount() > 0 &&
                threadsWin.getTextPanel().getLine(0).Contains("Current Managed Thread:", StringComparison.Ordinal));

            var lister = new CommandLister();
            string[] commands = lister.getCommands();
            string[] shortcuts = lister.getShortcuts();
            TestAssert.True(commands.Length > 20, "CommandLister should return installed commands");
            TestAssert.True(shortcuts.Length > 5, "CommandLister should return registered shortcuts");
            lister.run("");
            lister.run("shortcuts");
            TextWindow? cmdWin = WindowManager.getWindow("Commands") as TextWindow;
            TextWindow? scWin = WindowManager.getWindow("Shortcuts") as TextWindow;
            TestAssert.True(cmdWin != null && scWin != null, "CommandLister TextWindows should be registered");
        }
        finally
        {
            foreach (string title in new[] { "Properties", "Threads", "Commands", "Shortcuts" })
            {
                if (WindowManager.getWindow(title) is Form f)
                    f.Close();
            }
        }
    }

    [TestCase("Frame.Commands tracks recent commands and ControlPanel builds menu tree")]
    public static void TestCommandsFrameAndControlPanel()
    {
        string prevCmds = Prefs.get(FrameCommands.CMDS_KEY, "");
        FrameCommands? commandsFrame = null;
        ControlPanel? cp = null;
        try
        {
            commandsFrame = new FrameCommands();
            commandsFrame.setCommands(new[] { "Open...", "Invert", "---------------" });
            string ret = commandsFrame.commandExecuting("Histogram");
            TestAssert.Equal("Histogram", ret);
            // Already pinned command "Invert" should not be duplicated
            commandsFrame.commandExecuting("Invert");
            string[] listed = commandsFrame.getCommands();
            TestAssert.Equal(4, listed.Length);
            TestAssert.Equal("---------------", listed[2]);
            TestAssert.Equal("Histogram", listed[3]);

            commandsFrame.close();
            TestAssert.True(FrameCommands.getInstance() == null, "Commands instance should clear on close");

            cp = new ControlPanel();
            cp.run("");
            TreeNode? root = cp.getRoot();
            TestAssert.True(root != null && root.Nodes.Count >= 6, "ControlPanel root should contain top-level menus");
            TestAssert.True(cp.getTreeCommands().ContainsKey("About ImageJ..."), "ControlPanel should include Help/About ImageJ...");
            string key = cp.pStr2Key("[Control Panel, File, Close]");
            TestAssert.Equal("Control_Panel.File.Close", key);
            TestAssert.Equal("[Control Panel, File, Close]", cp.key2pStr(key));
            int[]? coords = cp.s2ints("10 20 300 400");
            TestAssert.True(coords != null && coords.Length == 4 && coords[2] == 300);
        }
        finally
        {
            if (commandsFrame != null && !commandsFrame.IsDisposed)
                commandsFrame.close();
            Prefs.set(FrameCommands.CMDS_KEY, prevCmds);
            cp?.closeAll();
        }
    }

    [TestCase("NewPlugin creates editors/tables and ScreenGrabber captures active image")]
    public static void TestNewPluginAndScreenGrabber()
    {
        ImagePlus? srcImp = null;
        try
        {
            var np = new NewPlugin();
            np.run("macro");
            Editor? edMacro = np.getEditor();
            TestAssert.True(edMacro != null && edMacro.Text == "Macro.ijm");
            edMacro?.Close();

            np.run("plugin");
            Editor? edPlugin = np.getEditor();
            TestAssert.True(edPlugin != null && edPlugin.Text == "My_Plugin.java");
            TestAssert.True(edPlugin!.getText().Contains("implements PlugIn", StringComparison.Ordinal));
            edPlugin.Close();

            np.run("IJ.log(\"hi\");");
            Editor? edConv = np.getEditor();
            TestAssert.True(edConv != null && edConv.Text == "Converted_Macro.java");
            TestAssert.True(edConv!.getText().Contains("IJ.log(\"hi\");", StringComparison.Ordinal));
            edConv.Close();

            Macro.setOptions("name=DemoTable width=200 height=120");
            np.run("table");
            TextWindow? tableWin = WindowManager.getWindow("DemoTable") as TextWindow;
            TestAssert.True(tableWin != null, "NewPlugin table should create a TextWindow");
            tableWin?.Close();
            Macro.setOptions(null);

            srcImp = NewImage.createByteImage("GrabSrc", 32, 32, 1, NewImage.FILL_RAMP);
            srcImp.setRoi(4, 4, 16, 16);
            WindowManager.setTempCurrentImage(srcImp);
            var grabber = new ScreenGrabber();
            ImagePlus? captured = grabber.captureImage();
            TestAssert.True(captured != null, "ScreenGrabber captureImage should produce an image");
            TestAssert.Equal(32, captured!.getWidth());
            TestAssert.Equal(24, captured.getBitDepth());

            Macro.setOptions("delay=0");
            grabber.run("delay");
        }
        finally
        {
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
            srcImp?.close();
            if (WindowManager.getWindow("DemoTable") is Form f)
                f.Close();
        }
    }

    [TestCase("Benchmarks, Filter.Info, and Filter.Printer run headlessly with expected outputs")]
    public static void TestBenchmarksInfoAndPrinter()
    {
        ImagePlus? rgbSmall = null;
        ImagePlus? rgb512 = null;
        ImagePlus? printSrc = null;
        FilterPrinter.resetDefaults();
        try
        {
            // Filter/Benchmark direct test on 32x32 RGB
            rgbSmall = NewImage.createRGBImage("BenchSmall", 32, 32, 1, NewImage.FILL_RAMP);
            int origPixel = ((ColorProcessor)rgbSmall.getProcessor()).get(10, 10);
            var filterBench = new FilterBenchmark();
            filterBench.setup("", rgbSmall);
            ImageProcessor ipSmall = rgbSmall.getProcessor();
            ipSmall.snapshot();
            filterBench.run(ipSmall);
            TestAssert.Equal(72, filterBench.getCounter());
            TestAssert.Equal(origPixel, ((ColorProcessor)ipSmall).get(10, 10));

            // Plugin/Benchmark 512x512 RGB dispatch check
            rgb512 = NewImage.createRGBImage("Bench512", 512, 512, 1, NewImage.FILL_BLACK);
            WindowManager.setTempCurrentImage(rgb512);
            var pluginBench = new PluginBenchmark();
            pluginBench.run("");
            TestAssert.True(pluginBench.getLastResults() == null, "512x512 RGB should delegate to Filter.Benchmark");

            // Plugin/Benchmark 64x64 full 16-bit benchmark run
            WindowManager.setTempCurrentImage(null);
            ResultsTable rt = pluginBench.runBenchmark(64);
            TestAssert.True(rt.size() == 13, "Benchmark ResultsTable should contain 12 reference rows plus THIS MACHINE");
            bool foundThisMachine = false;
            for (int r = 0; r < rt.size(); r++)
            {
                string comp = rt.getStringValue("Computer", r);
                if (comp.Contains("THIS MACHINE", StringComparison.Ordinal))
                    foundThisMachine = true;
            }
            TestAssert.True(foundThisMachine, "Benchmark ResultsTable should contain THIS MACHINE row");

            // Filter/Info check
            var infoFilter = new FilterInfo();
            infoFilter.setup("", rgbSmall);
            string infoText = infoFilter.getImageInfo(rgbSmall, rgbSmall.getProcessor());
            TestAssert.True(infoText.Contains("32", StringComparison.Ordinal) && infoText.Contains("RGB", StringComparison.Ordinal));

            // Filter/Printer setup + off-screen renderPage check
            printSrc = NewImage.createByteImage("PrintTest", 40, 20, 1, NewImage.FILL_BLACK);
            printSrc.getProcessor().setColor(Color.FromArgb(128, 128, 128));
            printSrc.getProcessor().fill();
            printSrc.setRoi(5, 5, 20, 10);
            WindowManager.setTempCurrentImage(printSrc);

            var printer = new FilterPrinter();
            Macro.setOptions("scale=50 draw center print selection rotate");
            printer.setup("setup", printSrc);
            TestAssert.True(Math.Abs(FilterPrinter.getScaling() - 50.0) < 1e-6);
            TestAssert.True(FilterPrinter.isDrawBorder());
            TestAssert.True(FilterPrinter.isCenter());
            TestAssert.True(FilterPrinter.isLabel());
            TestAssert.True(FilterPrinter.isPrintSelection());
            TestAssert.True(FilterPrinter.isRotate());

            printer.setup("", printSrc);
            using var canvas = new Bitmap(200, 200);
            using (var g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.White);
                printer.renderPage(g, new Rectangle(10, 10, 180, 180));
            }
            bool hasNonWhite = false;
            for (int y = 0; y < canvas.Height && !hasNonWhite; y++)
            {
                for (int x = 0; x < canvas.Width; x++)
                {
                    if (canvas.GetPixel(x, y).ToArgb() != Color.White.ToArgb())
                    {
                        hasNonWhite = true;
                        break;
                    }
                }
            }
            TestAssert.True(hasNonWhite, "Printer.renderPage should draw onto target Graphics");
        }
        finally
        {
            Macro.setOptions(null);
            WindowManager.setTempCurrentImage(null);
            FilterPrinter.resetDefaults();
            rgbSmall?.close();
            rgb512?.close();
            printSrc?.close();
            if (WindowManager.getWindow("Benchmark Results") is Form f)
                f.Close();
        }
    }
}
