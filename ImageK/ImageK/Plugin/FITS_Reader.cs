using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** Opens and displays FITS images (8, 16, 32-bit int/float, 64-bit float, stacks, and .gz). */
    public class FITS_Reader : ImagePlus, PlugIn
    {
        private static bool flipImages = true;

        public static void flipImagesOption(bool flip) => flipImages = flip;
        public static void flipImagesSetting(bool flip) => flipImages = flip;
        public static void setFlipImages(bool flip) => flipImages = flip;

        public void run(string arg)
        {
            var od = new OpenDialog("Open FITS...", arg);
            string directory = od.getDirectory() ?? "";
            string? fileName = od.getFileName();
            if (fileName == null)
                return;

            IJ.ShowStatus("Opening: " + Path.Combine(directory, fileName));
            var fd = new FitsDecoder(directory, fileName);
            IOFileInfo? fi = null;
            try
            {
                fi = fd.getInfo();
            }
            catch
            {
            }

            if (fi != null && fi.width > 0 && fi.height > 0 && fi.offset > 0)
            {
                var fo = new FileOpener(fi);
                ImagePlus? imp = fo.openImage();
                if (imp == null)
                {
                    IJ.error("This does not appear to be a FITS file.");
                    IJ.ShowStatus("");
                    return;
                }

                if (flipImages)
                {
                    if (fi.nImages <= 1)
                    {
                        imp.getProcessor().flipVertical();
                    }
                    else
                    {
                        ImageStack st = imp.getStack();
                        for (int i = 1; i <= st.getSize(); i++)
                            st.getProcessor(i).flipVertical();
                    }
                }

                if (imp.getStackSize() > 1)
                    setStack(fileName, imp.getStack());
                else
                    setProcessor(fileName, imp.getProcessor());

                Calibration cal = imp.getCalibration();
                if (fi.fileType == IOFileInfo.GRAY16_SIGNED && fd.bscale == 1.0 && fd.bzero == 32768.0)
                    cal.setFunction(Calibration.NONE, null, "Gray Value");
                setCalibration(cal);
                setProperty("Info", fd.getHeaderInfo());
                setFileInfo(fi);

                if (string.IsNullOrEmpty(arg) && IJ.GetInstance() != null)
                    Show();
            }
            else
            {
                IJ.error("This does not appear to be a FITS file.");
            }
            IJ.ShowStatus("");
        }

        internal sealed class FitsDecoder
        {
            private readonly string directory;
            private readonly string fileName;
            private readonly StringBuilder info = new StringBuilder(512);
            public double bscale = 1.0;
            public double bzero;

            public FitsDecoder(string directory, string fileName)
            {
                this.directory = directory;
                this.fileName = fileName;
            }

            public IOFileInfo? getInfo()
            {
                var fi = new IOFileInfo
                {
                    fileFormat = IOFileInfo.FITS,
                    fileName = fileName,
                    directory = directory,
                    width = 0,
                    height = 0,
                    nImages = 1,
                    offset = 0,
                    intelByteOrder = false
                };

                string fullPath = Path.Combine(directory, fileName);
                using Stream fileStream = File.OpenRead(fullPath);
                bool isGz = fileName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);
                using Stream stream = isGz
                    ? new GZipStream(fileStream, CompressionMode.Decompress)
                    : fileStream;

                string line = ReadCard(stream);
                info.Append(line).Append('\n');
                if (!line.StartsWith("SIMPLE", StringComparison.Ordinal))
                    return null;

                int count = 1;
                while (true)
                {
                    count++;
                    line = ReadCard(stream);
                    info.Append(line).Append('\n');

                    int eqIndex = line.IndexOf('=');
                    string key;
                    string value;
                    if (eqIndex >= 0)
                    {
                        int slashIdx = line.IndexOf('/', eqIndex);
                        int endIdx = slashIdx < 0 ? line.Length : slashIdx;
                        key = line.Substring(0, eqIndex).Trim();
                        value = line.Substring(eqIndex + 1, endIdx - eqIndex - 1).Trim().Trim('\'').Trim();
                    }
                    else
                    {
                        key = line.Trim();
                        value = "";
                    }

                    if (key == "END")
                        break;

                    if (key == "BITPIX")
                    {
                        int bitsPerPixel = int.Parse(value, CultureInfo.InvariantCulture);
                        switch (bitsPerPixel)
                        {
                            case 8: fi.fileType = IOFileInfo.GRAY8; break;
                            case 16: fi.fileType = IOFileInfo.GRAY16_SIGNED; break;
                            case 32: fi.fileType = IOFileInfo.GRAY32_INT; break;
                            case -32: fi.fileType = IOFileInfo.GRAY32_FLOAT; break;
                            case -64: fi.fileType = IOFileInfo.GRAY64_FLOAT; break;
                            default:
                                IJ.error("BITPIX must be 8, 16, 32, -32 (float) or -64 (double).");
                                return null;
                        }
                    }
                    else if (key == "NAXIS1")
                        fi.width = int.Parse(value, CultureInfo.InvariantCulture);
                    else if (key == "NAXIS2")
                        fi.height = int.Parse(value, CultureInfo.InvariantCulture);
                    else if (key == "NAXIS3")
                        fi.nImages = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture));
                    else if (key == "BSCALE")
                        bscale = ParseDouble(value);
                    else if (key == "BZERO")
                        bzero = ParseDouble(value);
                    else if (key == "CDELT1")
                        fi.pixelWidth = ParseDouble(value);
                    else if (key == "CDELT2")
                        fi.pixelHeight = ParseDouble(value);
                    else if (key == "CDELT3")
                        fi.pixelDepth = ParseDouble(value);
                    else if (key == "CTYPE1")
                        fi.unit = value;

                    if (count > 360 && fi.width == 0)
                        return null;
                }

                if (fi.pixelWidth == 1.0 && fi.pixelDepth == 1.0)
                    fi.unit = "pixel";

                fi.offset = 2880 + 2880 * (((count * 80) - 1) / 2880);
                return fi;
            }

            private static string ReadCard(Stream stream)
            {
                byte[] buf = new byte[80];
                int read = 0;
                while (read < 80)
                {
                    int n = stream.Read(buf, read, 80 - read);
                    if (n <= 0)
                        throw new EndOfStreamException("Unexpected EOF in FITS header");
                    read += n;
                }
                return Encoding.ASCII.GetString(buf);
            }

            private static double ParseDouble(string s) =>
                double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

            public string getHeaderInfo() => info.ToString();
        }
    }
}
