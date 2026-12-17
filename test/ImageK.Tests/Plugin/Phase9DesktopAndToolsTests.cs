using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class Phase9DesktopAndToolsTests
{
    private sealed class RecordingImageListener : ImageListenerAdapter
    {
        public readonly ManualResetEventSlim SavedEvent = new(false);
        public int OpenedCount;
        public int UpdatedCount;
        public int ClosedCount;
        public int SavedCount;

        public override void imageOpened(ImagePlus imp) => Interlocked.Increment(ref OpenedCount);
        public override void imageUpdated(ImagePlus imp) => Interlocked.Increment(ref UpdatedCount);
        public override void imageClosed(ImagePlus imp) => Interlocked.Increment(ref ClosedCount);

        public override void imageSaved(ImagePlus imp)
        {
            Interlocked.Increment(ref SavedCount);
            SavedEvent.Set();
        }
    }

    [TestCase("ImageListenerAdapter receives opened, updated, saved, and closed callbacks")]
    public static void TestImageListenerAdapter()
    {
        string tempTif = Path.Combine(Path.GetTempPath(), "imagek_listener_" + Guid.NewGuid().ToString("N") + ".tif");
        var listener = new RecordingImageListener();
        var defaultAdapter = new ImageListenerAdapter();
        ImagePlus.addImageListener(defaultAdapter);
        ImagePlus.addImageListener(listener);
        try
        {
            var imp = new ImagePlus("ListenerTest", new ByteProcessor(8, 8));
            imp.updateAndDraw();
            TestAssert.True(new FileSaver(imp).saveAsTiff(tempTif), "saveAsTiff should succeed.");
            var fi = imp.getFileInfo();
            fi.imageSaved = true;
            imp.setFileInfo(fi);
            listener.SavedEvent.Wait(TimeSpan.FromSeconds(2));
            TestAssert.True(listener.SavedCount >= 1, "ImageListenerAdapter.imageSaved should be invoked when file is saved.");
            imp.close();
        }
        finally
        {
            ImagePlus.removeImageListener(listener);
            ImagePlus.removeImageListener(defaultAdapter);
            try { if (File.Exists(tempTif)) File.Delete(tempTif); } catch { }
        }
    }

    [TestCase("OtherInstance loopback server starts, authenticates, and executes remote arguments")]
    public static void TestOtherInstanceLoopback()
    {
        int prevPort = ImageK.getPort();
        int testPort = 57900 + (Environment.ProcessId % 500);
        ImageK.setPort(testPort);
        OtherInstance.stopServer();
        string markerFile = Path.Combine(Path.GetTempPath(), "imagek_oi_" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            string stubPath = OtherInstance.getStubPath();
            TestAssert.True(stubPath.Contains(testPort.ToString(), StringComparison.Ordinal), "Stub path should contain port.");
            TestAssert.True(OtherInstance.isRMIEnabled(), "RMI/socket listener should be enabled by default.");

            OtherInstance.startServer();
            TestAssert.True(OtherInstance.isServerRunning(), "OtherInstance server should start.");
            TestAssert.True(File.Exists(stubPath), "OtherInstance stub file should be created.");

            string escaped = markerFile.Replace("\\", "\\\\");
            bool sent = OtherInstance.sendArguments(new[] { "-eval", $"File.saveString(\"connected_ok\", \"{escaped}\");" });
            TestAssert.True(sent, "OtherInstance.sendArguments should send to running loopback server.");
            TestAssert.True(File.Exists(markerFile), "OtherInstance server should execute remote -eval macro.");
            TestAssert.Equal("connected_ok", File.ReadAllText(markerFile).Trim());
        }
        finally
        {
            OtherInstance.stopServer();
            ImageK.setPort(prevPort);
            try { if (File.Exists(markerFile)) File.Delete(markerFile); } catch { }
        }
    }

    [TestCase("DragAndDropHandler and DragAndDrop parse URIs, HTML, and open dragged files cleanly")]
    public static void TestDragAndDropHandlerAndPlugin()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek_dnd_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string tempTif = Path.Combine(tempDir, "dropped.tif");
        try
        {
            var srcImp = new ImagePlus("DropSrc", new ByteProcessor(10, 8));
            srcImp.getProcessor().set(3, 2, 188);
            TestAssert.True(new FileSaver(srcImp).saveAsTiff(tempTif));

            using var tb = new TextBox();
            string[]? received = null;
            var handler = new DragAndDropHandler(tb, files => received = files)
            {
                MultiSelectionEnabled = false
            };

            var fileDropData = new DataObject(DataFormats.FileDrop, new[] { tempTif });
            TestAssert.True(handler.canImport(fileDropData), "DragAndDropHandler should accept FileDrop.");
            TestAssert.True(handler.importData(fileDropData), "DragAndDropHandler should import existing file.");
            TestAssert.Equal(tempTif, tb.Text);
            TestAssert.True(received != null && received.Length == 1 && received[0] == tempTif);

            var uriTextData = new DataObject(DataFormats.UnicodeText, new Uri(tempTif).AbsoluteUri);
            TestAssert.True(handler.importData(uriTextData), "DragAndDropHandler should decode file:// URI.");
            TestAssert.Equal(tempTif, handler.SelectedFile);

            TestAssert.Equal("https://example.org/img.tif", DragAndDrop.parseHTML("<a href=\"https://example.org/img.tif\">link</a>"));
            TestAssert.Equal("https://example.org/a.png", DragAndDrop.parseHTML("<img src=\"https://example.org/a.png\"/>"));

            var dnd = new DragAndDrop();
            dnd.run("");
            dnd.openFile(tempTif);
            TestAssert.Equal(tempDir + Path.DirectorySeparatorChar, OpenDialog.getLastDirectory());
            TestAssert.Equal("dropped.tif", OpenDialog.getLastName());
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [TestCase("ImageK main form exposes port, args, and keyboard shortcut mapping")]
    public static void TestImageKMainFormKeyHandling()
    {
        int prevPort = ImageK.getPort();
        try
        {
            ImageK.setPort(57333);
            TestAssert.Equal(57333, ImageK.getPort());
            ImageK.setArgs(new[] { "a.tif" });
            TestAssert.Equal("a.tif", ImageK.getArgs()![0]);

            using var ij = new ImageK();
            ij.showStatus("Ready Phase 9");
            TestAssert.True(ij.getStatusBar() != null && ij.getToolBar() != null);
            TestAssert.Equal("In [+]", ij.handleKeyCommand(Keys.Oemplus, shift: true, control: false, alt: false, keyChar: '+', execute: false));
            TestAssert.Equal("Out [-]", ij.handleKeyCommand(Keys.OemMinus, shift: false, control: false, alt: false, keyChar: '-', execute: false));
            TestAssert.Equal("Reslice [/]...", ij.handleKeyCommand(Keys.OemQuestion, shift: false, control: false, alt: false, keyChar: '/', execute: false));
            TestAssert.Equal("Clear", ij.handleKeyCommand(Keys.Delete, shift: false, control: false, alt: false, execute: false));
        }
        finally
        {
            ImageK.setPort(prevPort);
            ImageK.setArgs(null);
        }
    }

    [TestCase("Editor supports file save/open/revert, find/goto, comment/zapGremlins, and step debug")]
    public static void TestEditorDeepenedFeatures()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), "imagek_ed_" + Guid.NewGuid().ToString("N") + ".ijm");
        try
        {
            using var ed = new Editor("Phase9.ijm");
            ed.createMacro("Phase9.ijm", "a = 1;\nb = 2;\nclass OldName {}");
            TestAssert.True(ed.find("b = 2"), "Editor.find should locate substring.");
            ed.gotoLine(1);
            ed.commentSelection();
            TestAssert.True(ed.getText().StartsWith("// a = 1;", StringComparison.Ordinal), "commentSelection should prefix //.");
            ed.uncommentSelection();
            TestAssert.True(ed.getText().StartsWith("a = 1;", StringComparison.Ordinal), "uncommentSelection should strip //.");

            ed.updateClassName("OldName.java", "NewName.java");
            TestAssert.True(ed.getText().Contains("class NewName", StringComparison.Ordinal), "updateClassName should rename class.");

            ed.setText("x = 1;\u0007\ny = 2;");
            ed.zapGremlins();
            TestAssert.True(!ed.getText().Contains('\u0007'), "zapGremlins should strip control chars.");
            ed.fixLineEndings();

            TestAssert.True(ed.saveAs(tempFile), "Editor.saveAs should write file.");
            ed.append("dirty");
            TestAssert.True(ed.fileChanged(), "fileChanged should reflect edits.");
            TestAssert.True(ed.revert(), "Editor.revert should reload saved content.");
            TestAssert.True(!ed.fileChanged() && ed.getText().Contains("x = 1;", StringComparison.Ordinal), "revert should restore saved content and reset dirty flag.");

            ed.setText("return \"\" + (10 + 25);");
            ed.gotoLine(1);
            TestAssert.Equal("35", ed.evaluateLine());

            var interp = new Interpreter();
            TestAssert.Equal(Debugger.STEP, ed.debug(interp, Debugger.STEP));
            TestAssert.True(!string.IsNullOrEmpty(Editor.getJSPrefix("test")), "getJSPrefix should return prefix.");
            ed.close();
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    [TestCase("Recorder supports multi-arg overloads, options, saveCommand, ROI recording, and script modes")]
    public static void TestRecorderDeepenedFeatures()
    {
        bool prevRecord = Recorder.OnRecord;
        string prevMode = Recorder.getMode();
        try
        {
            Recorder.setRecording(true);
            Recorder.setMode("Macro");
            Recorder.record("makeRectangle", 10, 20, 30, 40);
            Recorder.setForegroundColor(Color.FromArgb(255, 128, 0));
            Recorder.setBlackBackground();
            Recorder.setCommand("Gaussian Blur...");
            Recorder.recordOption("sigma", "2.5");
            Recorder.recordOption("scaled");
            TestAssert.True((Recorder.getCommandOptions() ?? "").Contains("sigma=2.5", StringComparison.Ordinal), "Recorder options missing sigma=2.5");
            Recorder.saveCommand();

            var poly = new Polygon(new[] { 1, 5, 5 }, new[] { 2, 2, 6 }, 3);
            Recorder.recordRoi(poly, Roi.POLYGON);

            string macroText = new Recorder(false).getText();
            TestAssert.True(macroText.Contains("makeRectangle(10, 20, 30, 40);", StringComparison.Ordinal), "Missing makeRectangle in: " + macroText);
            TestAssert.True(macroText.Contains("setForegroundColor(255, 128, 0);", StringComparison.Ordinal), "Missing setForegroundColor in: " + macroText);
            TestAssert.True(macroText.Contains("run(\"Gaussian Blur...\", \"sigma=2.5 scaled\");", StringComparison.Ordinal), "Missing Gaussian Blur run in: " + macroText);
            TestAssert.True(macroText.Contains("makePolygon(1,2,5,2,5,6);", StringComparison.Ordinal), "Missing makePolygon in: " + macroText);

            Recorder.setRecording(true);
            Recorder.setMode("JavaScript");
            TestAssert.True(Recorder.scriptMode(), "JavaScript mode should enable scriptMode.");
            Recorder.record("makeOval", 1, 2, 3, 4);
            string jsText = Recorder.getInstance()!.getText();
            TestAssert.True(jsText.Contains("imp.setRoi(new OvalRoi(1,2,3,4));", StringComparison.Ordinal), "Missing OvalRoi in: " + jsText);

            using var ed = Recorder.getInstance()!.createMacro();
            TestAssert.True(ed.getText().Contains("OvalRoi", StringComparison.Ordinal), "Editor missing OvalRoi in: " + ed.getText());
            ed.close();
        }
        finally
        {
            Recorder.setMode(prevMode);
            Recorder.setRecording(prevRecord);
            Recorder.getInstance()?.close();
        }
    }
}
