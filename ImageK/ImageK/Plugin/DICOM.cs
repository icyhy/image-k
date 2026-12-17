using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using ImageK.IO;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** This plugin decodes DICOM and ACR/NEMA files (uncompressed single/multi-frame,
        little/big endian, 8/16/32-bit, float pixel data, RGB/RGB_PLANAR, palette LUT,
        and encapsulated baseline JPEG frames). */
    public class DICOM : ImagePlus, PlugIn
    {
        private bool showErrors = true;
        private bool gettingInfo;
        private InputStream? inputStream;
        private string info = "";
        private string? lastError;

        public DICOM()
        {
        }

        public DICOM(InputStream bis)
        {
            inputStream = bis;
        }

        public void run(string arg)
        {
            var od = new OpenDialog("Open Dicom...", arg);
            string directory = od.getDirectory() ?? "";
            string? fileName = od.getFileName();
            if (fileName == null)
                return;

            var dd = new DicomDecoder(directory, fileName)
            {
                inputStream = inputStream
            };

            IOFileInfo? fi = null;
            try
            {
                fi = dd.getFileInfo();
            }
            catch (Exception e)
            {
                lastError = e.Message;
                IJ.ShowStatus("");
                if (e.Message != null && !e.Message.Contains("EOF", StringComparison.Ordinal) && showErrors)
                {
                    IJ.error("DICOM Reader", e.GetType().Name + "\n \n" + e.Message);
                    return;
                }
                if (!dd.dicmFound() && showErrors)
                {
                    string msg = "This does not appear to be a valid\n"
                               + "DICOM file. It does not have the\n"
                               + "characters 'DICM' at offset 128.";
                    IJ.error("DICOM Reader", msg);
                    return;
                }
                return;
            }

            if (gettingInfo)
            {
                info = dd.getDicomInfo();
                return;
            }

            ImagePlus? imp = dd.decodedEncapsulatedImage;
            if (imp == null && fi != null && fi.width > 0 && fi.height > 0 && fi.offset > 0)
            {
                var fo = new FileOpener(fi);
                imp = fo.openImage();
            }

            if (imp != null && fi != null && fi.width > 0 && fi.height > 0)
            {
                bool openAsFloat = (dd.rescaleSlope != 1.0 && !(Prefs.ignoreRescaleSlope || Prefs.fixedDicomScaling))
                    || Prefs.openDicomsAsFloat;

                string? options = Macro.GetOptions();
                if (openAsFloat && imp.getBitDepth() != 24)
                {
                    IJ.run(imp, "32-bit", "");
                    if (dd.rescaleSlope != 1.0)
                        IJ.run(imp, "Multiply...", "value=" + dd.rescaleSlope.ToString(CultureInfo.InvariantCulture) + " stack");
                    if (dd.rescaleIntercept != 0.0)
                        IJ.run(imp, "Add...", "value=" + dd.rescaleIntercept.ToString(CultureInfo.InvariantCulture) + " stack");
                    if (imp.getStackSize() > 1)
                    {
                        imp.setSlice(imp.getStackSize() / 2);
                        ImageStatistics stats = imp.getRawStatistics();
                        imp.setDisplayRange(stats.min, stats.max);
                    }
                }
                else if (fi.fileType == IOFileInfo.GRAY16_SIGNED)
                {
                    if (dd.rescaleIntercept != 0.0 && (dd.rescaleSlope == 1.0 || Prefs.fixedDicomScaling))
                    {
                        double[] coeff = { dd.rescaleSlope * (-32768) + dd.rescaleIntercept, dd.rescaleSlope };
                        imp.getCalibration().setFunction(Calibration.STRAIGHT_LINE, coeff, "Gray Value");
                    }
                }
                else if (dd.rescaleIntercept != 0.0 &&
                         (dd.rescaleSlope == 1.0 || Prefs.fixedDicomScaling || fi.fileType == IOFileInfo.GRAY8))
                {
                    double[] coeff = { dd.rescaleIntercept, dd.rescaleSlope };
                    imp.getCalibration().setFunction(Calibration.STRAIGHT_LINE, coeff, "Gray Value");
                }
                Macro.setOptions(options);

                if (dd.windowWidth > 0.0 && imp.getBitDepth() != 24)
                {
                    double min = dd.windowCenter - dd.windowWidth / 2.0;
                    double max = dd.windowCenter + dd.windowWidth / 2.0;
                    if (!openAsFloat)
                    {
                        Calibration cal = imp.getCalibration();
                        min = cal.getRawValue(min);
                        max = cal.getRawValue(max);
                    }
                    imp.getProcessor().setMinAndMax(min, max);
                }

                if (imp.getStackSize() > 1)
                    setStack(fileName, imp.getStack());
                else
                    setProcessor(fileName, imp.getProcessor());

                setCalibration(imp.getCalibration());
                setProperty("Info", dd.getDicomInfo());
                setFileInfo(fi);
                if (string.IsNullOrEmpty(arg) && (IJ.GetInstance() != null || IJ.isMacro()))
                    Show();
            }
            else if (showErrors)
            {
                IJ.error("DICOM Reader", "Unable to decode DICOM header.");
            }
            IJ.ShowStatus("");
        }

        public string? getLastError() => lastError;

        public void open(string path)
        {
            showErrors = false;
            run(path);
        }

        public string getInfo(string path)
        {
            showErrors = false;
            gettingInfo = true;
            try
            {
                run(path);
                return info;
            }
            finally
            {
                gettingInfo = false;
            }
        }

        public static string? getTagName(string id)
        {
            id = id.Replace(",", "", StringComparison.Ordinal);
            var d = new DicomDictionary();
            Dictionary<string, string> dictionary = d.getDictionary();
            if (dictionary.TryGetValue(id, out string? name) && name != null && name.Length >= 2)
                return name.Substring(2);
            return null;
        }
    }

    internal sealed class DicomDecoder
    {
        private const int PIXEL_REPRESENTATION = 0x00280103;
        private const int TRANSFER_SYNTAX_UID = 0x00020010;
        private const int MODALITY = 0x00080060;
        private const int SLICE_THICKNESS = 0x00180050;
        private const int SLICE_SPACING = 0x00180088;
        private const int IMAGER_PIXEL_SPACING = 0x00181164;
        private const int SAMPLES_PER_PIXEL = 0x00280002;
        private const int PHOTOMETRIC_INTERPRETATION = 0x00280004;
        private const int PLANAR_CONFIGURATION = 0x00280006;
        private const int NUMBER_OF_FRAMES = 0x00280008;
        private const int ROWS = 0x00280010;
        private const int COLUMNS = 0x00280011;
        private const int PIXEL_SPACING = 0x00280030;
        private const int BITS_ALLOCATED = 0x00280100;
        private const int WINDOW_CENTER = 0x00281050;
        private const int WINDOW_WIDTH = 0x00281051;
        private const int RESCALE_INTERCEPT = 0x00281052;
        private const int RESCALE_SLOPE = 0x00281053;
        private const int RED_PALETTE = 0x00281201;
        private const int GREEN_PALETTE = 0x00281202;
        private const int BLUE_PALETTE = 0x00281203;
        private const int ACQUISITION_CONTEXT_SEQUENCE = 0x00400555;
        private const int VIEW_CODE_SEQUENCE = 0x00540220;
        private const int ICON_IMAGE_SEQUENCE = 0x00880200;
        private const int ITEM = unchecked((int)0xFFFEE000);
        private const int ITEM_DELIMINATION = unchecked((int)0xFFFEE00D);
        private const int SEQUENCE_DELIMINATION = unchecked((int)0xFFFEE0DD);
        private const int FLOAT_PIXEL_DATA = 0x7FE00008;
        private const int PIXEL_DATA = 0x7FE00010;

        private const int AE = 0x4145, AS = 0x4153, AT = 0x4154, CS = 0x4353, DA = 0x4441, DS = 0x4453, DT = 0x4454,
            FD = 0x4644, FL = 0x464C, IS = 0x4953, LO = 0x4C4F, LT = 0x4C54, PN = 0x504E, SH = 0x5348, SL = 0x534C,
            SS = 0x5353, ST = 0x5354, TM = 0x544D, UI = 0x5549, UL = 0x554C, US = 0x5553, UT = 0x5554,
            OB = 0x4F42, OW = 0x4F57, SQ = 0x5351, UN = 0x554E, QQ = 0x3F3F,
            OF = 0x4F46, OL = 0x4F4C, OD = 0x4F44, UC = 0x5543, UR = 0x5552, OV = 0x4F56, SV = 0x5356, UV = 0x5556;

        private const int ID_OFFSET = 128;
        private const string DICM = "DICM";
        private const int IMPLICIT_VR = 0x2D2D;

        private static Dictionary<string, string>? dictionary;
        private readonly string directory;
        private readonly string fileName;

        private Stream? f;
        private int location;
        private bool littleEndian = true;
        private int elementLength;
        private int vr;
        private readonly StringBuilder dicomInfo = new StringBuilder(1000);
        private bool _dicmFound;
        private bool oddLocations;
        private bool bigEndianTransferSyntax;
        private bool inSequence;
        private bool acquisitionSequence;
        private string? transferSyntaxUid;

        public InputStream? inputStream;
        public double windowCenter, windowWidth;
        public double rescaleIntercept, rescaleSlope = 1.0;
        public string? modality;
        public ImagePlus? decodedEncapsulatedImage;

        public DicomDecoder(string directory, string fileName)
        {
            this.directory = directory;
            this.fileName = fileName;
            dictionary ??= new DicomDictionary().getDictionary();
        }

        private string getString(int length)
        {
            if (length <= 0) return "";
            byte[] buf = new byte[length];
            int pos = 0;
            while (pos < length)
            {
                int count = f!.Read(buf, pos, length - pos);
                if (count <= 0) throw new EndOfStreamException("unexpected EOF");
                pos += count;
            }
            location += length;
            return Encoding.ASCII.GetString(buf).TrimEnd('\0', ' ');
        }

        private string getUNString(int length)
        {
            string s = getString(length);
            return s.Length > 60 ? s.Substring(0, 60) : s;
        }

        private int getByte()
        {
            int b = f!.ReadByte();
            if (b < 0) throw new EndOfStreamException("unexpected EOF");
            location++;
            return b;
        }

        private int getShort()
        {
            int b0 = getByte();
            int b1 = getByte();
            return littleEndian ? ((b1 << 8) | b0) : ((b0 << 8) | b1);
        }

        private int getSShort() => (short)getShort();

        private int getInt()
        {
            int b0 = getByte();
            int b1 = getByte();
            int b2 = getByte();
            int b3 = getByte();
            return littleEndian
                ? ((b3 << 24) | (b2 << 16) | (b1 << 8) | b0)
                : ((b0 << 24) | (b1 << 16) | (b2 << 8) | b3);
        }

        private long getUInt() => getInt() & 0xffffffffL;

        private double getDouble()
        {
            byte[] b = new byte[8];
            for (int i = 0; i < 8; i++) b[i] = (byte)getByte();
            if (!littleEndian) Array.Reverse(b);
            return BitConverter.ToDouble(b, 0);
        }

        private float getFloat()
        {
            byte[] b = new byte[4];
            for (int i = 0; i < 4; i++) b[i] = (byte)getByte();
            if (!littleEndian) Array.Reverse(b);
            return BitConverter.ToSingle(b, 0);
        }

        private byte[]? getLut(int length)
        {
            if ((length & 1) != 0)
            {
                _ = getString(length);
                return null;
            }
            int count = length / 2;
            byte[] lut = new byte[count];
            for (int i = 0; i < count; i++)
                lut[i] = (byte)(getShort() >> 8);
            return lut;
        }

        private int getLength()
        {
            int b0 = getByte();
            int b1 = getByte();
            int b2 = getByte();
            int b3 = getByte();
            vr = (b0 << 8) | b1;

            switch (vr)
            {
                case OB: case OW: case SQ: case UN: case UT:
                case OF: case OL: case OD: case UC: case UR:
                case OV: case SV: case UV:
                    if (b2 == 0 || b3 == 0)
                        return getInt();
                    vr = IMPLICIT_VR;
                    return littleEndian
                        ? ((b3 << 24) | (b2 << 16) | (b1 << 8) | b0)
                        : ((b0 << 24) | (b1 << 16) | (b2 << 8) | b3);
                case AE: case AS: case AT: case CS: case DA:
                case DS: case DT: case FD: case FL: case IS:
                case LO: case LT: case PN: case SH: case SL:
                case SS: case ST: case TM: case UI: case UL:
                case US: case QQ:
                    return littleEndian ? ((b3 << 8) | b2) : ((b2 << 8) | b3);
                default:
                    vr = IMPLICIT_VR;
                    return littleEndian
                        ? ((b3 << 24) | (b2 << 16) | (b1 << 8) | b0)
                        : ((b0 << 24) | (b1 << 16) | (b2 << 8) | b3);
            }
        }

        private int getNextTag()
        {
            int groupWord = getShort();
            if (groupWord == 0x0800 && bigEndianTransferSyntax)
            {
                littleEndian = false;
                groupWord = 0x0008;
            }
            int elementWord = getShort();
            int tag = (groupWord << 16) | elementWord;
            elementLength = getLength();
            if (elementLength == 13 && !oddLocations)
                elementLength = 10;
            if (elementLength == -1)
            {
                elementLength = 0;
                inSequence = true;
            }
            return tag;
        }

        public IOFileInfo getFileInfo()
        {
            var fi = new IOFileInfo
            {
                fileFormat = IOFileInfo.DICOM,
                fileName = fileName,
                directory = directory,
                width = 0,
                height = 0,
                nImages = 1,
                offset = 0,
                intelByteOrder = true,
                fileType = IOFileInfo.GRAY16_UNSIGNED
            };

            byte[]? inputBytes = null;
            if (inputStream != null)
            {
                using var msCopy = new MemoryStream();
                byte[] buf = new byte[8192];
                while (true)
                {
                    int n = inputStream.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    msCopy.Write(buf, 0, n);
                }
                inputBytes = msCopy.ToArray();
                f = new MemoryStream(inputBytes, writable: false);
            }
            else
            {
                f = File.OpenRead(Path.Combine(directory, fileName));
            }

            try
            {
                int bitsAllocated = 16;
                int samplesPerPixel = 1;
                int planarConfiguration = 0;
                string photoInterpretation = "";

                int[] headerBytes = new int[ID_OFFSET];
                for (int i = 0; i < ID_OFFSET; i++)
                    headerBytes[i] = getByte();

                if (getString(4) != DICM)
                {
                    if (!((headerBytes[0] == 8 || headerBytes[0] == 2) && headerBytes[1] == 0 && headerBytes[3] == 0))
                        throw new IOException("This is not a DICOM or ACR/NEMA file");
                    f.Seek(0, SeekOrigin.Begin);
                    location = 0;
                }
                else
                {
                    _dicmFound = true;
                }

                bool decodingTags = true;
                bool signed = false;
                while (decodingTags)
                {
                    int tag = getNextTag();
                    if ((location & 1) != 0)
                        oddLocations = true;
                    if (inSequence && !acquisitionSequence)
                    {
                        addInfo(tag, null);
                        continue;
                    }

                    switch (tag)
                    {
                        case TRANSFER_SYNTAX_UID:
                        {
                            string s = getString(elementLength);
                            transferSyntaxUid = s;
                            addInfo(tag, s);
                            if ((s.Contains("1.2.4", StringComparison.Ordinal) || s.Contains("1.2.5", StringComparison.Ordinal))
                                && !IsSupportedJpegTransferSyntax(s))
                            {
                                throw new IOException("ImageJ cannot open compressed DICOM images.\n \nTransfer Syntax UID = " + s);
                            }
                            if (s.Contains("1.2.840.10008.1.2.2", StringComparison.Ordinal))
                                bigEndianTransferSyntax = true;
                            break;
                        }
                        case MODALITY:
                            modality = getString(elementLength);
                            addInfo(tag, modality);
                            break;
                        case NUMBER_OF_FRAMES:
                        {
                            string s = getString(elementLength);
                            addInfo(tag, s);
                            double frames = s2d(s);
                            if (frames > 1.0)
                                fi.nImages = (int)frames;
                            break;
                        }
                        case SAMPLES_PER_PIXEL:
                            samplesPerPixel = getShort();
                            addInfo(tag, samplesPerPixel.ToString(CultureInfo.InvariantCulture));
                            break;
                        case PHOTOMETRIC_INTERPRETATION:
                            photoInterpretation = getString(elementLength);
                            addInfo(tag, photoInterpretation);
                            break;
                        case PLANAR_CONFIGURATION:
                            planarConfiguration = getShort();
                            addInfo(tag, planarConfiguration.ToString(CultureInfo.InvariantCulture));
                            break;
                        case ROWS:
                            fi.height = getShort();
                            addInfo(tag, fi.height.ToString(CultureInfo.InvariantCulture));
                            break;
                        case COLUMNS:
                            fi.width = getShort();
                            addInfo(tag, fi.width.ToString(CultureInfo.InvariantCulture));
                            break;
                        case IMAGER_PIXEL_SPACING:
                        case PIXEL_SPACING:
                        {
                            string scale = getString(elementLength);
                            getSpatialScale(fi, scale);
                            addInfo(tag, scale);
                            break;
                        }
                        case SLICE_THICKNESS:
                        case SLICE_SPACING:
                        {
                            string spacing = getString(elementLength);
                            fi.pixelDepth = s2d(spacing);
                            addInfo(tag, spacing);
                            break;
                        }
                        case BITS_ALLOCATED:
                            bitsAllocated = getShort();
                            if (bitsAllocated == 8) fi.fileType = IOFileInfo.GRAY8;
                            else if (bitsAllocated == 32) fi.fileType = IOFileInfo.GRAY32_UNSIGNED;
                            addInfo(tag, bitsAllocated.ToString(CultureInfo.InvariantCulture));
                            break;
                        case PIXEL_REPRESENTATION:
                        {
                            int rep = getShort();
                            if (rep == 1)
                            {
                                fi.fileType = IOFileInfo.GRAY16_SIGNED;
                                signed = true;
                            }
                            addInfo(tag, rep.ToString(CultureInfo.InvariantCulture));
                            break;
                        }
                        case WINDOW_CENTER:
                        {
                            string center = getString(elementLength);
                            int idx = center.IndexOf('\\');
                            if (idx != -1) center = center.Substring(idx + 1);
                            windowCenter = s2d(center);
                            addInfo(tag, center);
                            break;
                        }
                        case WINDOW_WIDTH:
                        {
                            string w = getString(elementLength);
                            int idx = w.IndexOf('\\');
                            if (idx != -1) w = w.Substring(idx + 1);
                            windowWidth = s2d(w);
                            addInfo(tag, w);
                            break;
                        }
                        case RESCALE_INTERCEPT:
                        {
                            string intercept = getString(elementLength);
                            rescaleIntercept = s2d(intercept);
                            addInfo(tag, intercept);
                            break;
                        }
                        case RESCALE_SLOPE:
                        {
                            string slope = getString(elementLength);
                            rescaleSlope = s2d(slope);
                            if (rescaleSlope == 0.0) rescaleSlope = 1.0;
                            addInfo(tag, slope);
                            break;
                        }
                        case RED_PALETTE:
                            fi.reds = getLut(elementLength);
                            addInfo(tag, (elementLength / 2).ToString(CultureInfo.InvariantCulture));
                            break;
                        case GREEN_PALETTE:
                            fi.greens = getLut(elementLength);
                            addInfo(tag, (elementLength / 2).ToString(CultureInfo.InvariantCulture));
                            break;
                        case BLUE_PALETTE:
                            fi.blues = getLut(elementLength);
                            addInfo(tag, (elementLength / 2).ToString(CultureInfo.InvariantCulture));
                            break;
                        case FLOAT_PIXEL_DATA:
                            fi.fileType = IOFileInfo.GRAY32_FLOAT;
                            goto case PIXEL_DATA;
                        case PIXEL_DATA:
                            if (elementLength != 0)
                            {
                                fi.offset = location;
                                addInfo(tag, location.ToString(CultureInfo.InvariantCulture));
                                decodingTags = false;
                            }
                            else if (IsSupportedJpegTransferSyntax(transferSyntaxUid))
                            {
                                fi.offset = location;
                                decodedEncapsulatedImage = DecodeEncapsulatedJpegFrames(fi, samplesPerPixel);
                                decodingTags = false;
                            }
                            else
                            {
                                addInfo(tag, null);
                            }
                            break;
                        case 0x7F880010:
                            if (elementLength != 0)
                            {
                                fi.offset = location + 4;
                                decodingTags = false;
                            }
                            break;
                        default:
                            addInfo(tag, null);
                            break;
                    }
                }

                if (fi.fileType == IOFileInfo.GRAY8 &&
                    fi.reds != null && fi.greens != null && fi.blues != null &&
                    fi.reds.Length == fi.greens.Length && fi.reds.Length == fi.blues.Length)
                {
                    fi.fileType = IOFileInfo.COLOR8;
                    fi.lutSize = fi.reds.Length;
                }

                if (fi.fileType == IOFileInfo.GRAY32_UNSIGNED && signed)
                    fi.fileType = IOFileInfo.GRAY32_INT;

                if (samplesPerPixel == 3 && photoInterpretation.StartsWith("RGB", StringComparison.Ordinal))
                {
                    fi.fileType = planarConfiguration == 1 ? IOFileInfo.RGB_PLANAR : IOFileInfo.RGB;
                }
                else if (photoInterpretation.EndsWith("1", StringComparison.Ordinal))
                {
                    fi.whiteIsZero = true;
                }

                if (!littleEndian)
                    fi.intelByteOrder = false;

                if (inputBytes != null && decodedEncapsulatedImage == null)
                    fi.inputStream = new MemoryInputStream(inputBytes);

                return fi;
            }
            finally
            {
                f?.Dispose();
                f = null;
            }
        }

        private static bool IsSupportedJpegTransferSyntax(string? uid)
        {
            if (string.IsNullOrEmpty(uid))
                return false;
            return uid.StartsWith("1.2.840.10008.1.2.4.50", StringComparison.Ordinal) ||
                   uid.StartsWith("1.2.840.10008.1.2.4.51", StringComparison.Ordinal) ||
                   uid.StartsWith("1.2.840.10008.1.2.4.57", StringComparison.Ordinal) ||
                   uid.StartsWith("1.2.840.10008.1.2.4.70", StringComparison.Ordinal);
        }

        private ImagePlus? DecodeEncapsulatedJpegFrames(IOFileInfo fi, int samplesPerPixel)
        {
            var stack = new ImageStack(Math.Max(1, fi.width), Math.Max(1, fi.height));
            bool firstItemSkipped = false;
            while (f!.Position + 8 <= f.Length)
            {
                int g = getShort();
                int e = getShort();
                int tag = (g << 16) | e;
                int len = getInt();
                if (tag == SEQUENCE_DELIMINATION)
                    break;
                if (tag != ITEM)
                {
                    if (len > 0) skipBytes(len);
                    continue;
                }
                if (!firstItemSkipped)
                {
                    firstItemSkipped = true;
                    if (len > 0) skipBytes(len);
                    continue;
                }
                if (len <= 0)
                    continue;
                byte[] payload = new byte[len];
                int read = 0;
                while (read < len)
                {
                    int n = f.Read(payload, read, len - read);
                    if (n <= 0) break;
                    read += n;
                }
                location += read;
                using var ms = new MemoryStream(payload, 0, read, writable: false);
                using var bmp = new Bitmap(ms);
                ImageProcessor ip = samplesPerPixel == 1
                    ? new ByteProcessor(bmp)
                    : new ColorProcessor(bmp);
                if (stack.getWidth() != ip.getWidth() || stack.getHeight() != ip.getHeight())
                {
                    fi.width = ip.getWidth();
                    fi.height = ip.getHeight();
                    if (stack.getSize() == 0)
                        stack = new ImageStack(fi.width, fi.height);
                }
                stack.addSlice(null, ip);
            }

            if (stack.getSize() == 0)
                throw new IOException("ImageJ cannot open compressed DICOM images.\n \nTransfer Syntax UID = " + (transferSyntaxUid ?? "unknown"));
            if (stack.getSize() == 1)
                return new ImagePlus(fileName, stack.getProcessor(1));
            return new ImagePlus(fileName, stack);
        }

        private void skipBytes(int count)
        {
            if (count <= 0) return;
            f!.Seek(Math.Min(f.Length, f.Position + count), SeekOrigin.Begin);
            location += count;
        }

        public string getDicomInfo()
        {
            var sb = new StringBuilder(dicomInfo.Length);
            for (int i = 0; i < dicomInfo.Length; i++)
            {
                char ch = dicomInfo[i];
                sb.Append(ch < ' ' && ch != '\n' ? ' ' : ch);
            }
            return sb.ToString();
        }

        private void addInfo(int tag, string? value)
        {
            string? tagInfo = getHeaderInfo(tag, value);
            if (inSequence && tagInfo != null && vr != SQ)
                tagInfo = ">" + tagInfo;
            if (tagInfo != null && tag != ITEM)
                dicomInfo.Append(tag2hex(tag)).Append(tagInfo).Append('\n');
        }

        private string? getHeaderInfo(int tag, string? value)
        {
            if (tag == ITEM_DELIMINATION || tag == SEQUENCE_DELIMINATION)
            {
                inSequence = false;
                return null;
            }
            string key = i2hex(tag);
            string? id = dictionary != null && dictionary.TryGetValue(key, out string? found) ? found : null;
            if (id != null)
            {
                if (vr == IMPLICIT_VR)
                    vr = (id[0] << 8) + id[1];
                id = id.Substring(2);
            }
            if (tag == ITEM)
                return id != null ? id + ":" : null;
            if (value != null)
                return id + ": " + value;

            switch (vr)
            {
                case FD:
                    if (elementLength == 8) value = getDouble().ToString(CultureInfo.InvariantCulture);
                    else skipBytes(elementLength);
                    break;
                case FL:
                    if (elementLength == 4) value = getFloat().ToString(CultureInfo.InvariantCulture);
                    else skipBytes(elementLength);
                    break;
                case AE: case AS: case AT: case CS: case DA:
                case DS: case DT: case IS: case LO: case LT:
                case PN: case SH: case ST: case TM: case UI:
                    value = getString(elementLength);
                    break;
                case UN:
                    value = getUNString(elementLength);
                    break;
                case US:
                    value = ReadMultiNumeric(elementLength / 2, () => getShort().ToString(CultureInfo.InvariantCulture));
                    break;
                case SS:
                    value = ReadMultiNumeric(elementLength / 2, () => getSShort().ToString(CultureInfo.InvariantCulture));
                    break;
                case UL:
                    value = ReadMultiNumeric(elementLength / 4, () => getUInt().ToString(CultureInfo.InvariantCulture));
                    break;
                case SL:
                    value = ReadMultiNumeric(elementLength / 4, () => getInt().ToString(CultureInfo.InvariantCulture));
                    break;
                case IMPLICIT_VR:
                    value = getString(elementLength);
                    if (elementLength > 44) value = null;
                    break;
                case SQ:
                    value = "";
                    if (tag == ACQUISITION_CONTEXT_SEQUENCE) acquisitionSequence = true;
                    if (tag == VIEW_CODE_SEQUENCE) acquisitionSequence = false;
                    bool privateTag = ((tag >> 16) & 1) != 0;
                    if (tag != ICON_IMAGE_SEQUENCE && !privateTag)
                        break;
                    skipBytes(elementLength);
                    break;
                default:
                    skipBytes(elementLength);
                    value = "";
                    break;
            }

            if (value != null && id == null && value.Length > 0)
                return "---: " + value;
            if (id == null)
                return null;
            return id + ": " + value;
        }

        private string ReadMultiNumeric(int count, Func<string> readOne)
        {
            if (count <= 0) return "";
            if (count == 1) return readOne();
            var sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(readOne());
            }
            return sb.ToString();
        }

        private static string i2hex(int i) => ((uint)i).ToString("X8", CultureInfo.InvariantCulture);

        private static string tag2hex(int tag)
        {
            uint u = (uint)tag;
            return $"{(u >> 16):X4},{(u & 0xFFFF):X4} ";
        }

        private static double s2d(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0.0;
            if (s.StartsWith("\\", StringComparison.Ordinal)) s = s.Substring(1);
            return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0.0;
        }

        private static void getSpatialScale(IOFileInfo fi, string scale)
        {
            double xscale = 0, yscale = 0;
            int idx = scale.IndexOf('\\');
            if (idx > 0)
            {
                yscale = s2d(scale.Substring(0, idx));
                xscale = s2d(scale.Substring(idx + 1));
            }
            if (xscale != 0.0 && yscale != 0.0)
            {
                fi.pixelWidth = xscale;
                fi.pixelHeight = yscale;
                fi.unit = "mm";
            }
        }

        public bool dicmFound() => _dicmFound;

        private sealed class MemoryInputStream : InputStream
        {
            private readonly MemoryStream ms;

            public MemoryInputStream(byte[] data)
            {
                ms = new MemoryStream(data, writable: false);
            }

            public long skip(long skipCount)
            {
                long prev = ms.Position;
                long next = ms.Seek(skipCount, SeekOrigin.Current);
                return next - prev;
            }

            public int Read(byte[] bytes, int off, int len)
            {
                int n = ms.Read(bytes, off, len);
                return n == 0 ? -1 : n;
            }

            public void Close() => ms.Dispose();
        }
    }
}
