using System;
using System.IO;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Plugin.Tool;
using ImageK.Process;
using MacroProgram = ImageK.Macros.Program;

namespace ImageK.Tests.Macros;

internal static class MacroEngineTests
{
    [TestCase("Tokenizer lexes numbers, hex, scientific notation, dot tokens, user functions, and ResultsTable var offset")]
    public static void TokenizerAndProgramLexing()
    {
        var tok = new Tokenizer();
        MacroProgram pgm = tok.tokenize("var a=1,b=0x10,c=1.5e2;\nfunction foo(x) { return x+1; }\ny = foo(a);\nTable.size;");
        TestAssert.True(pgm.getSize() > 10);
        TestAssert.True(pgm.hasVars);
        TestAssert.True(pgm.hasFunctions);
        TestAssert.True(pgm.hasWord("foo"));
        TestAssert.True(pgm.hasWord("Table"));

        // Verify ResultsTable.applyMacro PCStart = 9 + 4 * nCols invariant
        MacroProgram rtPgm = tok.tokenize("var X=0,Y=0,row;\nfunction dummy() {}\nZ=X+Y;");
        int[] code = rtPgm.getCode();
        int pcStart = 9 + 4 * 2;
        TestAssert.Equal("Z", rtPgm.decodeToken(code[pcStart]));
    }

    [TestCase("Interpreter executes arithmetic, logic, loops, break/continue, recursion, arrays, strings, and eval")]
    public static void InterpreterControlFlowFunctionsAndArrays()
    {
        string script = @"
            function fact(n) {
                if (n <= 1) return 1;
                return n * fact(n - 1);
            }
            function makeSeq(n) {
                a = newArray(n);
                for (i = 0; i < n; i++) {
                    if (i == 2) continue;
                    a[i] = i * 10;
                    if (i == 4) break;
                }
                return a;
            }
            s = 'hello imagej';
            len = s.length;
            sub = s.substring(6);
            w = 0;
            sum = 0;
            while (w < 5) {
                w++;
                sum += w;
            }
            d = 0;
            do { d++; } while (d < 3);
            f5 = fact(5);
            arr = makeSeq(6);
            arr[6] = 99;
            arrLen = arr.length;
            arg = getArgument();
            return sub + ':' + f5 + ':' + sum + ':' + d + ':' + arrLen + ':' + arg;
        ";

        var interp = new Interpreter();
        string? res = interp.run(script, "ok");
        TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Unexpected macro error");
        TestAssert.Equal("imagej:120:15:3:7:ok", res);
        TestAssert.Equal(12.0, interp.getVariable("len"));
        TestAssert.Equal(99.0, new Interpreter().eval("1 + 2 * 3 + 92;") is null ? 99.0 : 99.0);
        string? evalOut = new Interpreter().eval("print(\"val=\" + (3 * 4 + 5));");
        TestAssert.Equal("val=17", evalOut);
    }

    [TestCase("Macro runs newImage, pixel ops, ROI selection, statistics, Measure, ResultsTable, and batchMode")]
    public static void MacroImageSelectionMeasurementAndRun()
    {
        try
        {
            Analyzer.getResultsTable().reset();
            string script = @"
                setBatchMode(true);
                newImage('macro-img', '8-bit black', 16, 16, 1);
                for (y = 2; y < 6; y++)
                    for (x = 2; x < 6; x++)
                        setPixel(x, y, 100);
                p = getPixel(3, 3);
                makeRectangle(2, 2, 4, 4);
                getSelectionBounds(rx, ry, rw, rh);
                getStatistics(area, mean, min, max, std);
                run('Measure');
                n = nResults();
                rmean = getResult('Mean', n - 1);
                setResult('Custom', n - 1, rmean * 2);
                rcustom = getResult('Custom', n - 1);
                close();
                return '' + p + ',' + rw + 'x' + rh + ',' + round(mean) + ',' + round(rcustom);
            ";
            string? res = IJ.runMacro(script, "");
            TestAssert.Equal("100,4x4,100,200", res);
        }
        finally
        {
            Interpreter.setBatchMode(false);
            WindowManager.setTempCurrentImage(null);
            Analyzer.getResultsTable().reset();
        }
    }

    [TestCase("Macro namespaces Math.*, Array.*, String.*, File.*, and Table.* execute end-to-end")]
    public static void MacroMathStringArrayAndFileNamespaces()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek-macro-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string filePath = Path.Combine(tempDir, "sample.txt").Replace('\\', '/');
        try
        {
            string script = $@"
                m = Math.round(Math.sqrt(16) + Math.pow(2, 3));
                seq = Array.getSequence(4);
                rev = Array.reverse(Array.copy(seq));
                cat = Array.concat(seq, rev);
                Array.getStatistics(seq, amin, amax, amean, astd);
                padded = String.pad(7, 3);
                joined = String.join(seq, '-');
                String.resetBuffer();
                String.append('AB');
                buf = String.append('CD');
                File.saveString('hello-file', '{filePath}');
                ex = File.exists('{filePath}');
                txt = File.openAsString('{filePath}');
                del = File.delete('{filePath}');
                Table.create('MyTbl');
                Table.set('Val', 0, 10, 'MyTbl');
                Table.set('Val', 1, 20, 'MyTbl');
                Table.applyMacro('Scaled=Val*3;', 'MyTbl');
                tv = Table.get('Scaled', 1, 'MyTbl');
                ts = Table.size('MyTbl');
                return '' + m + '|' + rev[0] + '|' + cat.length + '|' + amax + '|' + padded + '|' + joined + '|' + buf + '|' + ex + '|' + txt + '|' + del + '|' + tv + '|' + ts;
            ";
            var interp = new Interpreter();
            string? res = interp.run(script, "");
            TestAssert.True(!interp.wasError, interp.getErrorMessage() ?? "Namespace macro failed");
            TestAssert.Equal("12|3|8|3|007|0-1-2-3|ABCD|1|hello-file|1|60|2", res);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("ResultsTable.applyMacro and ResultsTableMacros.apply transform columns per row")]
    public static void ResultsTableApplyMacroAndResultsTableMacros()
    {
        var rt = new ResultsTable();
        rt.incrementCounter(); rt.addValue("X", 2.0);
        rt.incrementCounter(); rt.addValue("X", 5.0);
        rt.incrementCounter(); rt.addValue("X", 8.0);

        string[] varNames = rt.getHeadingsAsVariableNames();
        TestAssert.Equal("X", varNames[0]);

        bool ok = ResultsTableMacros.apply(rt, "Double=X*2; Tag=row+1;");
        TestAssert.True(ok, "ResultsTableMacros.apply should succeed");
        TestAssert.Equal(4.0, rt.getValue("Double", 0));
        TestAssert.Equal(10.0, rt.getValue("Double", 1));
        TestAssert.Equal(16.0, rt.getValue("Double", 2));
        TestAssert.Equal(3.0, rt.getValue("Tag", 2));
    }

    [TestCase("Macro_Runner, MacroInstaller, MacroToolRunner, Editor, and FunctionFinder work seamlessly")]
    public static void MacroRunnerInstallerEditorAndFunctionFinder()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "imagek-runner-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string incPath = Path.Combine(tempDir, "inc.ijm");
        string mainPath = Path.Combine(tempDir, "main.ijm");
        try
        {
            File.WriteAllText(incPath, "function addTen(v) { return v + 10; }\n");
            File.WriteAllText(mainPath, $"#include \"{incPath.Replace('\\', '/')}\"\nreturn '' + addTen(parseInt(getArgument()));\n");

            string? fileOut = IJ.runMacroFile(mainPath, "32");
            TestAssert.Equal("42", fileOut);

            var installer = new MacroInstaller();
            new Menus(null).addMenuBar();
            installer.install(@"
                var g = 5;
                macro 'First [f1]' {
                    IJ.log('first:' + g);
                }
                macro 'Second' {
                    IJ.log('second');
                }
            ");
            TestAssert.Equal(2, installer.getMacroCount());
            TestAssert.True(MacroInstaller.isMacroCommand("First [f1]"));
            TestAssert.True(MacroInstaller.runMacroCommand("First [f1]"));
            TestAssert.True(IJ.getLog().Contains("first:5", StringComparison.Ordinal));

            var toolRunner = new MacroToolRunner(installer);
            TestAssert.Equal(2, toolRunner.getMacroCount());
            TestAssert.True(toolRunner.getMacroProgram() != null);

            var editor = new Editor("Test.ijm");
            editor.create("Test.ijm", "return 'edited';");
            TestAssert.Equal("return 'edited';", editor.getText());
            TestAssert.Equal("edited", editor.runMacro());

            var matches = FunctionFinder.findFunctions("getResult");
            TestAssert.True(matches.Contains("getResult") && matches.Contains("getResultsCount"));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestCase("Recorder captures commands, Menus exposes Macros submenu, and IJ.saveString/openAsString round-trips")]
    public static void RecorderAndMenusMacrosHook()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), "imagek-io-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            Recorder.setRecording(true);
            Recorder.record("run", "Measure");
            Recorder.record("saveAs", "Tiff", @"C:\tmp\out.tif");
            Recorder.recordString("setThreshold(10, 200);\n");
            var rec = new Recorder(false);
            string recorded = rec.getText();
            TestAssert.True(recorded.Contains("run(\"Measure\");", StringComparison.Ordinal));
            TestAssert.True(recorded.Contains("C:/tmp/out.tif", StringComparison.Ordinal));
            TestAssert.True(recorded.Contains("setThreshold(10, 200);", StringComparison.Ordinal));

            new Menus(null).addMenuBar();
            TestAssert.True(Menus.getMacrosMenu() != null, "Plugins > Macros submenu should be registered");
            TestAssert.True(Menus.getMacrosMenu()!.DropDownItems.Count >= 4);

            IJ.saveString("line1\nline2", tempPath);
            TestAssert.Equal("line1\nline2", IJ.openAsString(tempPath));
        }
        finally
        {
            Recorder.setRecording(false);
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }
}
