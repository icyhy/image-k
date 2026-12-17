using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Process/Batch/Macro and Process/Batch/Virtual Stack commands. */
    public class BatchProcessor : PlugIn
    {
        private const string MACRO_FILE_NAME = "BatchMacro.ijm";
        private static readonly string[] formats = { "TIFF", "8-bit TIFF", "JPEG", "GIF", "PNG", "PGM", "BMP", "FITS", "Text Image", "ZIP", "Raw" };
        private static string format = Prefs.get("batch.format", formats[0]);

        private static readonly string[] code = {
            "[Select from list]",
            "Add Border",
            "Convert to RGB",
            "Crop",
            "Gaussian Blur",
            "Invert",
            "Label",
            "Timestamp",
            "Max Dimension",
            "Measure",
            "Print Index and Title",
            "Resize",
            "Scale",
            "Show File Info",
            "Unsharp Mask",
        };

        private const string help = "<html>"
            + "<h1>Process&gt;Batch&gt;Virtual Stack</h1>"
            + "<font size=+1>"
            + "This command runs macro code on each image in a virtual stack.<br>"
            + "The processed images are saved in the <i>Output</i> folder,<br>"
            + "in the specified <i>Format</i>, allowing them to be opened as a<br>"
            + "virtual stack. Make sure the <i>Output</i> folder is empty<br>"
            + "before clicking on <i>Process</i>.<br>"
            + "<br>"
            + "In the macro code, the 'i' (slice index) and 'n' (stack size) variables<br>"
            + "are predefined. Call <i>setOption('SaveBatchOutput',false)</i> to<br>"
            + "prevent the image currently being processed from being saved,<br>"
            + "effectively removing it from the output virtual stack.<br> <br>"
            + "</font>";

        private string macro = "";
        private int testImage;
        private Button input, output, openBtn, saveBtn, testBtn;
        private TextBox inputDir, outputDir;
        private GenericDialog gd;
        private Thread thread;
        private ImagePlus virtualStack;
        private ImagePlus outputImage;
        private bool errorDisplayed;
        private string filter;
        private static bool _saveOutput = true;

        public void run(string arg)
        {
            if ("stack".Equals(arg))
            {
                virtualStack = IJ.getImage();
                if (virtualStack == null)
                {
                    IJ.noImage();
                    return;
                }
                if (virtualStack.getStackSize() == 1)
                {
                    error("This command requires a stack or virtual stack.");
                    return;
                }
            }
            string macrosDir = IJ.getDirectory("macros");
            string macroPath = !string.IsNullOrEmpty(macrosDir) ? Path.Combine(macrosDir, MACRO_FILE_NAME) : null;
            macro = (!string.IsNullOrEmpty(macroPath) && File.Exists(macroPath)) ? IJ.openAsString(macroPath) : "";
            if (macro == null)
                macro = "";
            else if (macro.StartsWith("Error: "))
            {
                IJ.ShowStatus(macro.Substring(7) + ": " + macroPath);
                macro = "";
            }
            if (!showDialog()) return;
            string inputPath = null;
            if (virtualStack == null)
            {
                inputPath = inputDir.Text;
                if (string.IsNullOrEmpty(inputPath))
                {
                    error("Please choose an input folder");
                    return;
                }
                inputPath = addSeparator(inputPath);
                if (!Directory.Exists(inputPath))
                {
                    error("Input does not exist or is not a folder\n \n" + inputPath);
                    return;
                }
            }
            string outputPath = addSeparator(outputDir.Text);
            if (!string.IsNullOrEmpty(outputPath) && !Directory.Exists(outputPath))
            {
                error("Output does not exist or is not a folder\n \n" + outputPath);
                return;
            }
            if (string.IsNullOrEmpty(macro))
            {
                error("There is no macro code in the text area");
                return;
            }
            ImageK ij = IJ.GetInstance();
            if (ij != null && ij.getProgressBar() != null)
                ij.getProgressBar().setBatchMode(true);
            IJ.resetEscape();
            if (virtualStack != null)
                processVirtualStack(outputPath);
            else
                processFolder(inputPath, outputPath);
            IJ.showProgress(1, 1);
            if (virtualStack == null)
                Prefs.set("batch.input", inputDir.Text);
            Prefs.set("batch.output", outputDir.Text);
            Prefs.set("batch.format", format);
            if (gd.getTextArea1() != null && !string.IsNullOrEmpty(gd.getTextArea1().Text))
                macro = gd.getTextArea1().Text;
            if (!string.IsNullOrEmpty(macro) && !string.IsNullOrEmpty(macrosDir) && Directory.Exists(macrosDir))
                IJ.saveString(macro, macroPath);
        }

        internal bool showDialog()
        {
            string macroOptions = Macro.GetOptions();
            validateFormat();
            gd = GUI.newNonBlockingDialog("Batch Process");
            addPanels(gd);
            gd.setInsets(15, 0, 5);
            gd.addChoice("Output_format:", formats, format);
            gd.setInsets(0, 0, 5);
            gd.addChoice("Add macro code:", code, code[0]);
            if (virtualStack == null)
                gd.addStringField("File name contains:", "", 10);
            gd.setInsets(15, 10, 0);
            Size screen = IJ.getScreenSize();
            gd.addTextAreas(macro, null, screen.Width <= 600 ? 10 : 15, 60);
            addButtons(gd);
            gd.setOKLabel("Process");
            ArrayList choices = gd.getChoices();
            if (choices != null && choices.Count > 1 && choices[1] is ComboBox choice)
                choice.SelectedIndexChanged += onChoiceChanged;
            if (virtualStack != null)
                gd.addHelp(help);
            gd.showDialog();
            format = gd.getNextChoice();
            if (virtualStack == null)
                filter = gd.getNextString();
            macro = gd.getNextText();
            if (macroOptions != null)
            {
                if (virtualStack == null && inputDir != null)
                {
                    string inOpt = Macro.getValue(macroOptions, "input", null);
                    if (inOpt != null) inputDir.Text = inOpt;
                }
                if (outputDir != null)
                {
                    string outOpt = Macro.getValue(macroOptions, "output", null);
                    if (outOpt != null) outputDir.Text = outOpt;
                }
                string codeOpt = Macro.getValue(macroOptions, "code", null) ?? Macro.getValue(macroOptions, "macro", null);
                if (codeOpt != null)
                {
                    macro = codeOpt;
                    if (gd.getTextArea1() != null)
                        gd.getTextArea1().Text = macro;
                }
            }
            return !gd.wasCanceled();
        }

        internal void processVirtualStack(string outputPath)
        {
            ImageStack stack = virtualStack.getStack();
            int n = stack.size();
            int index = 0;
            for (int i = 1; i <= n; i++)
            {
                if (IJ.escapePressed()) break;
                IJ.showProgress(i, n);
                ImageProcessor ip = stack.getProcessor(i);
                if (ip == null) return;
                ImagePlus imp = new ImagePlus(i + "/" + n, ip);
                if (!string.IsNullOrEmpty(macro))
                {
                    if (!runMacro("i=" + (index++) + ";" + "n=" + n + ";" + macro, imp))
                        break;
                }
                if (_saveOutput && !string.IsNullOrEmpty(outputPath))
                {
                    if (format.Equals("8-bit TIFF") || format.Equals("GIF"))
                    {
                        if (imp.getBitDepth() == 24)
                            IJ.run(imp, "8-bit Color", "number=256");
                        else
                            IJ.run(imp, "8-bit", "");
                    }
                    IJ.saveAs(imp, format, outputPath + pad(i));
                }
                _saveOutput = true;
                imp.close();
            }
            if (!string.IsNullOrEmpty(outputPath) && (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode()))
                IJ.run("Image Sequence...", "open=[" + outputPath + "] use");
        }

        internal string pad(int n)
        {
            string str = "" + n;
            while (str.Length < 5)
                str = "0" + str;
            return str;
        }

        internal void processFolder(string inputPath, string outputPath)
        {
            string[] entries = Directory.GetFileSystemEntries(inputPath);
            string[] list = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
                list[i] = Path.GetFileName(entries[i]);
            list = FolderOpener.getFilteredList(list, filter, "Batch Processor");
            if (list == null)
                return;
            StringSorter.sort(list);
            int index = 0;
            int startingCount = WindowManager.getImageCount();
            for (int i = 0; i < list.Length; i++)
            {
                if (IJ.escapePressed()) break;
                string path = inputPath + list[i];
                if (IJ.debugMode) IJ.log(i + ": " + path);
                if (Directory.Exists(path))
                    continue;
                if (list[i].StartsWith(".") || list[i].EndsWith(".avi", StringComparison.OrdinalIgnoreCase) || list[i].Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase))
                    continue;
                IJ.showProgress(i + 1, list.Length);
                IJ.redirectErrorMessages(true);
                ImagePlus imp = IJ.openImage(path);
                IJ.redirectErrorMessages(false);
                if (imp == null && WindowManager.getImageCount() > startingCount)
                    imp = WindowManager.getCurrentImage();
                if (imp == null)
                {
                    IJ.log("openImage() returned null: " + path);
                    continue;
                }
                if (!string.IsNullOrEmpty(macro))
                {
                    outputImage = null;
                    if (!runMacro("i=" + (index++) + ";" + macro, imp))
                        break;
                }
                if (_saveOutput && !string.IsNullOrEmpty(outputPath))
                {
                    ImagePlus saveImp = (outputImage != null && outputImage != imp) ? outputImage : imp;
                    if (format.Equals("8-bit TIFF") || format.Equals("GIF"))
                    {
                        if (saveImp.getBitDepth() == 24)
                            IJ.run(saveImp, "8-bit Color", "number=256");
                        else
                            IJ.run(saveImp, "8-bit", "");
                    }
                    IJ.saveAs(saveImp, format, outputPath + list[i]);
                }
                _saveOutput = true;
                imp.close();
            }
        }

        private bool runMacro(string macroCode, ImagePlus imp)
        {
            WindowManager.setTempCurrentImage(imp);
            Interpreter interp = new Interpreter();
            try
            {
                outputImage = interp.runBatchMacro(macroCode, imp);
            }
            catch (Exception e)
            {
                interp.abortMacro();
                string msg = e.Message;
                if (!(msg != null && msg.Equals(Macro.MACRO_CANCELED)))
                    IJ.handleException(e);
                return false;
            }
            finally
            {
                WindowManager.setTempCurrentImage(null);
            }
            return true;
        }

        internal string addSeparator(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            if (!(path.EndsWith("/") || path.EndsWith("\\")))
                path += Path.DirectorySeparatorChar;
            return path;
        }

        private void validateFormat()
        {
            bool validFormat = false;
            for (int i = 0; i < formats.Length; i++)
            {
                if (format.Equals(formats[i]))
                {
                    validFormat = true;
                    break;
                }
            }
            if (!validFormat) format = formats[0];
        }

        private void addPanels(GenericDialog dialog)
        {
            FlowLayoutPanel p;
            if (virtualStack == null)
            {
                p = new FlowLayoutPanel { AutoSize = true };
                input = new Button { Text = "Input...", AutoSize = true };
                input.Click += onAction;
                p.Controls.Add(input);
                inputDir = new TextBox { Text = Prefs.get("batch.input", ""), Width = 320 };
                p.Controls.Add(inputDir);
                dialog.addPanel(p);
            }
            p = new FlowLayoutPanel { AutoSize = true };
            output = new Button { Text = "Output...", AutoSize = true };
            output.Click += onAction;
            p.Controls.Add(output);
            outputDir = new TextBox { Text = Prefs.get("batch.output", ""), Width = 320 };
            p.Controls.Add(outputDir);
            dialog.addPanel(p);
        }

        private void addButtons(GenericDialog dialog)
        {
            FlowLayoutPanel p = new FlowLayoutPanel { AutoSize = true };
            testBtn = new Button { Text = "Test", AutoSize = true };
            testBtn.Click += onAction;
            p.Controls.Add(testBtn);
            openBtn = new Button { Text = "Open...", AutoSize = true };
            openBtn.Click += onAction;
            p.Controls.Add(openBtn);
            saveBtn = new Button { Text = "Save...", AutoSize = true };
            saveBtn.Click += onAction;
            p.Controls.Add(saveBtn);
            dialog.addPanel(p);
        }

        private void onChoiceChanged(object? sender, EventArgs e)
        {
            if (sender is not ComboBox choice || choice.SelectedItem == null)
                return;
            string item = choice.SelectedItem.ToString();
            string snippet = null;
            if ("Convert to RGB".Equals(item))
                snippet = "run(\"RGB Color\");\n";
            else if ("Measure".Equals(item))
                snippet = "run(\"Measure\");\n";
            else if ("Resize".Equals(item))
                snippet = "run(\"Size...\", \"width=512 height=512 interpolation=Bicubic\");\n";
            else if ("Scale".Equals(item))
                snippet = "scale=1.5;\nw=getWidth*scale; h=getHeight*scale;\nrun(\"Size...\", \"width=w height=h interpolation=Bilinear\");\n";
            else if ("Label".Equals(item))
                snippet = "setFont(\"SansSerif\", 18, \"antialiased\");\nsetColor(\"red\");\ndrawString(\"Hello\", 20, 30);\n";
            else if ("Timestamp".Equals(item))
                snippet = openMacroFromJar("TimeStamp.ijm");
            else if ("Crop".Equals(item))
                snippet = "makeRectangle(getWidth/4, getHeight/4, getWidth/2, getHeight/2);\nrun(\"Crop\");\n";
            else if ("Add Border".Equals(item))
                snippet = "border=25;\nw=getWidth+border*2; h=getHeight+border*2;\nrun(\"Canvas Size...\", \"width=w height=h position=Center zero\");\n";
            else if ("Invert".Equals(item))
                snippet = "run(\"Invert\");\n";
            else if ("Gaussian Blur".Equals(item))
                snippet = "run(\"Gaussian Blur...\", \"sigma=2\");\n";
            else if ("Unsharp Mask".Equals(item))
                snippet = "run(\"Unsharp Mask...\", \"radius=1 mask=0.60\");\n";
            else if ("Show File Info".Equals(item))
                snippet = "path=File.directory+File.name;\ndate=File.dateLastModified(path);\nsize=File.length(path);\nprint(i+\", \"+getTitle+\", \"+date+\", \"+size);\n";
            else if ("Max Dimension".Equals(item))
                snippet = "max=2048;\nw=getWidth; h=getHeight;\nsize=maxOf(w,h);\nif (size>max) {\n  scale = max/size;\n  w*=scale; h*=scale;\n  run(\"Size...\", \"width=w height=h interpolation=Bicubic average\");\n}";
            else if ("Print Index and Title".Equals(item))
                snippet = "if (i==0) print(\"\\\\Clear\"); print(IJ.pad(i,4)+\": \"+getTitle());\n";
            if (snippet != null && gd.getTextArea1() != null)
            {
                TextBox ta = gd.getTextArea1();
                int pos = ta.SelectionStart;
                ta.Text = ta.Text.Insert(pos, snippet);
                ta.SelectionStart = pos + snippet.Length;
            }
        }

        public static string openMacroFromJar(string name)
        {
            string macrosDir = IJ.getDirectory("macros");
            if (!string.IsNullOrEmpty(macrosDir))
            {
                string filePath = Path.Combine(macrosDir, name);
                if (File.Exists(filePath))
                    return File.ReadAllText(filePath);
            }
            Assembly asm = typeof(BatchProcessor).Assembly;
            foreach (string resName in asm.GetManifestResourceNames())
            {
                if (resName.EndsWith(name, StringComparison.OrdinalIgnoreCase))
                {
                    using Stream stream = asm.GetManifestResourceStream(resName);
                    if (stream != null)
                    {
                        using StreamReader reader = new StreamReader(stream);
                        return reader.ReadToEnd();
                    }
                }
            }
            return null;
        }

        private void onAction(object? sender, EventArgs e)
        {
            if (sender == input)
            {
                string path = IJ.getDirectory("Input Folder");
                if (path == null) return;
                inputDir.Text = path;
            }
            else if (sender == output)
            {
                string path = IJ.getDirectory("Output Folder");
                if (path == null) return;
                outputDir.Text = path;
            }
            else if (sender == testBtn)
            {
                thread = new Thread(runTest) { IsBackground = true, Name = "BatchTest" };
                thread.Priority = ThreadPriority.BelowNormal;
                thread.Start();
            }
            else if (sender == openBtn)
            {
                open();
            }
            else if (sender == saveBtn)
            {
                save();
            }
        }

        private void open()
        {
            string text = IJ.openAsString("");
            if (text == null) return;
            if (text.StartsWith("Error: "))
                error(text.Substring(7));
            else if (text.Length > 30000)
                error("File is too large");
            else if (gd.getTextArea1() != null)
                gd.getTextArea1().Text = text;
        }

        private void save()
        {
            macro = gd.getTextArea1()?.Text ?? "";
            if (!string.IsNullOrEmpty(macro))
                IJ.saveString(macro, "");
        }

        private void error(string msg)
        {
            IJ.error("Batch Processor", msg);
        }

        private void runTest()
        {
            TextBox ta = gd.getTextArea1();
            string testMacro = ta?.Text ?? "";
            if (string.IsNullOrEmpty(testMacro))
            {
                error("There is no macro code in the text area");
                return;
            }
            IJ.redirectErrorMessages(true);
            ImagePlus imp = virtualStack != null ? getVirtualStackImage() : getFolderImage();
            IJ.redirectErrorMessages(false);
            if (imp == null)
            {
                if (!errorDisplayed)
                    IJ.log("IJ.openImage() returned null");
                return;
            }
            runMacro("i=0;" + testMacro, imp);
            Point loc = new Point(10, 30);
            if (testImage != 0)
            {
                ImagePlus imp2 = WindowManager.getImage(testImage);
                if (imp2 != null)
                {
                    ImageWindow win = imp2.getWindow();
                    if (win != null) loc = win.Location;
                    imp2.changes = false;
                    imp2.close();
                }
            }
            imp.Show();
            ImageWindow iw = imp.getWindow();
            if (iw != null) iw.Location = loc;
            testImage = imp.getID();
        }

        internal ImagePlus getVirtualStackImage()
        {
            ImagePlus imp = virtualStack.createImagePlus();
            imp.setProcessor("", virtualStack.getProcessor().duplicate());
            return imp;
        }

        internal ImagePlus getFolderImage()
        {
            string inputPath = addSeparator(inputDir.Text);
            if (!Directory.Exists(inputPath))
            {
                error("Input does not exist or is not a folder\n \n" + inputPath);
                errorDisplayed = true;
                return null;
            }
            string[] entries = Directory.GetFileSystemEntries(inputPath);
            if (entries.Length == 0) return null;
            string name = Path.GetFileName(entries[0]);
            if (name.StartsWith(".") && entries.Length > 1)
                name = Path.GetFileName(entries[1]);
            string path = inputPath + name;
            setDirAndName(path);
            return IJ.openImage(path);
        }

        internal void setDirAndName(string path)
        {
            OpenDialog.setLastDirectory(Path.GetDirectoryName(path) + Path.DirectorySeparatorChar);
            OpenDialog.setLastName(Path.GetFileName(path));
        }

        public static void saveOutput(bool b)
        {
            _saveOutput = b;
        }
    }
}
