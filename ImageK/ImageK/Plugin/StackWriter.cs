using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin, which saves the images in a stack as separate files,
        implements the File/Save As/Image Sequence command. */
    public class StackWriter : PlugIn
    {
        private const string DIR_KEY = "save.sequence.dir";
        private static readonly string[] choices = { "BMP", "FITS", "GIF", "JPEG", "PGM", "PNG", "Raw", "Text", "TIFF", "ZIP" };
        private static string staticFileType = "TIFF";
        private string fileType = "TIFF";
        private int ndigits = 4;
        private bool useLabels;
        private bool firstTime = true;
        private int startAt;
        private bool hyperstack;
        private int[] dim;
        private ImagePlus imp;
        private string directory;
        private string format = "tiff";
        private string name;

        /** Saves the specified image as a sequence of images. */
        public static void save(ImagePlus imp, string directoryPath, string options)
        {
            StackWriter sw = new StackWriter();
            sw.imp = imp;
            if (options != null)
            {
                sw.format = Tools.getStringFromList(options, "format=", sw.format);
                sw.name = Tools.getStringFromList(options, "name=");
                sw.ndigits = (int)Tools.getNumberFromList(options, "digits=", sw.ndigits);
                sw.useLabels = options.Contains(" use");
            }
            sw.run(directoryPath);
        }

        public void run(string arg)
        {
            if (imp == null)
                imp = WindowManager.getCurrentImage();
            if (imp == null || (imp.getStackSize() < 2 && !IJ.isMacro() && string.IsNullOrEmpty(arg)))
            {
                IJ.error("Stack Writer", "This command requires a stack.");
                return;
            }
            int stackSize = imp.getStackSize();
            if (string.IsNullOrEmpty(name))
            {
                name = imp.getTitle() ?? "Slice";
                int dotIndex = name.LastIndexOf('.');
                if (dotIndex >= 0)
                    name = name.Substring(0, dotIndex);
            }
            hyperstack = imp.isHyperStack();
            LUT[] luts = null;
            int lutIndex = 0;
            int nChannels = imp.getNChannels();
            if (hyperstack)
            {
                dim = imp.getDimensions();
                if (imp.isComposite())
                    luts = ((CompositeImage)imp).getLuts();
                if (firstTime && ndigits == 4)
                {
                    ndigits = 3;
                    firstTime = false;
                }
            }
            if (!string.IsNullOrEmpty(arg))
            {
                directory = IJ.addSeparator(arg);
            }
            else
            {
                if (!showDialog(imp))
                    return;
            }
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                IJ.error("File>Save As>Image Sequence", "Directory not found: " + directory);
                return;
            }
            int number = 0;
            if (ndigits < 1) ndigits = 1;
            if (ndigits > 8) ndigits = 8;
            int maxImages = (int)Math.Pow(10, ndigits);
            if (stackSize > maxImages && !useLabels && !hyperstack)
            {
                IJ.error("Stack Writer", "More than " + ndigits +
                    " digits are required to generate \nunique file names for " + stackSize + " images.");
                return;
            }
            format = (format ?? "tiff").ToLowerInvariant();
            if (format.Equals("text"))
                format = "text image";
            string extension = "." + format;
            if (format.Equals("tiff"))
                extension = ".tif";
            else if (format.Equals("jpeg"))
                extension = ".jpg";
            else if (format.Equals("text image"))
                extension = ".txt";

            Overlay overlay = imp.getOverlay();
            ImageStack stack = imp.getStack();
            ImagePlus imp2 = new ImagePlus();
            imp2.setTitle(imp.getTitle());
            Calibration cal = imp.getCalibration();
            int nSlices = stack.size();
            string label = null;
            imp.Lock();
            try
            {
                for (int i = 1; i <= nSlices; i++)
                {
                    IJ.ShowStatus("writing: " + i + "/" + nSlices);
                    IJ.showProgress(i, nSlices);
                    ImageProcessor ip = stack.getProcessor(i);
                    if (luts != null && nChannels > 1 && hyperstack)
                    {
                        ip.setColorModel(luts[lutIndex++]);
                        if (lutIndex >= luts.Length) lutIndex = 0;
                    }
                    imp2.setProcessor(null, ip);
                    string label2 = stack.getSliceLabel(i);
                    imp2.setProp("Slice_Label", null);
                    if (label2 != null)
                    {
                        if (label2.Contains("\n"))
                            imp2.setProperty("Info", label2);
                        else
                            imp2.setProp("Slice_Label", label2);
                    }
                    imp2.setCalibration(cal);
                    string digits = getDigits(number++);
                    if (useLabels)
                    {
                        label = stack.getShortSliceLabel(i, 111);
                        if (string.IsNullOrEmpty(label))
                            label = null;
                        else
                            label = label.Replace("/", "-").Replace("\\", "-");
                    }
                    string path = label == null
                        ? directory + name + digits + extension
                        : directory + label + extension;
                    if (i == 1 && File.Exists(path) && !IJ.isMacro() && string.IsNullOrEmpty(arg))
                    {
                        if (!IJ.showMessageWithCancel("Overwrite files?",
                            "One or more files will be overwritten if you click \"OK\".\n \n" + path))
                        {
                            IJ.ShowStatus("");
                            IJ.showProgress(1.0);
                            return;
                        }
                    }
                    imp2.setOverlay(null);
                    if (overlay != null && format.Equals("tiff"))
                    {
                        Overlay overlay2 = overlay.duplicate();
                        for (int j = overlay2.size() - 1; j >= 0; j--)
                        {
                            Roi roi = overlay2.get(j);
                            int pos = roi.getPosition();
                            if (pos > 0 && pos != i)
                                overlay2.remove(j);
                            else if (pos == i)
                                roi.setPosition(1);
                        }
                        if (overlay2.size() > 0)
                            imp2.setOverlay(overlay2);
                    }
                    IJ.saveAs(imp2, format, path);
                }
            }
            finally
            {
                imp.Unlock();
            }
            IJ.ShowStatus("");
        }

        private bool showDialog(ImagePlus imp)
        {
            string options = Macro.GetOptions();
            if (options != null && options.Contains("save="))
                Macro.setOptions(options.Replace("save=", "dir="));
            string defaultDir = Path.Combine(Path.GetTempPath(), "stack2") + Path.DirectorySeparatorChar;
            directory = Prefs.get(DIR_KEY, defaultDir);
            GenericDialog gd = new GenericDialog("Save Image Sequence");
            if (!IJ.isMacro())
                fileType = staticFileType;
            gd.setInsets(5, 0, 0);
            gd.addDirectoryField("Dir:", directory);
            gd.addChoice("Format:", choices, fileType);
            gd.addStringField("Name:", name, 12);
            if (!hyperstack)
                gd.addNumericField("Start At:", startAt, 0);
            gd.addNumericField("Digits (1-8):", ndigits, 0);
            if (!hyperstack)
                gd.addCheckbox("Use slice labels as file names", useLabels);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            directory = gd.getNextString();
            directory = IJ.addSeparator(directory);
            Prefs.set(DIR_KEY, directory);
            gd.setSmartRecording(true);
            fileType = gd.getNextChoice();
            format = fileType.ToLowerInvariant();
            if (!IJ.isMacro())
                staticFileType = fileType;
            name = gd.getNextString();
            if (!hyperstack)
                startAt = (int)gd.getNextNumber();
            if (startAt < 0) startAt = 0;
            ndigits = (int)gd.getNextNumber();
            useLabels = !hyperstack && gd.getNextBoolean();
            return true;
        }

        string getDigits(int n)
        {
            if (hyperstack)
            {
                int c = (n % dim[2]) + 1;
                int z = ((n / dim[2]) % dim[3]) + 1;
                int t = ((n / (dim[2] * dim[3])) % dim[4]) + 1;
                string cs = "", zs = "", ts = "";
                if (dim[2] > 1)
                {
                    cs = "00000000" + c;
                    cs = "_c" + cs.Substring(cs.Length - ndigits);
                }
                if (dim[3] > 1)
                {
                    zs = "00000000" + z;
                    zs = "_z" + zs.Substring(zs.Length - ndigits);
                }
                if (dim[4] > 1)
                {
                    ts = "00000000" + t;
                    ts = "_t" + ts.Substring(ts.Length - ndigits);
                }
                return ts + zs + cs;
            }
            else
            {
                string digits = "00000000" + (startAt + n);
                return digits.Substring(digits.Length - ndigits);
            }
        }
    }
}
