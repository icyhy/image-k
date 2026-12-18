using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Process;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** ImageJ Plugin for reading an AVI file (1.0 / 2.0) into an ImageStack or VirtualStack. */
    public class AVI_Reader : VirtualStack, PlugIn
    {
        private const int FOURCC_RIFF = 0x46464952; // 'RIFF'
        private const int FOURCC_AVI = 0x20495641;  // 'AVI '
        private const int FOURCC_AVIX = 0x58495641; // 'AVIX'
        private const int FOURCC_ix00 = 0x30307869; // 'ix00'
        private const int FOURCC_indx = 0x78646e69; // 'indx'
        private const int FOURCC_idx1 = 0x31786469; // 'idx1'
        private const int FOURCC_LIST = 0x5453494c; // 'LIST'
        private const int FOURCC_hdrl = 0x6c726468; // 'hdrl'
        private const int FOURCC_avih = 0x68697661; // 'avih'
        private const int FOURCC_strl = 0x6c727473; // 'strl'
        private const int FOURCC_strh = 0x68727473; // 'strh'
        private const int FOURCC_strf = 0x66727473; // 'strf'
        private const int FOURCC_movi = 0x69766f6d; // 'movi'
        private const int FOURCC_JUNK = 0x4b4e554a; // 'JUNK'
        private const int FOURCC_vids = 0x73646976; // 'vids'
        private const int FOURCC_00db = 0x62643030; // '00db'
        private const int FOURCC_00dc = 0x63643030; // '00dc'

        private const int NO_COMPRESSION = 0;
        private const int NO_COMPRESSION_RGB = 0x20424752;
        private const int NO_COMPRESSION_RAW = 0x20574152;
        private const int NO_COMPRESSION_Y800 = 0x30303859;
        private const int NO_COMPRESSION_Y8 = 0x20203859;
        private const int NO_COMPRESSION_GREY = 0x59455247;
        private const int NO_COMPRESSION_Y16 = 0x20363159;
        private const int NO_COMPRESSION_MIL = 0x204c494d;
        private const int AYUV_COMPRESSION = 0x56555941;
        private const int UYVY_COMPRESSION = 0x59565955;
        private const int Y422_COMPRESSION = 0x564E5955;
        private const int UYNV_COMPRESSION = 0x32323459;
        private const int CYUV_COMPRESSION = 0x76757963;
        private const int V422_COMPRESSION = 0x32323456;
        private const int YUY2_COMPRESSION = 0x32595559;
        private const int YUNV_COMPRESSION = 0x564E5559;
        private const int YUYV_COMPRESSION = 0x56595559;
        private const int YVYU_COMPRESSION = 0x55595659;
        private const int I420_COMPRESSION = 0x30323449;
        private const int IYUV_COMPRESSION = 0x56555949;
        private const int YV12_COMPRESSION = 0x32315659;
        private const int NV12_COMPRESSION = 0x3231564E;
        private const int NV21_COMPRESSION = 0x3132564E;
        private const int JPEG_COMPRESSION = 0x6765706a;
        private const int JPEG_COMPRESSION2 = 0x4745504a;
        private const int JPEG_COMPRESSION3 = 0x04;
        private const int MJPG_COMPRESSION = 0x47504a4d;
        private const int PNG_COMPRESSION = 0x20676e70;
        private const int PNG_COMPRESSION2 = 0x20474e50;
        private const int PNG_COMPRESSION3 = 0x05;

        private const int BITMASK24 = 0x10000;
        private const long SIZE_MASK = 0xffffffffL;
        private const long FOUR_GB = 0x100000000L;
        private const int AVIF_HASINDEX = 0x00000010;
        private const byte AVI_INDEX_OF_CHUNKS = 0x01;
        private const byte AVI_INDEX_OF_INDEXES = 0x00;
        private const string PATH_KEY = "avi.reader.path";

        private static readonly byte[] HuffmanTables =
        {
            0xFF, 0xC4, 0x01, 0xA2,
            0x00, 0x00, 0x01, 0x05, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x01, 0x00, 0x03, 0x01, 0x01, 0x01, 0x01,
            0x01, 0x01, 0x01, 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07,
            0x08, 0x09, 0x0A, 0x0B, 0x10, 0x00, 0x02, 0x01, 0x03, 0x03, 0x02, 0x04, 0x03, 0x05, 0x05, 0x04, 0x04, 0x00,
            0x00, 0x01, 0x7D, 0x01, 0x02, 0x03, 0x00, 0x04, 0x11, 0x05, 0x12, 0x21, 0x31, 0x41, 0x06, 0x13, 0x51, 0x61,
            0x07, 0x22, 0x71, 0x14, 0x32, 0x81, 0x91, 0xA1, 0x08, 0x23, 0x42,
            0xB1, 0xC1, 0x15, 0x52, 0xD1, 0xF0, 0x24,
            0x33, 0x62, 0x72, 0x82, 0x09, 0x0A, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x34,
            0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4A, 0x53, 0x54, 0x55, 0x56,
            0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78,
            0x79, 0x7A, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
            0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99,
            0x9A, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9,
            0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9,
            0xBA, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9,
            0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9,
            0xDA, 0xE1, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8,
            0xE9, 0xEA, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7,
            0xF8, 0xF9, 0xFA, 0x11, 0x00, 0x02, 0x01, 0x02, 0x04, 0x04, 0x03, 0x04, 0x07, 0x05, 0x04, 0x04, 0x00, 0x01,
            0x02, 0x77, 0x00, 0x01, 0x02, 0x03, 0x11, 0x04, 0x05, 0x21, 0x31, 0x06, 0x12, 0x41, 0x51, 0x07, 0x61, 0x71,
            0x13, 0x22, 0x32, 0x81, 0x08, 0x14, 0x42, 0x91, 0xA1, 0xB1, 0xC1, 0x09, 0x23, 0x33,
            0x52, 0xF0, 0x15, 0x62,
            0x72, 0xD1, 0x0A, 0x16, 0x24, 0x34, 0xE1, 0x25, 0xF1, 0x17, 0x18, 0x19, 0x1A, 0x26, 0x27, 0x28, 0x29, 0x2A,
            0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4A, 0x53, 0x54, 0x55, 0x56,
            0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78,
            0x79, 0x7A, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
            0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98,
            0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8,
            0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8,
            0xB9, 0xBA, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8,
            0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8,
            0xD9, 0xDA, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8,
            0xE9, 0xEA, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
            0xF9, 0xFA
        };

        private static bool staticConvertToGray;
        private static bool staticFlipVertical;
        private static bool staticIsVirtual = true;

        private string? path;
        private string? fileName;
        private string? fileDir;
        private int firstFrame = 1;
        private int lastFrame;
        private bool convertToGray;
        private bool flipVertical;
        private new bool isVirtual;

        private FileStream? raFile;
        private string? raFilePath;
        private bool headerOK;
        private int streamNumber;
        private int type0xdb, type0xdc;
        private long fileSize;
        private long headerPositionEnd;
        private long indexPosition;
        private long indexPositionEnd;
        private long moviPosition;
        private int paddingGranularity = 2;
        private int frameNumber = 1;
        private int lastFrameToRead = int.MaxValue;
        private int totalFramesFromIndex;
        private bool indexForCountingOnly;
        private bool isOversizedAvi1;

        private int dataCompression;
        private bool isPlanarFormat;
        private int scanLineSize;
        private bool dataTopDown;
        private ColorModel? cm;
        private bool variableLength;

        private List<long[]>? frameInfos;
        private ImageStack? stack;
        private ImagePlus? imp;
        private readonly bool verbose = IJ.debugMode;
        private long startTimeMs;
        private bool aborting;
        private bool _displayDialog = true;
        private string? errorText;

        private int dwMicroSecPerFrame;
        private int dwFlags;
        private int dwTotalFrames;
        private int dwWidth;
        private int dwStreamScale;
        private int dwStreamRate;
        private int dwStreamSampleSize;

        private int biHeight;
        private short biBitCount;
        private int biCompression;
        private int biClrUsed;

        private readonly object frameReadLock = new object();

        public AVI_Reader()
        {
        }

        public AVI_Reader(int width, int height, ColorModel? cm) : base(width, height, cm, "")
        {
            dwWidth = width;
            biHeight = height;
            this.cm = cm;
        }

        public void run(string arg)
        {
            string? options = IJ.isMacro() ? Macro.GetOptions() : null;
            if (options != null && options.Contains("select=", StringComparison.Ordinal) && !options.Contains("open=", StringComparison.Ordinal))
                Macro.setOptions(options.Replace("select=", "open=", StringComparison.Ordinal));

            path = arg;
            if (_displayDialog && !showDialog())
                return;
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                openAndReadHeader(path);
            }
            catch (Exception e)
            {
                error(exceptionMessage(e));
                return;
            }
            finally
            {
                closeFile(raFile);
                raFile = null;
            }

            errorText = null;
            ImageStack? resultStack = makeStack(path, firstFrame, lastFrame, isVirtual, convertToGray, flipVertical);
            if (aborting)
                return;
            if (resultStack == null || resultStack.getSize() == 0 || resultStack.getProcessor(1) == null)
            {
                error(errorText ?? "Error: No Frames Found");
                return;
            }

            if (fileName == null)
                fileName = Path.GetFileName(path);
            if (fileDir == null)
                fileDir = Path.GetDirectoryName(path) ?? "";

            imp = new ImagePlus(WindowManager.getUniqueName(fileName), resultStack);
            if (imp.getBitDepth() == 16)
                imp.getProcessor().resetMinAndMax();
            setFramesPerSecond(imp);

            var fi = new IOFileInfo
            {
                fileName = fileName,
                directory = fileDir
            };
            imp.setFileInfo(fi);

            if (string.IsNullOrEmpty(arg) && (IJ.GetInstance() != null || IJ.isMacro()))
                imp.Show();
        }

        public ImagePlus? getImagePlus() => imp;

        public static ImagePlus? openVirtual(string path) => open(path, true);

        public static ImagePlus? open(string path, string options)
        {
            var reader = new AVI_Reader();
            options ??= "";
            bool isVirt = options.Contains("virtual", StringComparison.OrdinalIgnoreCase);
            bool toGray = options.Contains("convert", StringComparison.OrdinalIgnoreCase);
            bool flip = options.Contains("flip", StringComparison.OrdinalIgnoreCase);
            ImageStack? st = reader.makeStack(path, 1, 0, isVirt, toGray, flip);
            if (st == null || st.getSize() == 0)
                return null;
            var res = new ImagePlus(Path.GetFileName(path), st);
            reader.setFramesPerSecond(res);
            return res;
        }

        public static ImagePlus? open(string path, bool virtualStack)
        {
            var reader = new AVI_Reader();
            ImageStack? st = reader.makeStack(path, 1, 0, virtualStack, false, false);
            if (st == null || st.getSize() == 0)
                return null;
            var res = new ImagePlus(Path.GetFileName(path), st);
            reader.setFramesPerSecond(res);
            return res;
        }

        public ImageStack? makeStack(string aviPath, int firstFrame, int lastFrame,
            bool isVirtual, bool convertToGray, bool flipVertical)
        {
            this.firstFrame = Math.Max(1, firstFrame);
            this.lastFrame = lastFrame;
            this.isVirtual = isVirtual;
            this.convertToGray = convertToGray;
            this.flipVertical = flipVertical;
            IJ.showProgress(.001);
            try
            {
                readAVI(aviPath);
            }
            catch (Exception e)
            {
                errorText = exceptionMessage(e);
                if (isVirtual || stack == null || stack.getSize() == 0)
                    return null;
            }
            finally
            {
                closeFile(raFile);
                raFile = null;
                IJ.showProgress(1.0);
            }

            if (isVirtual && frameInfos != null)
                stack = this;
            if (stack != null && cm != null && !convertToGray)
                stack.setColorModel(cm);
            return stack;
        }

        public string? getErrorText() => errorText;

        public override ImageProcessor? getProcessor(int n)
        {
            if (frameInfos == null || frameInfos.Count == 0 || raFilePath == null)
                return null;
            n = translate(n);
            if (n < 1 || n > frameInfos.Count)
                throw new ArgumentOutOfRangeException(nameof(n));

            object? pixels;
            lock (frameReadLock)
            {
                using var rFile = new FileStream(raFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                long[] frameInfo = frameInfos[n - 1];
                pixels = readFrame(rFile, frameInfo[0], (int)frameInfo[1]);
            }
            if (pixels == null)
                return null;

            ImageProcessor ip = pixels switch
            {
                byte[] bp => new ByteProcessor(dwWidth, biHeight, bp, convertToGray ? null : cm),
                short[] sp => new ShortProcessor(dwWidth, biHeight, sp, cm),
                _ => new ColorProcessor(dwWidth, biHeight, (int[])pixels)
            };
            ip.setSliceNumber(n);
            return ip;
        }

        public override int getWidth() => dwWidth;
        public override int getHeight() => biHeight;
        public override int getSize() => frameInfos?.Count ?? 0;

        public override string getSliceLabel(int n)
        {
            if (frameInfos == null || n < 1 || n > frameInfos.Count)
                throw new ArgumentOutOfRangeException(nameof(n));
            return frameLabel(frameInfos[n - 1][2]);
        }

        public override void deleteSlice(int n)
        {
            if (frameInfos == null || frameInfos.Count == 0)
                return;
            if (n < 1 || n > frameInfos.Count)
                throw new ArgumentOutOfRangeException(nameof(n));
            frameInfos.RemoveAt(n - 1);
        }

        private bool showDialog()
        {
            if (lastFrame != -1)
                lastFrame = dwTotalFrames;
            if (!IJ.isMacro())
            {
                convertToGray = staticConvertToGray;
                flipVertical = staticFlipVertical;
                isVirtual = staticIsVirtual;
            }
            string? options = Macro.GetOptions();
            if (options != null && options.Contains("open=", StringComparison.Ordinal))
                Macro.setOptions(options.Replace("open=", "avi=", StringComparison.Ordinal));

            if (string.IsNullOrEmpty(path))
                path = Prefs.get(PATH_KEY, Path.Combine(IJ.getDir("downloads") ?? "", "movie.avi"));

            var gd = new GenericDialog("AVI Reader");
            gd.addStringField("AVI:", path, 29);
            gd.addCheckbox("Use Virtual Stack", isVirtual);
            gd.addCheckbox("Convert to Grayscale", convertToGray);
            gd.addCheckbox("Flip Vertical", flipVertical);
            gd.addNumericField("First:", firstFrame, 0);
            gd.addNumericField("Last:", lastFrame, 0, 6, "*");
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            path = gd.getNextString();
            Prefs.set(PATH_KEY, path);
            fileName = Path.GetFileName(path);
            fileDir = IJ.addSeparator(Path.GetDirectoryName(path) ?? "");
            isVirtual = gd.getNextBoolean();
            convertToGray = gd.getNextBoolean();
            flipVertical = gd.getNextBoolean();
            double first = gd.getNextNumber();
            if (!double.IsNaN(first)) firstFrame = Math.Max(1, (int)first);
            double last = gd.getNextNumber();
            if (!double.IsNaN(last)) lastFrame = (int)last;

            if (!IJ.isMacro())
            {
                staticConvertToGray = convertToGray;
                staticFlipVertical = flipVertical;
                staticIsVirtual = isVirtual;
            }
            IJ.register(typeof(AVI_Reader));
            return true;
        }

        private void readAVI(string aviPath)
        {
            if (!headerOK)
            {
                openAndReadHeader(aviPath);
            }
            else
            {
                raFilePath = aviPath;
                raFile = new FileStream(aviPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                fileSize = raFile.Length;
            }

            if (lastFrame > 0)
                lastFrameToRead = lastFrame;
            else if (lastFrame < 0 && dwTotalFrames > 0)
                lastFrameToRead = dwTotalFrames + lastFrame;
            else
                lastFrameToRead = int.MaxValue;

            if (lastFrameToRead < firstFrame)
                return;

            bool hasIndex = (dwFlags & AVIF_HASINDEX) != 0;
            if (isVirtual || firstFrame > 1)
            {
                frameInfos = new List<long[]>(100);
                if (indexPosition > 0)
                {
                    raFile!.Seek(indexPosition, SeekOrigin.Begin);
                    findFourccAndRead(FOURCC_indx, false, indexPositionEnd, false);
                }
                if (hasIndex && frameInfos.Count == 0)
                {
                    raFile!.Seek(headerPositionEnd, SeekOrigin.Begin);
                    moviPosition = findFourccAndSkip(FOURCC_movi, true, fileSize);
                    if (moviPosition < 0)
                        throw new InvalidDataException("AVI File has no movie data");
                    long posBehindMovie = raFile.Position;
                    while (posBehindMovie < fileSize - 8)
                    {
                        raFile.Seek(posBehindMovie, SeekOrigin.Begin);
                        if (posBehindMovie > FOUR_GB)
                            isOversizedAvi1 = true;
                        long nextPos = findFourccAndRead(FOURCC_idx1, false, fileSize, false);
                        if (nextPos >= 0)
                            break;
                        posBehindMovie += FOUR_GB;
                    }
                }
            }

            if (isVirtual && frameInfos != null && frameInfos.Count > 0)
                return;

            raFile!.Seek(headerPositionEnd, SeekOrigin.Begin);
            if (firstFrame > 1 && frameInfos != null && frameInfos.Count > 0)
            {
                long[] frameInfo = frameInfos[0];
                raFile.Seek(frameInfo[0] - 8, SeekOrigin.Begin);
                frameNumber = firstFrame;
                readMovieData(fileSize);
            }
            else
            {
                frameNumber = 1;
                findFourccAndRead(FOURCC_movi, true, fileSize, true);
            }

            long pos = raFile.Position;
            while (pos > 0 && pos < fileSize && frameNumber < lastFrameToRead + 1)
                pos = findFourccAndRead(FOURCC_RIFF, false, fileSize, false);
        }

        private void openAndReadHeader(string aviPath)
        {
            startTimeMs = Environment.TickCount64;
            raFile = new FileStream(aviPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            raFilePath = aviPath;
            fileSize = raFile.Length;
            int fileType = readInt();
            if (fileType != FOURCC_RIFF)
                throw new InvalidDataException("Not an AVI file.");
            _ = readInt();
            int riffType = readInt();
            if (riffType != FOURCC_AVI)
                throw new InvalidDataException("Not an AVI file.");

            findFourccAndRead(FOURCC_hdrl, true, fileSize, true);
            headerOK = true;
        }

        private void readAVIX(long endPosition)
        {
            int riffType = readInt();
            if (riffType != FOURCC_AVIX)
                throw new InvalidDataException("Not an AVI file.");
            findFourccAndRead(FOURCC_movi, true, fileSize, true);
        }

        private long findFourccAndRead(int fourcc, bool isList, long endPosition, bool throwIfMissing)
        {
            long nextPos;
            bool contentOk = false;
            do
            {
                int type = readType(endPosition);
                if (type == 0)
                {
                    if (throwIfMissing)
                        throw new InvalidDataException("Required item '" + fourccString(fourcc) + "' not found");
                    return -1;
                }
                long size = readInt() & SIZE_MASK;
                nextPos = raFile!.Position + size;
                if (nextPos > endPosition || nextPos > fileSize)
                {
                    errorText = "AVI File Error: '" + fourccString(type) + "' has invalid length.";
                    if (fourcc == FOURCC_movi)
                        nextPos = fileSize;
                    else
                        return -1;
                }
                if (isList && type == FOURCC_LIST)
                    type = readInt();
                if (type == fourcc)
                    contentOk = readContents(fourcc, nextPos);
                raFile.Seek(Math.Min(nextPos, fileSize), SeekOrigin.Begin);
                if (contentOk)
                    return nextPos;
            } while (!contentOk);
            return nextPos;
        }

        private long findFourccAndSkip(int fourcc, bool isList, long endPosition)
        {
            while (true)
            {
                int type = readType(endPosition);
                if (type == 0)
                    return -1;
                long size = readInt() & SIZE_MASK;
                long chunkPos = raFile!.Position;
                long nextPos = chunkPos + size;
                if (isList && type == FOURCC_LIST)
                    type = readInt();
                raFile.Seek(Math.Min(nextPos, fileSize), SeekOrigin.Begin);
                if (type == fourcc)
                    return chunkPos;
            }
        }

        private bool readContents(int fourcc, long endPosition)
        {
            switch (fourcc)
            {
                case FOURCC_hdrl:
                    headerPositionEnd = endPosition;
                    findFourccAndRead(FOURCC_avih, false, endPosition, true);
                    findFourccAndRead(FOURCC_strl, true, endPosition, true);
                    return true;
                case FOURCC_avih:
                    readAviHeader();
                    return true;
                case FOURCC_strl:
                    long nextPos = findFourccAndRead(FOURCC_strh, false, endPosition, false);
                    if (nextPos < 0) return false;
                    indexPosition = findFourccAndRead(FOURCC_strf, false, endPosition, true);
                    indexPositionEnd = endPosition;
                    indexForCountingOnly = true;
                    totalFramesFromIndex = 0;
                    nextPos = findFourccAndRead(FOURCC_indx, false, endPosition, false);
                    if (nextPos > 0 && totalFramesFromIndex > dwTotalFrames)
                        dwTotalFrames = totalFramesFromIndex;
                    indexForCountingOnly = false;
                    return true;
                case FOURCC_strh:
                    int streamType = readInt();
                    if (streamType != FOURCC_vids)
                    {
                        streamNumber++;
                        return false;
                    }
                    readStreamHeader();
                    return true;
                case FOURCC_strf:
                    readBitMapInfo(endPosition);
                    return true;
                case FOURCC_indx:
                case FOURCC_ix00:
                    readAvi2Index(endPosition);
                    return true;
                case FOURCC_idx1:
                    readOldFrameIndex(endPosition);
                    return true;
                case FOURCC_RIFF:
                    readAVIX(endPosition);
                    return true;
                case FOURCC_movi:
                    readMovieData(endPosition);
                    return true;
                default:
                    throw new InvalidDataException("Unexpected chunk type " + fourccString(fourcc));
            }
        }

        private void readAviHeader()
        {
            dwMicroSecPerFrame = readInt();
            _ = readInt();
            _ = readInt();
            dwFlags = readInt();
            dwTotalFrames = readInt();
            _ = readInt();
            _ = readInt();
            _ = readInt();
            dwWidth = readInt();
            _ = readInt();
        }

        private void readStreamHeader()
        {
            _ = readInt(); // fccStreamHandler
            _ = readInt();
            _ = readInt();
            _ = readInt();
            dwStreamScale = readInt();
            dwStreamRate = readInt();
            _ = readInt();
            _ = readInt();
            _ = readInt();
            _ = readInt();
            dwStreamSampleSize = readInt();
            if (dwStreamSampleSize > 1)
                throw new NotSupportedException("Video stream with >1 frame/chunk not supported");
            type0xdb = FOURCC_00db + (streamNumber << 8);
            type0xdc = FOURCC_00dc + (streamNumber << 8);
        }

        private void readAvi2Index(long endPosition)
        {
            short wLongsPerEntry = readShort();
            _ = raFile!.ReadByte(); // bIndexSubType
            byte bIndexType = (byte)raFile.ReadByte();
            int nEntriesInUse = readInt();
            int dwChunkId = readInt();
            long qwBaseOffset = readLong();
            _ = readInt();

            if (bIndexType == AVI_INDEX_OF_INDEXES)
            {
                if (wLongsPerEntry != 4) return;
                for (int i = 0; i < nEntriesInUse; i++)
                {
                    long qwOffset = readLong();
                    int dwSize = readInt();
                    _ = readInt();
                    long nextPtr = raFile.Position;
                    raFile.Seek(qwOffset, SeekOrigin.Begin);
                    findFourccAndRead(FOURCC_ix00, false, qwOffset + dwSize, false);
                    raFile.Seek(nextPtr, SeekOrigin.Begin);
                    if (frameNumber > lastFrameToRead) break;
                }
            }
            else if (bIndexType == AVI_INDEX_OF_CHUNKS)
            {
                if (wLongsPerEntry != 2) return;
                if (dwChunkId != type0xdb && dwChunkId != type0xdc) return;
                if (indexForCountingOnly)
                {
                    totalFramesFromIndex += nEntriesInUse;
                    return;
                }
                for (int i = 0; i < nEntriesInUse; i++)
                {
                    long dwOffset = readInt() & SIZE_MASK;
                    long pos = qwBaseOffset + dwOffset;
                    int dwSize = readInt();
                    if (isVirtual) IJ.showProgress((double)frameNumber / lastFrameToRead);
                    if (frameNumber >= firstFrame && dwSize > 0)
                        frameInfos!.Add(new[] { pos, dwSize, (long)frameNumber * dwMicroSecPerFrame });
                    frameNumber++;
                    if (frameNumber > lastFrameToRead) break;
                }
            }
        }

        private void readOldFrameIndex(long endPosition)
        {
            int offset = -1;
            int[] offsetsToTry = { 0, (int)moviPosition };
            long lastFramePos = 0;
            while (raFile!.Position + 16 <= endPosition)
            {
                int dwChunkId = readInt();
                _ = readInt();
                int dwOffset = readInt();
                int dwSize = readInt();
                if ((dwChunkId == type0xdb || dwChunkId == type0xdc) && dwSize > 0)
                {
                    if (offset < 0)
                    {
                        long temp = raFile.Position;
                        foreach (int cand in offsetsToTry)
                        {
                            long pos = (dwOffset + cand) & SIZE_MASK;
                            if (pos < moviPosition || pos + 4 > fileSize) continue;
                            raFile.Seek(pos, SeekOrigin.Begin);
                            if (readInt() == dwChunkId)
                            {
                                offset = cand;
                                break;
                            }
                        }
                        raFile.Seek(temp, SeekOrigin.Begin);
                        if (offset < 0) return;
                    }
                    long framePos = (dwOffset & SIZE_MASK) + offset;
                    if (isOversizedAvi1)
                        while (framePos < lastFramePos) framePos += FOUR_GB;
                    lastFramePos = framePos;
                    if (frameNumber >= firstFrame)
                        frameInfos!.Add(new[] { framePos + 8, dwSize, (long)frameNumber * dwMicroSecPerFrame });
                    frameNumber++;
                    if (frameNumber > lastFrameToRead) break;
                }
            }
        }

        private void readBitMapInfo(long endPosition)
        {
            _ = readInt(); // biSize
            _ = readInt(); // biWidth
            biHeight = readInt();
            _ = readShort(); // biPlanes
            biBitCount = readShort();
            biCompression = readInt();
            _ = readInt(); // biSizeImage
            _ = readInt();
            _ = readInt();
            biClrUsed = readInt();
            _ = readInt();

            int allowedBitCount = 0;
            bool readPalette = false;
            switch (biCompression)
            {
                case NO_COMPRESSION:
                case NO_COMPRESSION_RGB:
                case NO_COMPRESSION_RAW:
                    dataCompression = NO_COMPRESSION;
                    dataTopDown = biHeight < 0;
                    allowedBitCount = 8 | BITMASK24 | 32;
                    readPalette = biBitCount <= 8;
                    break;
                case NO_COMPRESSION_Y8:
                case NO_COMPRESSION_GREY:
                case NO_COMPRESSION_Y800:
                    dataTopDown = true;
                    dataCompression = NO_COMPRESSION;
                    allowedBitCount = 8;
                    break;
                case NO_COMPRESSION_Y16:
                case NO_COMPRESSION_MIL:
                    dataCompression = NO_COMPRESSION;
                    allowedBitCount = 16;
                    break;
                case AYUV_COMPRESSION:
                    dataCompression = AYUV_COMPRESSION;
                    allowedBitCount = 32;
                    break;
                case UYVY_COMPRESSION:
                case UYNV_COMPRESSION:
                    dataTopDown = true;
                    dataCompression = UYVY_COMPRESSION;
                    allowedBitCount = 16;
                    break;
                case CYUV_COMPRESSION:
                case V422_COMPRESSION:
                    dataCompression = UYVY_COMPRESSION;
                    allowedBitCount = 16;
                    break;
                case YUY2_COMPRESSION:
                case YUNV_COMPRESSION:
                case YUYV_COMPRESSION:
                    dataTopDown = true;
                    dataCompression = YUY2_COMPRESSION;
                    allowedBitCount = 16;
                    break;
                case YVYU_COMPRESSION:
                    dataTopDown = true;
                    dataCompression = YVYU_COMPRESSION;
                    allowedBitCount = 16;
                    break;
                case IYUV_COMPRESSION:
                case I420_COMPRESSION:
                case YV12_COMPRESSION:
                case NV12_COMPRESSION:
                case NV21_COMPRESSION:
                    dataCompression = biCompression == IYUV_COMPRESSION ? I420_COMPRESSION : biCompression;
                    dataTopDown = biHeight > 0;
                    isPlanarFormat = true;
                    allowedBitCount = 12;
                    break;
                case JPEG_COMPRESSION:
                case JPEG_COMPRESSION2:
                case JPEG_COMPRESSION3:
                case MJPG_COMPRESSION:
                    dataCompression = JPEG_COMPRESSION;
                    variableLength = true;
                    break;
                case PNG_COMPRESSION:
                case PNG_COMPRESSION2:
                case PNG_COMPRESSION3:
                    dataCompression = PNG_COMPRESSION;
                    variableLength = true;
                    break;
                default:
                    throw new NotSupportedException("Unsupported compression: 0x" + biCompression.ToString("x"));
            }

            int bitCountTest = biBitCount == 24 ? BITMASK24 : biBitCount;
            if (allowedBitCount != 0 && (bitCountTest & allowedBitCount) == 0)
                throw new NotSupportedException($"Unsupported: {biBitCount} bits/pixel for compression '{fourccString(biCompression)}'");

            if (biHeight < 0)
                biHeight = -biHeight;
            if (isPlanarFormat && ((dwWidth & 1) != 0 || (biHeight & 1) != 0))
                throw new InvalidDataException("Odd size unsupported for planar YUV format");

            scanLineSize = isPlanarFormat ? (dwWidth * biBitCount) / 8 : ((dwWidth * biBitCount + 31) / 32) * 4;
            long spaceForPalette = endPosition - raFile!.Position;
            if (readPalette && biClrUsed == 0 && spaceForPalette > 0)
                biClrUsed = 1 << biBitCount;

            if (readPalette && biClrUsed > 0 && spaceForPalette >= biClrUsed * 4)
            {
                byte[] pr = new byte[biClrUsed];
                byte[] pg = new byte[biClrUsed];
                byte[] pb = new byte[biClrUsed];
                for (int i = 0; i < biClrUsed; i++)
                {
                    pb[i] = (byte)raFile.ReadByte();
                    pg[i] = (byte)raFile.ReadByte();
                    pr[i] = (byte)raFile.ReadByte();
                    _ = raFile.ReadByte();
                }
                cm = new IndexColorModel(biBitCount, biClrUsed, pr, pg, pb);
            }
        }

        private void readMovieData(long endPosition)
        {
            if (isVirtual)
                frameInfos ??= new List<long[]>(Math.Min(1000, Math.Max(16, dwTotalFrames)));
            else
                stack ??= new ImageStack(dwWidth, biHeight);

            while (true)
            {
                int type = readType(endPosition);
                if (type == 0) break;
                long size = readInt() & SIZE_MASK;
                long pos = raFile!.Position;
                long nextPos = pos + size;
                if (nextPos > endPosition && nextPos < fileSize - 8 && fileSize > FOUR_GB)
                    endPosition = fileSize;

                if ((type == type0xdb || type == type0xdc) && size > 0)
                {
                    IJ.showProgress((double)frameNumber / lastFrameToRead);
                    if (frameNumber >= firstFrame)
                    {
                        if (isVirtual)
                        {
                            frameInfos!.Add(new[] { pos, size, (long)frameNumber * dwMicroSecPerFrame });
                        }
                        else
                        {
                            object? pixels = readFrame(raFile, pos, (int)size);
                            string label = frameLabel((long)frameNumber * dwMicroSecPerFrame);
                            stack!.addSlice(label, pixels);
                        }
                    }
                    frameNumber++;
                    if (frameNumber > lastFrameToRead) break;
                }
                if (nextPos > endPosition) break;
                raFile.Seek(nextPos, SeekOrigin.Begin);
            }
        }

        private object? readFrame(FileStream rFile, long filePos, int size)
        {
            rFile.Seek(filePos, SeekOrigin.Begin);
            if (variableLength)
                return readCompressedFrame(rFile, size);
            return readFixedLengthFrame(rFile, size);
        }

        private object readCompressedFrame(FileStream rFile, int size)
        {
            byte[] raw = new byte[size];
            ReadExact(rFile, raw, size);
            if (biCompression == MJPG_COMPRESSION)
                raw = InjectHuffmanTablesIfMissing(raw);

            using var ms = new MemoryStream(raw, writable: false);
            using var bmp = new Bitmap(ms);

            ImageProcessor ip;
            if (bmp.PixelFormat == System.Drawing.Imaging.PixelFormat.Format8bppIndexed && !convertToGray)
            {
                var palette = bmp.Palette.Entries;
                int count = Math.Min(256, palette.Length);
                byte[] r = new byte[count];
                byte[] g = new byte[count];
                byte[] b = new byte[count];
                for (int i = 0; i < count; i++)
                {
                    r[i] = palette[i].R;
                    g[i] = palette[i].G;
                    b[i] = palette[i].B;
                }
                cm = new IndexColorModel(8, count, r, g, b);
                ip = new ByteProcessor(bmp);
                ip.setColorModel(cm);
            }
            else
            {
                ip = new ColorProcessor(bmp);
            }

            if (convertToGray && ip is not ByteProcessor)
                ip = ip.convertToByte(false);
            if (flipVertical)
                ip.flipVertical();
            if (ip.getWidth() != dwWidth || ip.getHeight() != biHeight)
                ip = ip.resize(dwWidth, biHeight);
            return ip.getPixels();
        }

        private static byte[] InjectHuffmanTablesIfMissing(byte[] jpegBytes)
        {
            if (jpegBytes.Length < 6 || jpegBytes[0] != 0xFF || jpegBytes[1] != 0xD8)
                return jpegBytes;

            int offset = 2;
            while (offset + 4 < jpegBytes.Length)
            {
                int marker = (jpegBytes[offset] << 8) | jpegBytes[offset + 1];
                if (marker == 0xFFC4)
                    return jpegBytes;
                if (marker == 0xFFDA || marker == 0xFFD9)
                {
                    byte[] patched = new byte[jpegBytes.Length + HuffmanTables.Length];
                    Buffer.BlockCopy(jpegBytes, 0, patched, 0, offset);
                    Buffer.BlockCopy(HuffmanTables, 0, patched, offset, HuffmanTables.Length);
                    Buffer.BlockCopy(jpegBytes, offset, patched, offset + HuffmanTables.Length, jpegBytes.Length - offset);
                    return patched;
                }
                offset += 2;
                int segLen = (jpegBytes[offset] << 8) | jpegBytes[offset + 1];
                if (segLen < 2) break;
                offset += segLen;
            }
            return jpegBytes;
        }

        private object readFixedLengthFrame(FileStream rFile, int size)
        {
            if (size < scanLineSize * biHeight)
                size = scanLineSize * biHeight;
            byte[] rawData = new byte[size];
            ReadExact(rFile, rawData, size);

            bool topDown = flipVertical ? !dataTopDown : dataTopDown;
            if (biBitCount <= 8 || convertToGray)
            {
                byte[] bPixels = new byte[dwWidth * biHeight];
                if (isPlanarFormat)
                {
                    int offset = topDown ? 0 : (biHeight - 1) * dwWidth;
                    int rawOffset = 0;
                    for (int i = biHeight - 1; i >= 0; i--)
                    {
                        Buffer.BlockCopy(rawData, rawOffset, bPixels, offset, dwWidth);
                        rawOffset += dwWidth;
                        offset += topDown ? dwWidth : -dwWidth;
                    }
                }
                else
                {
                    int offset = topDown ? 0 : (biHeight - 1) * dwWidth;
                    int rawOffset = 0;
                    for (int i = biHeight - 1; i >= 0; i--)
                    {
                        if (biBitCount <= 8)
                            Buffer.BlockCopy(rawData, rawOffset, bPixels, offset, dwWidth);
                        else
                            unpackGray(rawData, rawOffset, bPixels, offset, dwWidth);
                        rawOffset += scanLineSize;
                        offset += topDown ? dwWidth : -dwWidth;
                    }
                }
                return bPixels;
            }

            if (biBitCount == 16 && dataCompression == NO_COMPRESSION)
            {
                short[] sPixels = new short[dwWidth * biHeight];
                int offset = topDown ? 0 : (biHeight - 1) * dwWidth;
                int rawOffset = 0;
                for (int i = biHeight - 1; i >= 0; i--)
                {
                    unpackShort(rawData, rawOffset, sPixels, offset, dwWidth);
                    rawOffset += scanLineSize;
                    offset += topDown ? dwWidth : -dwWidth;
                }
                return sPixels;
            }

            int[] cPixels = new int[dwWidth * biHeight];
            if (isPlanarFormat)
            {
                unpackPlanarImage(rawData, cPixels, topDown);
            }
            else
            {
                int offset = topDown ? 0 : (biHeight - 1) * dwWidth;
                int rawOffset = 0;
                for (int i = biHeight - 1; i >= 0; i--)
                {
                    unpack(rawData, rawOffset, cPixels, offset, dwWidth);
                    rawOffset += scanLineSize;
                    offset += topDown ? dwWidth : -dwWidth;
                }
            }
            return cPixels;
        }

        private void unpackGray(byte[] rawData, int rawOffset, byte[] pixels, int byteOffset, int w)
        {
            int j = byteOffset;
            int k = rawOffset;
            if (dataCompression == 0)
            {
                for (int i = 0; i < w; i++)
                {
                    int b0 = rawData[k++] & 0xff;
                    int b1 = rawData[k++] & 0xff;
                    int b2 = rawData[k++] & 0xff;
                    if (biBitCount == 32) k++;
                    pixels[j++] = (byte)((b0 * 934 + b1 * 4809 + b2 * 2449 + 4096) >> 13);
                }
            }
            else
            {
                if (dataCompression == UYVY_COMPRESSION || dataCompression == AYUV_COMPRESSION)
                    k++;
                int step = dataCompression == AYUV_COMPRESSION ? 4 : 2;
                for (int i = 0; i < w; i++)
                {
                    pixels[j++] = rawData[k];
                    k += step;
                }
            }
        }

        private static void unpackShort(byte[] rawData, int rawOffset, short[] pixels, int shortOffset, int w)
        {
            int j = shortOffset;
            int k = rawOffset;
            for (int i = 0; i < w; i++)
                pixels[j++] = (short)((rawData[k++] & 0xff) | ((rawData[k++] & 0xff) << 8));
        }

        private void unpack(byte[] rawData, int rawOffset, int[] pixels, int intOffset, int w)
        {
            int j = intOffset;
            int k = rawOffset;
            switch (dataCompression)
            {
                case NO_COMPRESSION:
                    for (int i = 0; i < w; i++)
                    {
                        uint b0 = (uint)(rawData[k++] & 0xff);
                        uint b1 = (uint)(rawData[k++] & 0xff) << 8;
                        uint b2 = (uint)(rawData[k++] & 0xff) << 16;
                        if (biBitCount == 32) k++;
                        pixels[j++] = unchecked((int)(0xff000000u | b0 | b1 | b2));
                    }
                    break;
                case YUY2_COMPRESSION:
                    for (int i = 0; i < w / 2; i++)
                    {
                        int y0 = rawData[k++] & 0xff;
                        int u = (sbyte)(rawData[k++] ^ 0x80);
                        int y1 = rawData[k++] & 0xff;
                        int v = (sbyte)(rawData[k++] ^ 0x80);
                        writeRGBfromYUV(y0, u, v, pixels, j++);
                        writeRGBfromYUV(y1, u, v, pixels, j++);
                    }
                    break;
                case UYVY_COMPRESSION:
                    for (int i = 0; i < w / 2; i++)
                    {
                        int u = (sbyte)(rawData[k++] ^ 0x80);
                        int y0 = rawData[k++] & 0xff;
                        int v = (sbyte)(rawData[k++] ^ 0x80);
                        int y1 = rawData[k++] & 0xff;
                        writeRGBfromYUV(y0, u, v, pixels, j++);
                        writeRGBfromYUV(y1, u, v, pixels, j++);
                    }
                    break;
                case YVYU_COMPRESSION:
                    for (int i = 0; i < w / 2; i++)
                    {
                        int y0 = rawData[k++] & 0xff;
                        int v = (sbyte)(rawData[k++] ^ 0x80);
                        int y1 = rawData[k++] & 0xff;
                        int u = (sbyte)(rawData[k++] ^ 0x80);
                        writeRGBfromYUV(y0, u, v, pixels, j++);
                        writeRGBfromYUV(y1, u, v, pixels, j++);
                    }
                    break;
                case AYUV_COMPRESSION:
                    for (int i = 0; i < w; i++)
                    {
                        k++;
                        int y = rawData[k++] & 0xff;
                        int v = (sbyte)(rawData[k++] ^ 0x80);
                        int u = (sbyte)(rawData[k++] ^ 0x80);
                        writeRGBfromYUV(y, u, v, pixels, j++);
                    }
                    break;
            }
        }

        private void unpackPlanarImage(byte[] rawData, int[] cPixels, bool topDown)
        {
            int w = dwWidth, h = biHeight;
            int uP = w * h, vP = w * h;
            int uvInc = (dataCompression == NV12_COMPRESSION || dataCompression == NV21_COMPRESSION) ? 2 : 1;
            if (dataCompression == YV12_COMPRESSION) uP += w * h / 4;
            else if (dataCompression == I420_COMPRESSION) vP += w * h / 4;
            else if (dataCompression == NV12_COMPRESSION) vP++;
            else uP++;

            int lineOutInc = topDown ? w : -w;
            for (int line = 0; line < h; line += 2)
            {
                int pRaw0 = line * w;
                int pRawEnd = pRaw0 + w;
                int pOut = topDown ? line * w : (h - line - 1) * w;
                for (int pRaw = pRaw0; pRaw < pRawEnd;)
                {
                    int u = (sbyte)(rawData[uP] ^ 0x80);
                    int v = (sbyte)(rawData[vP] ^ 0x80);
                    writeRGBfromYUV(rawData[pRaw] & 0xff, u, v, cPixels, pOut);
                    writeRGBfromYUV(rawData[pRaw + w] & 0xff, u, v, cPixels, pOut + lineOutInc);
                    pRaw++; pOut++;
                    writeRGBfromYUV(rawData[pRaw] & 0xff, u, v, cPixels, pOut);
                    writeRGBfromYUV(rawData[pRaw + w] & 0xff, u, v, cPixels, pOut + lineOutInc);
                    pRaw++; pOut++;
                    uP += uvInc; vP += uvInc;
                }
            }
        }

        private static void writeRGBfromYUV(int y, int u, int v, int[] pixels, int idx)
        {
            int r = Math.Clamp((9535 * y + 13074 * v - 148464) >> 13, 0, 255);
            int g = Math.Clamp((9535 * y - 6660 * v - 3203 * u - 148464) >> 13, 0, 255);
            int b = Math.Clamp((9535 * y + 16531 * u - 148464) >> 13, 0, 255);
            pixels[idx] = unchecked((int)(0xff000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b));
        }

        private long readLong()
        {
            long low = readInt() & SIZE_MASK;
            long high = readInt() & SIZE_MASK;
            return (high << 32) | low;
        }

        private int readInt()
        {
            int b0 = raFile!.ReadByte();
            int b1 = raFile.ReadByte();
            int b2 = raFile.ReadByte();
            int b3 = raFile.ReadByte();
            if ((b0 | b1 | b2 | b3) < 0)
                throw new EndOfStreamException();
            return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
        }

        private short readShort()
        {
            int b0 = raFile!.ReadByte();
            int b1 = raFile.ReadByte();
            if ((b0 | b1) < 0)
                throw new EndOfStreamException();
            return (short)((b1 << 8) | b0);
        }

        private int readType(long endPosition)
        {
            while (true)
            {
                long pos = raFile!.Position;
                if (pos % paddingGranularity != 0)
                {
                    pos = (pos / paddingGranularity + 1) * paddingGranularity;
                    raFile.Seek(pos, SeekOrigin.Begin);
                }
                if (pos + 8 > endPosition || pos + 8 > fileSize)
                    return 0;
                int type = readInt();
                if (type != FOURCC_JUNK)
                    return type;
                long size = readInt() & SIZE_MASK;
                raFile.Seek(Math.Min(fileSize, raFile.Position + size), SeekOrigin.Begin);
            }
        }

        private static void ReadExact(FileStream stream, byte[] buf, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = stream.Read(buf, total, count - total);
                if (n <= 0)
                    throw new EndOfStreamException($"Frame ended prematurely after {total} bytes");
                total += n;
            }
        }

        private void setFramesPerSecond(ImagePlus target)
        {
            if (dwMicroSecPerFrame < 1000 && dwStreamRate > 0)
                dwMicroSecPerFrame = (int)(dwStreamScale * 1e6 / dwStreamRate);
            if (dwMicroSecPerFrame >= 1000)
                target.getCalibration().fps = 1e6 / dwMicroSecPerFrame;
        }

        private static string frameLabel(long timeMicroSec) => IJ.d2s(timeMicroSec / 1.0e6) + " s";

        private static string fourccString(int fourcc)
        {
            char[] chars = new char[4];
            for (int i = 0; i < 4; i++)
            {
                chars[i] = (char)(fourcc & 0xff);
                fourcc >>= 8;
            }
            return new string(chars);
        }

        private static void closeFile(FileStream? stream) => stream?.Dispose();

        private void error(string msg)
        {
            aborting = true;
            IJ.error("AVI Reader", msg);
        }

        private static string exceptionMessage(Exception e) => "An error occurred reading the AVI file.\n \n" + e.Message;

        public void displayDialog(bool display) => _displayDialog = display;
        public void setVirtual(bool virt) => isVirtual = virt;
    }
}
