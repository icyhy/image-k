using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.IO
{
    /** This is a dialog box used to import raw 8, 16, 24 and 32-bit images. */
    public class ImportDialog
    {
        private string fileName;
        private string directory;
        const string TYPE = "raw.type";
        const string WIDTH = "raw.width";
        const string HEIGHT = "raw.height";
        const string OFFSET = "raw.offset";
        const string N = "raw.n";
        const string GAP = "raw.gap";
        const string OPTIONS = "raw.options";
        const int WHITE_IS_ZERO = 1;
        const int INTEL_BYTE_ORDER = 2;

        private static int sChoiceSelection = Prefs.getInt(TYPE, 0);
        private static int sWidth = Prefs.getInt(WIDTH, 512);
        private static int sHeight = Prefs.getInt(HEIGHT, 512);
        private static long sOffset = Prefs.getInt(OFFSET, 0);
        private static int sNImages = Prefs.getInt(N, 1);
        private static long sGapBetweenImages = Prefs.getInt(GAP, 0);
        private static bool sWhiteIsZero;
        private static bool sIntelByteOrder;
        private static bool sVirtual;

        private int choiceSelection = sChoiceSelection;
        private int width = sWidth;
        private int height = sHeight;
        private long offset = sOffset;
        private int nImages = sNImages;
        private long gapBetweenImages = sGapBetweenImages;
        private bool whiteIsZero = sWhiteIsZero;
        private bool intelByteOrder = sIntelByteOrder;
        private bool virtualStack = sVirtual;

        private static int options;
        private static FileInfo lastFileInfo;
        private bool openAll;
        private static readonly string[] types =
        {
            "8-bit", "16-bit Signed", "16-bit Unsigned",
            "32-bit Signed", "32-bit Unsigned", "32-bit Real", "64-bit Real", "24-bit RGB",
            "24-bit RGB Planar", "24-bit BGR", "24-bit Integer", "32-bit ARGB", "32-bit ABGR", "1-bit Bitmap"
        };

        static ImportDialog()
        {
            options = Prefs.getInt(OPTIONS, 0);
            sWhiteIsZero = (options & WHITE_IS_ZERO) != 0;
            sIntelByteOrder = (options & INTEL_BYTE_ORDER) != 0;
        }

        public ImportDialog(string fileName, string directory)
        {
            this.fileName = fileName;
            this.directory = directory;
            IJ.ShowStatus("Importing: " + fileName);
        }

        public ImportDialog()
        {
        }

        bool showDialog()
        {
            bool macro = Macro.GetOptions() != null;
            if (macro)
            {
                width = height = 512;
                offset = gapBetweenImages = 0;
                nImages = 1;
                whiteIsZero = intelByteOrder = virtualStack = false;
            }
            if (choiceSelection < 0 || choiceSelection >= types.Length)
                choiceSelection = 0;
            getDimensionsFromName(fileName);
            GenericDialog gd = new GenericDialog("Import>Raw...");
            gd.addChoice("Image type:", types, types[choiceSelection]);
            gd.addNumericField("Width:", width, 0, 8, "pixels");
            gd.addNumericField("Height:", height, 0, 8, "pixels");
            gd.addNumericField("Offset to first image:", offset, 0, 8, "bytes");
            gd.addNumericField("Number of images:", nImages, 0, 8, null);
            gd.addNumericField("Gap between images:", gapBetweenImages, 0, 8, "bytes");
            gd.addCheckbox("White is zero", whiteIsZero);
            gd.addCheckbox("Little-endian byte order", intelByteOrder);
            gd.addCheckbox("Open all files in folder", openAll);
            gd.addCheckbox("Use virtual stack", virtualStack);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            choiceSelection = gd.getNextChoiceIndex();
            if (choiceSelection < 0) choiceSelection = 0;
            width = (int)gd.getNextNumber();
            height = (int)gd.getNextNumber();
            gd.setSmartRecording(offset == 0);
            offset = (long)gd.getNextNumber();
            gd.setSmartRecording(nImages == 1);
            nImages = (int)gd.getNextNumber();
            gd.setSmartRecording(gapBetweenImages == 0);
            gapBetweenImages = (long)gd.getNextNumber();
            gd.setSmartRecording(false);
            whiteIsZero = gd.getNextBoolean();
            intelByteOrder = gd.getNextBoolean();
            openAll = gd.getNextBoolean();
            virtualStack = gd.getNextBoolean();
            IJ.register(typeof(ImportDialog));
            if (!macro)
            {
                sChoiceSelection = choiceSelection;
                sWidth = width;
                sHeight = height;
                sOffset = offset;
                sNImages = nImages;
                sGapBetweenImages = gapBetweenImages;
                sWhiteIsZero = whiteIsZero;
                sIntelByteOrder = intelByteOrder;
                sVirtual = virtualStack;
            }
            return true;
        }

        void openAllFiles(string directory, string[] list, FileInfo fi)
        {
            FolderOpener fo = new FolderOpener();
            list = fo.trimFileList(list);
            list = fo.sortFileList(list);
            if (list == null) return;
            ImageStack stack = null;
            ImagePlus imp = null;
            double min = double.MaxValue;
            double max = -double.MaxValue;
            int digits = 0;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].StartsWith("."))
                    continue;
                fi.fileName = list[i];
                imp = new FileOpener(fi).openImage();
                if (imp == null)
                {
                    IJ.log(list[i] + ": unable to open");
                }
                else
                {
                    if (stack == null)
                        stack = imp.createEmptyStack();
                    ImageStack stack2 = imp.getStack();
                    int slices = stack2.getSize();
                    if (digits == 0)
                    {
                        digits = 2;
                        if (slices > 99) digits = 3;
                        if (slices > 999) digits = 4;
                        if (slices > 9999) digits = 5;
                    }
                    for (int n = 1; n <= slices; n++)
                    {
                        ImageProcessor ip = stack2.getProcessor(n);
                        if (ip.getMin() < min) min = ip.getMin();
                        if (ip.getMax() > max) max = ip.getMax();
                        string label = list[i];
                        if (slices > 1) label += "-" + IJ.pad(n, digits);
                        stack.addSlice(label, ip);
                    }
                    IJ.ShowStatus((stack.size() + 1) + ": " + list[i]);
                }
            }
            if (stack != null)
            {
                string title = Path.GetFileName(directory.TrimEnd('/', '\\'));
                if (string.IsNullOrEmpty(title)) title = "Raw Stack";
                imp = new ImagePlus(title, stack);
                if (imp.getBitDepth() == 16 || imp.getBitDepth() == 32)
                    imp.getProcessor().setMinAndMax(min, max);
                Calibration cal = imp.getCalibration();
                if (fi.fileType == FileInfo.GRAY16_SIGNED)
                    cal.setSigned16BitCalibration();
                imp.Show();
            }
        }

        public void openImage()
        {
            FileInfo fi = getFileInfo();
            if (fi == null)
                return;
            if (openAll)
            {
                if (virtualStack)
                {
                    ImagePlus imp = Raw.openAllVirtual(directory, fi);
                    if (imp != null)
                    {
                        if (imp.getStackSize() > 1)
                            imp.setSlice(imp.getStackSize() / 2);
                        imp.Show();
                        imp.setSlice(1);
                    }
                    return;
                }
                if (!Directory.Exists(directory)) return;
                string[] fullPaths = Directory.GetFiles(directory);
                string[] list = new string[fullPaths.Length];
                for (int i = 0; i < fullPaths.Length; i++)
                    list[i] = Path.GetFileName(fullPaths[i]);
                openAllFiles(directory, list, fi);
            }
            else if (virtualStack)
            {
                new FileInfoVirtualStack(fi);
            }
            else
            {
                FileOpener fo = new FileOpener(fi);
                ImagePlus imp = fo.openImage();
                string filePath = fi.getFilePath();
                if (imp != null)
                {
                    imp.Show();
                    int n = imp.getStackSize();
                    if (n > 1)
                    {
                        imp.setSlice(n / 2);
                        ImageProcessor ip = imp.getProcessor();
                        ip.resetMinAndMax();
                        imp.setDisplayRange(ip.getMin(), ip.getMax());
                    }
                }
                else
                {
                    IJ.error("File>Import>Raw", "File not found: " + filePath);
                }
            }
        }

        public FileInfo getFileInfo()
        {
            if (!showDialog())
                return null;
            string imageType = types[choiceSelection];
            FileInfo fi = new FileInfo();
            fi.fileFormat = FileInfo.RAW;
            fi.fileName = fileName;
            if (directory != null)
                directory = IJ.addSeparator(directory);
            fi.directory = directory;
            fi.width = width;
            fi.height = height;
            if (offset > int.MaxValue)
                fi.longOffset = offset;
            else
                fi.offset = (int)offset;
            fi.nImages = nImages;
            fi.gapBetweenImages = (int)gapBetweenImages;
            fi.longGap = gapBetweenImages;
            fi.intelByteOrder = intelByteOrder;
            fi.whiteIsZero = whiteIsZero;
            if (imageType.Equals("8-bit"))
                fi.fileType = FileInfo.GRAY8;
            else if (imageType.Equals("16-bit Signed"))
                fi.fileType = FileInfo.GRAY16_SIGNED;
            else if (imageType.Equals("16-bit Unsigned"))
                fi.fileType = FileInfo.GRAY16_UNSIGNED;
            else if (imageType.Equals("32-bit Signed"))
                fi.fileType = FileInfo.GRAY32_INT;
            else if (imageType.Equals("32-bit Unsigned"))
                fi.fileType = FileInfo.GRAY32_UNSIGNED;
            else if (imageType.Equals("32-bit Real"))
                fi.fileType = FileInfo.GRAY32_FLOAT;
            else if (imageType.Equals("64-bit Real"))
                fi.fileType = FileInfo.GRAY64_FLOAT;
            else if (imageType.Equals("24-bit RGB"))
                fi.fileType = FileInfo.RGB;
            else if (imageType.Equals("24-bit RGB Planar"))
                fi.fileType = FileInfo.RGB_PLANAR;
            else if (imageType.Equals("24-bit BGR"))
                fi.fileType = FileInfo.BGR;
            else if (imageType.Equals("24-bit Integer"))
                fi.fileType = FileInfo.GRAY24_UNSIGNED;
            else if (imageType.Equals("32-bit ARGB"))
                fi.fileType = FileInfo.ARGB;
            else if (imageType.Equals("32-bit ABGR"))
                fi.fileType = FileInfo.ABGR;
            else if (imageType.Equals("1-bit Bitmap"))
                fi.fileType = FileInfo.BITMAP;
            else
                fi.fileType = FileInfo.GRAY8;
            lastFileInfo = (FileInfo)fi.clone();
            return fi;
        }

        public static void savePreferences(Dictionary<string, string> prefs)
        {
            prefs[TYPE] = sChoiceSelection.ToString();
            prefs[WIDTH] = sWidth.ToString();
            prefs[HEIGHT] = sHeight.ToString();
            prefs[OFFSET] = (sOffset > int.MaxValue ? 0 : (int)sOffset).ToString();
            prefs[N] = sNImages.ToString();
            prefs[GAP] = (sGapBetweenImages > int.MaxValue ? 0 : (int)sGapBetweenImages).ToString();
            int opts = 0;
            if (sWhiteIsZero) opts |= WHITE_IS_ZERO;
            if (sIntelByteOrder) opts |= INTEL_BYTE_ORDER;
            prefs[OPTIONS] = opts.ToString();
        }

        public static FileInfo getLastFileInfo()
        {
            return lastFileInfo;
        }

        private void getDimensionsFromName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return;
            if (!Regex.IsMatch(name, ".*[0-9]+x[0-9]+.*"))
                return;
            int lastUnderscore = name.LastIndexOf('_');
            string name2 = lastUnderscore >= 0 ? name.Substring(lastUnderscore) : name;
            char[] chars = new char[name2.Length];
            for (int i = 0; i < name2.Length; i++)
                chars[i] = char.IsDigit(name2[i]) ? name2[i] : ' ';
            string[] numbers = new string(chars).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (numbers.Length < 2) return;
            int w = (int)Tools.parseDouble(numbers[0], 0);
            if (w < 1) return;
            int h = (int)Tools.parseDouble(numbers[1], 0);
            if (h < 1) return;
            width = w;
            height = h;
            nImages = 1;
            if (numbers.Length > 2)
            {
                int d = (int)Tools.parseDouble(numbers[2], 0);
                if (d > 0) nImages = d;
            }
            guessFormat(directory, name);
        }

        private void guessFormat(string dir, string name)
        {
            if (string.IsNullOrEmpty(dir)) return;
            string fullPath = Path.Combine(dir, name);
            if (!File.Exists(fullPath)) return;
            long imageSize = (long)width * height * nImages;
            long fileSize = new System.IO.FileInfo(fullPath).Length;
            if (fileSize == 4 * imageSize)
                choiceSelection = 5; // 32-bit real
            else if (fileSize == 2 * imageSize)
                choiceSelection = 2; // 16-bit unsigned
            else if (fileSize == 3 * imageSize)
                choiceSelection = 7; // 24-bit RGB
            else if (fileSize == imageSize)
                choiceSelection = 0; // 8-bit
            if (name.EndsWith("be.raw", StringComparison.OrdinalIgnoreCase))
                intelByteOrder = false;
            else if (name.EndsWith("le.raw", StringComparison.OrdinalIgnoreCase))
                intelByteOrder = true;
        }
    }
}
