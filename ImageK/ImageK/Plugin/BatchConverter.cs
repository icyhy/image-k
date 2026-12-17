using System;
using System.IO;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Process/Batch/Convert command,
        which converts the images in a folder to a specified format. */
    public class BatchConverter : PlugIn
    {
        private static readonly string[] formats = { "TIFF", "8-bit TIFF", "JPEG", "GIF", "PNG", "PGM", "BMP", "FITS", "Text Image", "ZIP", "Raw" };
        private static string format = formats[0];
        private static double scale = 1.0;
        private static bool useBioFormats;
        private static int interpolationMethod = ImageProcessor.BILINEAR;
        private static bool averageWhenDownSizing;
        private readonly string[] methods = ImageProcessor.getInterpolationMethods();
        private Button input, output;
        private TextBox inputDir, outputDir;
        private GenericDialog gd;

        public void run(string arg)
        {
            if (!showDialog())
                return;
            string inputPath = IJ.addSeparator(inputDir.Text);
            if (string.IsNullOrEmpty(inputPath))
            {
                IJ.error("Batch Converter", "Please choose an input folder");
                return;
            }
            string outputPath = IJ.addSeparator(outputDir.Text);
            if (string.IsNullOrEmpty(outputPath))
            {
                IJ.error("Batch Converter", "Please choose an output folder");
                return;
            }
            if (!Directory.Exists(inputPath))
            {
                IJ.error("Batch Converter", "Input does not exist or is not a folder\n \n" + inputPath);
                return;
            }
            if (!Directory.Exists(outputPath))
            {
                IJ.error("Batch Converter", "Output does not exist or is not a folder\n \n" + outputPath);
                return;
            }
            string[] entries = Directory.GetFileSystemEntries(inputPath);
            string[] list = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
                list[i] = Path.GetFileName(entries[i]);

            IJ.resetEscape();
            Opener opener = new Opener();
            opener.setSilentMode(true);
            long t0 = DateTime.UtcNow.Ticks;
            for (int i = 0; i < list.Length; i++)
            {
                if (IJ.escapePressed())
                    break;
                if (IJ.debugMode) IJ.log(i + "  " + list[i]);
                string path = Path.Combine(inputPath, list[i]);
                if (Directory.Exists(path))
                    continue;
                if (list[i].StartsWith(".") || list[i].EndsWith(".avi", StringComparison.OrdinalIgnoreCase))
                    continue;
                IJ.ShowStatus(i + "/" + list.Length);
                IJ.showProgress(i + 1, list.Length);
                IJ.redirectErrorMessages(true);
                ImagePlus imp = useBioFormats
                    ? null
                    : opener.openImage(inputPath, list[i]);
                IJ.redirectErrorMessages(false);
                if (imp == null)
                {
                    string reader = useBioFormats ? "Bio-Formats not found or" : "IJ.openImage()";
                    IJ.log(reader + " returned null: " + path);
                    continue;
                }
                if (scale != 1.0)
                {
                    int width = (int)(scale * imp.getWidth());
                    int height = (int)(scale * imp.getHeight());
                    ImageProcessor ip = imp.getProcessor();
                    ip.setInterpolationMethod(interpolationMethod);
                    ip.setProgressBar(null);
                    imp.setProcessor(null, ip.resize(width, height, averageWhenDownSizing));
                }
                if (format.Equals("8-bit TIFF") || format.Equals("GIF"))
                {
                    if (imp.getBitDepth() == 24)
                        IJ.run(imp, "8-bit Color", "number=256");
                    else
                        IJ.run(imp, "8-bit", "");
                }
                IJ.saveAs(imp, format, Path.Combine(outputPath, list[i]));
                imp.close();
            }
            double elapsedSec = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - t0).TotalSeconds;
            IJ.ShowStatus(list.Length + " files converted in " + IJ.d2s(elapsedSec, 2) + " seconds");
            IJ.showProgress(1, 1);
            Prefs.set("batch.input", inputDir.Text);
            Prefs.set("batch.output", outputDir.Text);
        }

        private bool showDialog()
        {
            string macroOptions = Macro.GetOptions();
            gd = new GenericDialog("Batch Convert");
            addPanels(gd);
            gd.setInsets(15, 0, 5);
            gd.addChoice("Output_format:", formats, format);
            gd.addChoice("Interpolation:", methods, methods[interpolationMethod]);
            gd.addNumericField("Scale factor:", scale, 2);
            gd.addCheckbox("Average when downsizing", averageWhenDownSizing);
            gd.setOKLabel("Convert");
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            format = gd.getNextChoice();
            interpolationMethod = gd.getNextChoiceIndex();
            scale = gd.getNextNumber();
            averageWhenDownSizing = gd.getNextBoolean();
            if (macroOptions != null)
            {
                string inOpt = Macro.getValue(macroOptions, "input", null);
                if (inOpt != null && inputDir != null)
                    inputDir.Text = inOpt;
                string outOpt = Macro.getValue(macroOptions, "output", null);
                if (outOpt != null && outputDir != null)
                    outputDir.Text = outOpt;
            }
            return true;
        }

        private void addPanels(GenericDialog dialog)
        {
            FlowLayoutPanel p = new FlowLayoutPanel { AutoSize = true };
            input = new Button { Text = "Input...", AutoSize = true };
            input.Click += onButtonClick;
            p.Controls.Add(input);
            inputDir = new TextBox { Text = Prefs.get("batch.input", ""), Width = 320 };
            p.Controls.Add(inputDir);
            dialog.addPanel(p);

            p = new FlowLayoutPanel { AutoSize = true };
            output = new Button { Text = "Output...", AutoSize = true };
            output.Click += onButtonClick;
            p.Controls.Add(output);
            outputDir = new TextBox { Text = Prefs.get("batch.output", ""), Width = 320 };
            p.Controls.Add(outputDir);
            dialog.addPanel(p);
        }

        private void onButtonClick(object? sender, EventArgs e)
        {
            string s = sender == input ? "Input" : "Output";
            string path = IJ.getDirectory(s + " Folder");
            if (path == null) return;
            if (sender == input)
                inputDir.Text = path;
            else
                outputDir.Text = path;
        }
    }
}
