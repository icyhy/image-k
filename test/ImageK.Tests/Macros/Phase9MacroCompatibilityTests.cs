using System;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;

namespace ImageK.Tests.Macros;

internal static class Phase9MacroCompatibilityTests
{
    [TestCase("Macro Math.* namespace executes erf, round, map, and constrain with ImageJ semantics")]
    public static void TestMathNamespaceFunctions()
    {
        string script = @"
            e0 = Math.erf(0);
            e1 = Math.erf(1);
            r = Math.round(-2.5);
            m = Math.map(5, 0, 10, 0, 100);
            c = Math.constrain(15, 0, 10);
            return '' + e0 + '|' + round(e1 * 1000) + '|' + r + '|' + m + '|' + c;
        ";
        var interp = new Interpreter();
        string? res = interp.run(script, "");
        TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Math macro failed");
        TestAssert.Equal("0|843|-2|50|10", res);
    }

    [TestCase("Macro Array.* namespace executes sequence, invert, delete, filter, findMaxima, fourier, getVertexAngles, and show")]
    public static void TestArrayNamespaceFunctions()
    {
        string script = @"
            seq = Array.sequence(5);
            inv = Array.invert(Array.copy(seq));
            del = Array.delete(seq, 2);
            strs = newArray('alpha', 'img_01', 'beta', 'img_02');
            flt = Array.filter(strs, 'img');
            peaks = newArray(0, 5, 1, 0, 8, 2, 0);
            mx = Array.findMaxima(peaks, 2);
            sig = newArray(1, 0, -1, 0, 1, 0, -1, 0);
            fft = Array.fourier(sig, 'hamming');
            px = newArray(0, 10, 10, 0);
            py = newArray(0, 0, 10, 10);
            ang = Array.getVertexAngles(px, py, 1);
            Array.show('ArrTbl', px, py);
            rows = Table.size('ArrTbl');
            return '' + inv[0] + '|' + del.length + '|' + flt.length + '|' + mx.length + '|' + fft.length + '|' + round(ang[0]) + '|' + rows;
        ";
        var interp = new Interpreter();
        string? res = interp.run(script, "");
        TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Array macro failed");
        TestAssert.Equal("4|4|2|2|4|90|4", res);
    }

    [TestCase("Macro File.* namespace executes mkdir, isFile, getAbsolutePath, lastModified, separator, open, print(f), and close")]
    public static void TestFileNamespaceAndHandleIO()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek-p92-file-" + Guid.NewGuid().ToString("N"));
        string subDir = Path.Combine(tempDir, "nested").Replace('\\', '/');
        string filePath = Path.Combine(subDir, "out.txt").Replace('\\', '/');
        try
        {
            string script = $@"
                File.mkdir('{subDir}');
                f = File.open('{filePath}');
                print(f, 'line1');
                print(f, 'line2');
                File.close(f);
                isF = File.isFile('{filePath}');
                absP = File.getAbsolutePath('{filePath}');
                lm = File.lastModified('{filePath}');
                sep = File.separator;
                txt = File.openAsString('{filePath}');
                return isF + '|' + (lengthOf(absP) > 0) + '|' + (lengthOf(lm) > 5) + '|' + (lengthOf(sep) == 1) + '|' + (indexOf(txt, 'line2') >= 0);
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "File macro failed");
            TestAssert.Equal("1|1|1|1|1", res);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("Macro IJ.* namespace and call() execute pad, checksum, and .NET static reflection")]
    public static void TestIJNamespaceAndReflectionCall()
    {
        string prevVal = Prefs.get("phase92.key", "");
        try
        {
            string script = @"
                p = IJ.pad(7, 3);
                ver1 = IJ.getFullVersion();
                md5 = IJ.checksum('MD5 string', 'abc');
                ver2 = call('ij.IJ.getFullVersion');
                call('ij.Prefs.set', 'phase92.key', 'ok_val');
                got = call('ij.Prefs.get', 'phase92.key', 'fallback');
                return p + '|' + (ver1 == ver2 && lengthOf(ver1) > 0) + '|' + md5 + '|' + got;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "IJ/call macro failed");
            TestAssert.Equal("007|1|900150983cd24fb0d6963f7d28e17f72|ok_val", res);
        }
        finally
        {
            Prefs.set("phase92.key", prevVal);
        }
    }

    [TestCase("Macro RoiManager.* namespace executes add, size, select, getName, getIndex, setGroup, translate, scale, and delete")]
    public static void TestRoiManagerNamespaceFunctions()
    {
        try
        {
            string script = @"
                setBatchMode(true);
                newImage('rm-test', '8-bit black', 64, 64, 1);
                roiManager('reset');
                makeRectangle(4, 6, 10, 12);
                roiManager('add');
                makeRectangle(20, 20, 8, 8);
                roiManager('add');
                c1 = RoiManager.size();
                RoiManager.select(0);
                n0 = RoiManager.getName(0);
                idx0 = RoiManager.getIndex(n0);
                RoiManager.setGroup(3);
                RoiManager.selectGroup(3);
                RoiManager.translate(5, 6);
                RoiManager.scale(2, 2, 0);
                RoiManager.delete(0);
                c2 = RoiManager.size();
                close();
                return '' + c1 + '|' + (idx0 == 0) + '|' + c2;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "RoiManager macro failed");
            TestAssert.Equal("2|1|1", res);
        }
        finally
        {
            Interpreter.setBatchMode(false);
            WindowManager.setTempCurrentImage(null);
            RoiManager.getInstance2()?.reset();
        }
    }

    [TestCase("Macro Overlay.* namespace executes drawing primitives, addSelection, bounds, stroke color, hide/show, and removeRoi")]
    public static void TestOverlayNamespaceFunctions()
    {
        try
        {
            string script = @"
                setBatchMode(true);
                newImage('ov-test', '8-bit black', 64, 64, 1);
                Overlay.drawRect(2, 4, 10, 12);
                Overlay.drawEllipse(5, 6, 8, 8);
                Overlay.drawString('hi', 4, 10);
                Overlay.show();
                makeRectangle(10, 10, 15, 20);
                Overlay.addSelection('red', 2);
                s1 = Overlay.size;
                Overlay.getBounds(0, bx, by, bw, bh);
                Overlay.setStrokeColor('green');
                Overlay.hide();
                h1 = Overlay.hidden;
                Overlay.show();
                h0 = Overlay.hidden;
                Overlay.removeRoi(0);
                s2 = Overlay.size;
                close();
                return '' + s1 + '|' + round(bx) + ',' + round(bw) + '|' + h1 + '|' + h0 + '|' + s2;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Overlay macro failed");
            TestAssert.Equal("4|2,10|1|0|3", res);
        }
        finally
        {
            Interpreter.setBatchMode(false);
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("Macro Plot.* namespace executes create, setLimits, getLimits, add, addText, objectCount, show, and getValues")]
    public static void TestPlotNamespaceFunctions()
    {
        try
        {
            string script = @"
                setBatchMode(true);
                xs = newArray(1, 2, 3, 4);
                ys = newArray(10, 25, 40, 80);
                Plot.create('P9', 'X', 'Y', xs, ys);
                Plot.setLimits(0, 10, 0, 100);
                Plot.getLimits(x0, x1, y0, y1);
                Plot.add('circle', xs, ys);
                Plot.addText('lbl', 0.2, 0.5);
                n = Plot.objectCount;
                Plot.show();
                Plot.getValues(vx, vy);
                close();
                return '' + x1 + '|' + y1 + '|' + (n >= 3) + '|' + vx.length + '|' + vy[3];
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Plot macro failed");
            TestAssert.Equal("10|100|1|4|80", res);
        }
        finally
        {
            Interpreter.setBatchMode(false);
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("StartupMacros default built-in tools and Action Tool/global var macros install and execute")]
    public static void TestStartupMacrosCompatibility()
    {
        const string defaultStartupMacros = @"// Default startup macros

  macro ""Developer Menu Built-in Tool"" {}
  macro ""Brush Built-in Tool"" {}
  macro ""Flood Filler Built-in Tool"" {}
  macro ""Arrow Built-in Tool"" {}
";
        var installer = new MacroInstaller();
        int builtInShortcuts = installer.install(defaultStartupMacros);
        TestAssert.Equal(0, builtInShortcuts);
        TestAssert.Equal(4, installer.getMacroCount());

        const string customStartupMacros = @"
var gCount = 10;

function bump(d) {
    return gCount + d;
}

macro ""Bump Test"" {
    IJ.log(""bump="" + bump(5));
}

macro ""Sample Action Tool - C000T3f18S"" {
    IJ.log(""sampleTool"");
}
";
        var installer2 = new MacroInstaller();
        installer2.install(customStartupMacros);
        TestAssert.Equal(2, installer2.getMacroCount());
        TestAssert.True(MacroInstaller.isMacroCommand("Bump Test"), "Bump Test should be registered");
        TestAssert.True(MacroInstaller.runMacroCommand("Bump Test"), "Bump Test should execute");
        TestAssert.True(IJ.getLog().Contains("bump=15", StringComparison.Ordinal), "Expected bump=15 in IJ log");
    }

    [TestCase("Macro Array.* and File.* cover mixed concat, findMinima, delete NaN/strings, print prefix, and copy/rename/raw/defaultDir")]
    public static void TestArrayAndFileEdgeCases()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek-p92-edge-" + Guid.NewGuid().ToString("N"));
        string prevDefaultDir = OpenDialog.getDefaultDirectory();
        Directory.CreateDirectory(tempDir);
        string srcPath = Path.Combine(tempDir, "src.txt").Replace('\\', '/');
        string copyPath = Path.Combine(tempDir, "copy.txt").Replace('\\', '/');
        string renamedPath = Path.Combine(tempDir, "renamed.txt").Replace('\\', '/');
        string defaultDirForward = tempDir.Replace('\\', '/');
        try
        {
            string script = $@"
                mixed = Array.concat(newArray(1, 2), 3, 'four');
                vals = newArray(10, 2, 10, 1, 10);
                mins = Array.findMinima(vals, 2);
                withNan = newArray(1, NaN, 2, NaN);
                cleanNum = Array.delete(withNan, NaN);
                strs = newArray('a', 'b', 'a');
                cleanStr = Array.delete(strs, 'a');
                Array.print('tag:', newArray(7, 8));

                File.saveString('abcdef', '{srcPath}');
                File.append('gh', '{srcPath}');
                File.copy('{srcPath}', '{copyPath}');
                File.rename('{copyPath}', '{renamedPath}');
                dlm = File.dateLastModified('{renamedPath}');
                raw4 = File.openAsRawString('{renamedPath}', 4);
                File.setDefaultDir('{defaultDirForward}');
                gotDef = File.getDefaultDir();
                delOk = File.delete('{renamedPath}');
                stillExists = File.exists('{renamedPath}');
                return '' + mixed.length + '|' + mixed[3] + '|' + mins.length + '|' + cleanNum.length + '|' + cleanStr.length
                    + '|' + (lengthOf(dlm) > 5) + '|' + raw4 + '|' + (lengthOf(gotDef) > 0) + '|' + delOk + '|' + stillExists;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Array/File edge macro failed");
            TestAssert.Equal("4|four|2|2|1|1|abcd|1|1|0", res);
            TestAssert.True(IJ.getLog().Contains("tag: 7, 8", StringComparison.Ordinal), "Expected Array.print prefix output in log");
        }
        finally
        {
            OpenDialog.setDefaultDirectory(prevDefaultDir ?? "");
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("Macro IJ.* and call() cover SHA-256/file checksum, deleteRows, numeric string->int overload, and missing target error")]
    public static void TestIJAndCallNumericOverloadsAndErrors()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek-p92-ij-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string sampleFile = Path.Combine(tempDir, "hash.txt").Replace('\\', '/');
        try
        {
            var rt = Analyzer.getResultsTable();
            rt.reset();
            for (int i = 0; i < 3; i++)
            {
                rt.incrementCounter();
                rt.addValue("Val", i + 10);
            }

            string script = $@"
                sha = IJ.checksum('SHA-256 string', 'abc');
                File.saveString('abc', '{sampleFile}');
                fmd5 = IJ.checksum('MD5 file', '{sampleFile}');
                fm = IJ.freeMemory();
                cm = IJ.currentMemory();
                mm = IJ.maxMemory();
                IJ.deleteRows(0, 1);
                padded = call('ij.IJ.pad', '42', '5');
                ver = call('ImageK.IJ.getFullVersion');
                return sha + '|' + fmd5 + '|' + (lengthOf(fm) > 0) + '|' + (lengthOf(cm) > 0) + '|' + (lengthOf(mm) > 0)
                    + '|' + padded + '|' + (lengthOf(ver) > 0);
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "IJ/call edge macro failed");
            TestAssert.Equal(
                "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad|900150983cd24fb0d6963f7d28e17f72|1|1|1|00042|1",
                res);
            TestAssert.Equal(1, Analyzer.getResultsTable().size());

            var missingClassInterp = new Interpreter();
            bool missingClassThrew = false;
            try { missingClassInterp.run("call('ij.NoSuchClass.foo');", ""); }
            catch (Exception) { missingClassThrew = true; }
            TestAssert.True(missingClassThrew && missingClassInterp.wasError, "Missing class should abort and set interp.wasError");

            var missingMethodInterp = new Interpreter();
            bool missingMethodThrew = false;
            try { missingMethodInterp.run("call('ij.IJ.noSuchMethod');", ""); }
            catch (Exception) { missingMethodThrew = true; }
            TestAssert.True(missingMethodThrew && missingMethodInterp.wasError, "Missing method should abort and set interp.wasError");
        }
        finally
        {
            Analyzer.getResultsTable().reset();
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("Macro RoiManager.* and Overlay.* cover selectByName, setPosition, rotate, path drawing, move/copy/paste/measure/xor/fill without bmp leak")]
    public static void TestRoiManagerAndOverlayAdvancedOperations()
    {
        try
        {
            string script = @"
                setBatchMode(true);
                newImage('rgb-rm-ov', 'RGB black', 64, 64, 1);
                roiManager('reset');
                makeRectangle(6, 8, 12, 6);
                Roi.setName('boxA');
                roiManager('add');
                RoiManager.selectByName('boxA');
                selCnt = RoiManager.selected();
                RoiManager.setPosition(1);
                RoiManager.rotate(90);

                Overlay.moveTo(2, 2);
                Overlay.lineTo(12, 2);
                Overlay.drawLine(2, 2, 2, 12);
                Overlay.add();
                Overlay.show();
                makeRectangle(10, 10, 14, 14);
                Overlay.addSelection('red', 1);
                makeRectangle(14, 14, 14, 14);
                Overlay.addSelection('blue', 1);
                idx = Overlay.indexAt(16, 16);
                tp = Overlay.getType(1);
                Overlay.moveSelection(1, 20, 20);
                Overlay.getBounds(1, mx, my, mw, mh);
                Overlay.copy();
                Overlay.clear();
                clearedSize = Overlay.size;
                Overlay.paste();
                pastedSize = Overlay.size;
                Overlay.measure();
                Overlay.xor(newArray(1, 2));
                hasRoi = selectionType() >= 0;
                Overlay.fill('white');
                close();
                return '' + selCnt + '|' + (idx >= 0) + '|' + (tp >= 0) + '|' + round(mx) + ',' + round(my)
                    + '|' + clearedSize + '|' + (pastedSize >= 2) + '|' + hasRoi;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "RoiManager/Overlay advanced macro failed");
            TestAssert.Equal("1|1|1|20,20|0|1|1", res);
            TestAssert.Equal(0, Directory.GetFiles(Environment.CurrentDirectory, "*after_text.bmp").Length);
        }
        finally
        {
            Interpreter.setBatchMode(false);
            WindowManager.setTempCurrentImage(null);
            Analyzer.getResultsTable().reset();
            RoiManager.getInstance2()?.reset();
        }
    }

    [TestCase("Macro Plot.* covers 3-arg create, styling, replace, drawLine/Vectors/Shapes, histogram, removeNaNs, frame bounds, and showValues")]
    public static void TestPlotAdvancedDrawingStylingAndExport()
    {
        try
        {
            string script = @"
                setBatchMode(true);
                xs = newArray(1, 2, 3, 4);
                ys = newArray(5, 15, 25, 45);
                Plot.create('EmptyPlot', 'X', 'Y');
                Plot.setFrameSize(320, 200);
                Plot.setLimits(0, 20, 0, 50);
                Plot.setColor('red', 'blue');
                Plot.setBackgroundColor('white');
                Plot.setXYLabels('Time', 'Signal');
                Plot.setFormatFlags('1100');
                Plot.add('line', xs, ys);
                Plot.replace(0, 'circle', xs, ys);
                Plot.setStyle(0, 'red,none,2.0,Circle');
                Plot.drawLine(1, 1, 10, 20);
                Plot.drawNormalizedLine(0.1, 0.1, 0.9, 0.9);
                x1 = newArray(2, 4);
                y1 = newArray(5, 10);
                x2 = newArray(6, 8);
                y2 = newArray(15, 20);
                Plot.drawVectors(x1, y1, x2, y2);
                lefts = newArray(2, 8);
                tops = newArray(30, 40);
                rights = newArray(6, 12);
                bottoms = newArray(10, 15);
                Plot.drawShapes('rectangles', lefts, tops, rights, bottoms);
                vals = newArray(1, 2, 2, 3, 4, 4, 5);
                Plot.addHistogram(vals, 2);
                Plot.removeNaNs();
                Plot.getFrameBounds(fx, fy, fw, fh);
                Plot.show();
                Plot.showValues('PlotTbl');
                rows = Table.size('PlotTbl');
                close();
                return '' + (fw > 0 && fh > 0) + '|' + rows;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Plot advanced macro failed");
            TestAssert.Equal("1|4", res);
        }
        finally
        {
            Interpreter.setBatchMode(false);
            WindowManager.setTempCurrentImage(null);
        }
    }
}
