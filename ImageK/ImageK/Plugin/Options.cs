using System;
using System.Globalization;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ProcessImageConverter = ImageK.Process.ImageConverter;

namespace ImageK.Plugin
{
    /** Implements most of the commands in the Edit/Options submenu. */
    public class Options : PlugIn
    {
        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("fresh-start"))
                freshStart();
            else if (arg.Equals("misc"))
                miscOptions();
            else if (arg.Equals("line"))
                lineWidth();
            else if (arg.Equals("io"))
                io();
            else if (arg.Equals("conv"))
                conversions();
            else if (arg.Equals("dicom"))
                dicom();
            else if (arg.Equals("reset"))
                Prefs.resetPreferences();
        }

        private static void miscOptions()
        {
            GenericDialog gd = new GenericDialog("Miscellaneous Options");
            gd.addStringField("Divide by zero value:", FloatBlitter.divideByZeroValue.ToString(CultureInfo.InvariantCulture), 10);
            gd.addCheckbox("Use pointer cursor", Prefs.usePointerCursor);
            gd.addCheckbox("Hide \"Process Stack?\" dialog", IJ.hideProcessStackDialog);
            gd.addCheckbox("Require control key for shortcuts", Prefs.requireControlKey);
            gd.addCheckbox("Move isolated plugins to Misc. menu", Prefs.moveToMisc);
            gd.addCheckbox("Run single instance listener", Prefs.runSocketListener);
            gd.addCheckbox("Enhanced line tool", Prefs.enhancedLineTool);
            gd.addCheckbox("Reverse CZT order of \">\" and \"<\"", Prefs.reverseNextPreviousOrder);
            gd.addCheckbox("Non-blocking filter dialogs", Prefs.nonBlockingFilterDialogs);
            gd.addCheckbox("Debug mode", IJ.debugMode);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            string divValue = (gd.getNextString() ?? "").Trim();
            if (divValue.Equals("infinity", StringComparison.OrdinalIgnoreCase) || divValue.Equals("infinite", StringComparison.OrdinalIgnoreCase))
                FloatBlitter.divideByZeroValue = float.PositiveInfinity;
            else if (divValue.Equals("NaN", StringComparison.OrdinalIgnoreCase))
                FloatBlitter.divideByZeroValue = float.NaN;
            else if (divValue.Equals("max", StringComparison.OrdinalIgnoreCase))
                FloatBlitter.divideByZeroValue = float.MaxValue;
            else if (float.TryParse(divValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                FloatBlitter.divideByZeroValue = parsed;

            Prefs.usePointerCursor = gd.getNextBoolean();
            IJ.hideProcessStackDialog = gd.getNextBoolean();
            Prefs.requireControlKey = gd.getNextBoolean();
            Prefs.moveToMisc = gd.getNextBoolean();
            Prefs.runSocketListener = gd.getNextBoolean();
            Prefs.enhancedLineTool = gd.getNextBoolean();
            Prefs.reverseNextPreviousOrder = gd.getNextBoolean();
            Prefs.nonBlockingFilterDialogs = gd.getNextBoolean();
            IJ.debugMode = gd.getNextBoolean();
        }

        private static void lineWidth()
        {
            GenericDialog gd = new GenericDialog("Default Line Width");
            gd.addNumericField("Line width: ", Line.getWidth(), 0);
            gd.addMessage("Sets the default line selection width.");
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            int width = (int)gd.getNextNumber();
            Line.setWidth(width);
            LineWidthAdjuster.update();
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null && imp.getProcessor() != null)
            {
                imp.getProcessor().setLineWidth(Line.getWidth());
                Roi roi = imp.getRoi();
                if (roi != null && roi.isLine())
                    imp.draw();
            }
        }

        private static void io()
        {
            GenericDialog gd = new GenericDialog("I/O Options");
            gd.addNumericField("JPEG quality (0-100):", FileSaver.getJpegQuality(), 0, 3, "");
            gd.addNumericField("GIF and PNG transparent index:", Prefs.getTransparentIndex(), 0, 3, "");
            gd.addStringField("File extension for tables (.csv, .tsv or .txt):", Prefs.defaultResultsExtension(), 4);
            gd.addCheckbox("Use JFileChooser to open/save", Prefs.useJFileChooser);
            gd.addCheckbox("Use file chooser to import sequences", Prefs.useFileChooser);
            gd.addCheckbox("Save TIFF and raw in Intel byte order", Prefs.intelByteOrder);
            gd.addCheckbox("Skip dialog when opening .raw files", Prefs.skipRawDialog);
            gd.addMessage("Results Table Options");
            gd.addCheckbox("Copy column headers", Prefs.copyColumnHeaders);
            gd.addCheckbox("Copy row numbers", !Prefs.noRowNumbers);
            gd.addCheckbox("Save column headers", !Prefs.dontSaveHeaders);
            gd.addCheckbox("Save row numbers", !Prefs.dontSaveRowNumbers);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            int quality = Math.Clamp((int)gd.getNextNumber(), 0, 100);
            FileSaver.setJpegQuality(quality);
            int transparentIndex = (int)gd.getNextNumber();
            Prefs.setTransparentIndex(transparentIndex);
            string extension = gd.getNextString() ?? ".csv";
            if (!extension.StartsWith(".", StringComparison.Ordinal))
                extension = "." + extension;
            Prefs.set("options.ext", extension);
            bool useJfc2 = Prefs.useJFileChooser;
            Prefs.useJFileChooser = gd.getNextBoolean();
            if (Prefs.useJFileChooser != useJfc2)
                Prefs.jFileChooserSettingChanged = true;
            Prefs.useFileChooser = gd.getNextBoolean();
            Prefs.intelByteOrder = gd.getNextBoolean();
            Prefs.skipRawDialog = gd.getNextBoolean();
            Prefs.copyColumnHeaders = gd.getNextBoolean();
            Prefs.noRowNumbers = !gd.getNextBoolean();
            Prefs.dontSaveHeaders = !gd.getNextBoolean();
            ResultsTable.getResultsTable()?.saveColumnHeaders(!Prefs.dontSaveHeaders);
            Prefs.dontSaveRowNumbers = !gd.getNextBoolean();
        }

        private static void conversions()
        {
            double[] weights = ColorProcessor.getWeightingFactors();
            bool weighted = !(Math.Abs(weights[0] - 1.0 / 3.0) < 1e-6 && Math.Abs(weights[1] - 1.0 / 3.0) < 1e-6 && Math.Abs(weights[2] - 1.0 / 3.0) < 1e-6);
            GenericDialog gd = new GenericDialog("Conversion Options");
            gd.addCheckbox("Scale when converting", ProcessImageConverter.getDoScaling());
            gd.addCheckbox("Calibrate", Prefs.calibrateConversions);
            string prompt = "Weighted RGB conversions";
            if (weighted)
                prompt += " (" + IJ.d2s(weights[0], 2) + "," + IJ.d2s(weights[1], 2) + "," + IJ.d2s(weights[2], 2) + ")";
            gd.addCheckbox(prompt, weighted);
            gd.addCheckbox("Full range 16-bit inversions", Prefs.fullRange16bitInversions);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            ProcessImageConverter.setDoScaling(gd.getNextBoolean());
            Prefs.calibrateConversions = gd.getNextBoolean();
            Prefs.weightedColor = gd.getNextBoolean();
            Prefs.fullRange16bitInversions = gd.getNextBoolean();
            if (Prefs.calibrateConversions)
                ProcessImageConverter.setDoScaling(true);
            if (!Prefs.weightedColor)
                ColorProcessor.setWeightingFactors(1.0 / 3.0, 1.0 / 3.0, 1.0 / 3.0);
            else if (!weighted)
                ColorProcessor.setWeightingFactors(0.299, 0.587, 0.114);
        }

        private static void dicom()
        {
            GenericDialog gd = new GenericDialog("DICOM Options");
            gd.addCheckbox("Open as 32-bit float", Prefs.openDicomsAsFloat);
            gd.addCheckbox("Ignore rescale slope", Prefs.ignoreRescaleSlope);
            gd.addCheckbox("Fixed Z slope and intercept", Prefs.fixedDicomScaling);
            gd.addMessage("Orthogonal views");
            gd.addCheckbox("Rotate YZ", Prefs.rotateYZ);
            gd.addCheckbox("Flip XZ", Prefs.flipXZ);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            Prefs.openDicomsAsFloat = gd.getNextBoolean();
            Prefs.ignoreRescaleSlope = gd.getNextBoolean();
            Prefs.fixedDicomScaling = gd.getNextBoolean();
            Prefs.rotateYZ = gd.getNextBoolean();
            Prefs.flipXZ = gd.getNextBoolean();
        }

        private static void freshStart()
        {
            string options = Macro.GetOptions();
            bool keepImages = false, keepResults = false, keepRois = false;
            if (options != null)
            {
                string lower = options.ToLowerInvariant();
                keepImages = lower.Contains("images");
                keepResults = lower.Contains("results");
                keepRois = lower.Contains("rois");
            }
            if (!keepImages && !Commands.closeAll())
                return;
            if (!keepResults && !Analyzer.resetCounter())
                return;
            if (!keepRois)
            {
                RoiManager rm = RoiManager.getInstance();
                rm?.reset();
            }
            Prefs.blackBackground = true;
        }
    }
}
