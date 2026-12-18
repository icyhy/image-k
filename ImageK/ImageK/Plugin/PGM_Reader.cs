using System;
using System.IO;
using System.Text;
using ImageK.IO;
using ImageK.Process;
using ImageK.Util;
using FileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** This plugin opens PBM/PGM/PPM (P1-P6) format images. */
    public class PGM_Reader : ImagePlus, PlugIn
    {
        private new int width, height;
        private bool rawBits;
        private bool sixteenBits;
        private bool isColor;
        private bool isBlackWhite;
        private int maxValue;

        public void run(string arg)
        {
            string directory;
            string name;
            if (string.IsNullOrEmpty(arg))
            {
                OpenDialog od = new OpenDialog("PBM/PGM/PPM Reader...", arg);
                directory = od.GetDirectory();
                name = od.GetFileName();
                if (name == null)
                    return;
            }
            else
            {
                directory = PathUtil.GetDir(arg);
                name = PathUtil.GetName(arg);
            }
            string path = Path.Combine(directory ?? "", name);

            IJ.ShowStatus("Opening: " + path);
            ImageStack stack;
            try
            {
                stack = openFile(path);
            }
            catch (IOException e)
            {
                string msg = string.IsNullOrEmpty(e.Message) ? "" + e : e.Message;
                IJ.error("PBM/PGM/PPM Reader", msg);
                return;
            }
            setStack(name, stack);
            FileInfo fi = new FileInfo();
            fi.fileFormat = FileInfo.PGM;
            fi.directory = directory;
            fi.fileName = name;
            setFileInfo(fi);
            if (string.IsNullOrEmpty(arg)) Show();
        }

        public ImageStack openFile(string path)
        {
            using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read);
            using BufferedStream s = new BufferedStream(fs, 32768);
            openHeader(s);

            if (!isColor && sixteenBits)
            {
                ImageProcessor ip = rawBits ? open16bitRawImage(s, width, height) : open16bitAsciiImage(s, width, height);
                ImageStack stack16 = new ImageStack(width, height);
                stack16.addSlice("", ip);
                return stack16;
            }

            if (!isColor)
            {
                byte[] pixels = new byte[width * height];
                ImageProcessor ip = new ByteProcessor(width, height, pixels, null);
                if (rawBits)
                {
                    int rawBytes = isBlackWhite ? ((width + 7) / 8) * height : width * height;
                    byte[] raw = isBlackWhite ? new byte[rawBytes] : pixels;
                    openRawImage(s, rawBytes, raw);
                    if (isBlackWhite)
                    {
                        int rowBytes = (width + 7) / 8;
                        for (int y = 0; y < height; y++)
                        {
                            for (int x = 0; x < width; x++)
                            {
                                int b = raw[y * rowBytes + (x >> 3)];
                                int bit = 7 - (x & 7);
                                pixels[y * width + x] = (byte)(((b >> bit) & 1) == 0 ? 255 : 0);
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < pixels.Length; i++)
                            pixels[i] = (byte)(255 * pixels[i] / maxValue);
                    }
                }
                else
                {
                    openAsciiImage(s, width * height, pixels);
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (isBlackWhite)
                            pixels[i] = (byte)(pixels[i] == 0 ? 255 : 0);
                        else
                            pixels[i] = (byte)(255 * pixels[i] / maxValue);
                    }
                }
                ImageStack stack8 = new ImageStack(width, height);
                stack8.addSlice("", ip);
                return stack8;
            }

            if (!sixteenBits)
            {
                int[] pixels = new int[width * height];
                byte[] bytePixels = new byte[3 * width * height];
                ImageProcessor ip = new ColorProcessor(width, height, pixels);
                if (rawBits)
                    openRawImage(s, 3 * width * height, bytePixels);
                else
                    openAsciiImage(s, 3 * width * height, bytePixels);
                for (int i = 0; i < width * height; i++)
                {
                    int r = (bytePixels[i * 3] * 255 / maxValue) << 16;
                    int g = (bytePixels[i * 3 + 1] * 255 / maxValue) << 8;
                    int b = bytePixels[i * 3 + 2] * 255 / maxValue;
                    pixels[i] = unchecked((int)0xFF000000) | r | g | b;
                }
                ImageStack stackRgb = new ImageStack(width, height);
                stackRgb.addSlice("", ip);
                return stackRgb;
            }

            short[] red = new short[width * height];
            short[] green = new short[width * height];
            short[] blue = new short[width * height];
            if (rawBits)
            {
                byte[] bytePixels = new byte[6 * width * height];
                openRawImage(s, 6 * width * height, bytePixels);
                for (int i = 0; i < width * height; i++)
                {
                    red[i] = (short)((bytePixels[i * 6] << 8) | bytePixels[i * 6 + 1]);
                    green[i] = (short)((bytePixels[i * 6 + 2] << 8) | bytePixels[i * 6 + 3]);
                    blue[i] = (short)((bytePixels[i * 6 + 4] << 8) | bytePixels[i * 6 + 5]);
                }
            }
            else
            {
                ImageProcessor ip = open16bitAsciiImage(s, 3 * width, height);
                short[] pixels = (short[])ip.getPixels();
                for (int i = 0; i < width * height; i++)
                {
                    red[i] = pixels[i * 3];
                    green[i] = pixels[i * 3 + 1];
                    blue[i] = pixels[i * 3 + 2];
                }
            }
            ImageStack stack48 = new ImageStack(width, height);
            stack48.addSlice("red", new ShortProcessor(width, height, red, null));
            stack48.addSlice("green", new ShortProcessor(width, height, green, null));
            stack48.addSlice("blue", new ShortProcessor(width, height, blue, null));
            return stack48;
        }

        private void openHeader(Stream s)
        {
            string magicNumber = nextToken(s);
            if ("P1".Equals(magicNumber)) { rawBits = false; isColor = false; isBlackWhite = true; }
            else if ("P4".Equals(magicNumber)) { rawBits = true; isColor = false; isBlackWhite = true; }
            else if ("P2".Equals(magicNumber)) { rawBits = false; isColor = false; isBlackWhite = false; }
            else if ("P5".Equals(magicNumber)) { rawBits = true; isColor = false; isBlackWhite = false; }
            else if ("P3".Equals(magicNumber)) { rawBits = false; isColor = true; isBlackWhite = false; }
            else if ("P6".Equals(magicNumber)) { rawBits = true; isColor = true; isBlackWhite = false; }
            else
                throw new IOException("PxM files must start with \"P1\"..\"P6\"");

            width = nextInt(s);
            height = nextInt(s);
            if (width <= 0 || height <= 0)
                throw new IOException("Error opening PxM header.");
            if (!isBlackWhite)
            {
                maxValue = nextInt(s);
                if (maxValue <= 0)
                    throw new IOException("Error opening PxM header.");
                sixteenBits = maxValue > 255;
            }
            else
            {
                maxValue = 255;
                sixteenBits = false;
            }
            if (sixteenBits && maxValue > 65535)
                throw new IOException("The maximum gray value is larger than 65535.");
        }

        private static string nextToken(Stream s)
        {
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0)
                    return sb.Length > 0 ? sb.ToString() : null;
                if (b == '#')
                {
                    while (b >= 0 && b != '\n')
                        b = s.ReadByte();
                    continue;
                }
                if (b <= ' ')
                {
                    if (sb.Length > 0)
                        return sb.ToString();
                    continue;
                }
                sb.Append((char)b);
            }
        }

        private static int nextInt(Stream s)
        {
            string tok = nextToken(s);
            return tok != null && int.TryParse(tok, out int val) ? val : -1;
        }

        private static void openAsciiImage(Stream s, int size, byte[] pixels)
        {
            for (int i = 0; i < size; i++)
            {
                int v = nextInt(s);
                if (v < 0) break;
                pixels[i] = (byte)(v & 255);
            }
        }

        private static void openRawImage(Stream s, int size, byte[] pixels)
        {
            int count = 0;
            while (count < size)
            {
                int r = s.Read(pixels, count, size - count);
                if (r <= 0) break;
                count += r;
            }
        }

        private static ImageProcessor open16bitRawImage(Stream s, int width, int height)
        {
            int size = width * height * 2;
            byte[] bytes = new byte[size];
            openRawImage(s, size, bytes);
            short[] pixels = new short[size / 2];
            for (int i = 0, j = 0; i < size / 2; i++, j += 2)
                pixels[i] = (short)((bytes[j] << 8) | bytes[j + 1]);
            return new ShortProcessor(width, height, pixels, null);
        }

        private static ImageProcessor open16bitAsciiImage(Stream s, int width, int height)
        {
            int size = width * height;
            short[] pixels = new short[size];
            for (int i = 0; i < size; i++)
            {
                int v = nextInt(s);
                if (v < 0) break;
                pixels[i] = (short)(v & 65535);
            }
            return new ShortProcessor(width, height, pixels, null);
        }
    }
}
