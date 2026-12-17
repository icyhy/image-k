using System;
using System.IO;
using ImageK.IO;
using ImageK.Java;
using ImageK.Process;
using ImageK.Util;
using FileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** This plugin reads BMP files. */
    public class BMP_Reader : ImagePlus, PlugIn
    {
        public void run(string arg)
        {
            string directory;
            string name;
            if (string.IsNullOrEmpty(arg))
            {
                OpenDialog od = new OpenDialog("Open BMP...", arg);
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

            BMPDecoder bmp = new BMPDecoder();
            try
            {
                using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read);
                bmp.read(fs);
            }
            catch (Exception e)
            {
                string msg = string.IsNullOrEmpty(e.Message) ? "" + e : e.Message;
                if (msg.Equals("Compression not supported"))
                {
                    ImagePlus imp = Opener.openUsingImageIO(path);
                    if (imp != null)
                    {
                        setProcessor(name, imp.getProcessor());
                        if (string.IsNullOrEmpty(arg))
                            Show();
                    }
                }
                else
                    IJ.error("BMP Reader", msg);
                return;
            }

            ImageProcessor ip = bmp.makeProcessor();
            FileInfo fi = new FileInfo();
            fi.fileFormat = FileInfo.BMP;
            fi.fileName = name;
            fi.directory = directory;
            setProcessor(name, ip);
            setFileInfo(fi);
            if (bmp.topDown)
                getProcessor().flipVertical();
            if (string.IsNullOrEmpty(arg))
                Show();
        }
    }

    internal class BMPDecoder
    {
        Stream input;
        long curPos = 0;

        int bitmapOffset;
        public int width;
        public int height;
        short bitsPerPixel;
        int compression;
        int actualSizeOfBitmap;
        int scanLineSize;
        int actualColorsUsed;

        byte[] r, g, b;
        int noOfEntries;

        byte[] byteData;
        int[] intData;
        public bool topDown;

        private int readInt()
        {
            int b1 = input.ReadByte();
            int b2 = input.ReadByte();
            int b3 = input.ReadByte();
            int b4 = input.ReadByte();
            curPos += 4;
            return (b4 << 24) + (b3 << 16) + (b2 << 8) + b1;
        }

        private short readShort()
        {
            int b1 = input.ReadByte();
            int b2 = input.ReadByte();
            curPos += 2;
            return (short)((b2 << 8) + b1);
        }

        void getFileHeader()
        {
            short fileType = readShort();
            if (fileType != 0x4d42)
                throw new IOException("Not a BMP file");
            readInt(); // fileSize
            readShort(); // reserved1
            readShort(); // reserved2
            bitmapOffset = readInt();
        }

        void getBitmapHeader()
        {
            readInt(); // size
            width = readInt();
            height = readInt();
            readShort(); // planes
            bitsPerPixel = readShort();
            compression = readInt();
            readInt(); // sizeOfBitmap
            readInt(); // horzResolution
            readInt(); // vertResolution
            int colorsUsed = readInt();
            readInt(); // colorsImportant
            if (bitsPerPixel == 24)
                colorsUsed = 0;

            topDown = height < 0;
            if (topDown) height = -height;

            scanLineSize = ((width * bitsPerPixel + 31) / 32) * 4;
            actualSizeOfBitmap = scanLineSize * height;

            if (colorsUsed != 0)
                actualColorsUsed = colorsUsed;
            else if (bitsPerPixel < 16)
                actualColorsUsed = 1 << bitsPerPixel;
            else
                actualColorsUsed = 0;
        }

        void getPalette()
        {
            noOfEntries = actualColorsUsed;
            if (noOfEntries > 0)
            {
                r = new byte[256];
                g = new byte[256];
                b = new byte[256];
                int count = Math.Min(noOfEntries, 256);
                for (int i = 0; i < noOfEntries; i++)
                {
                    int bv = input.ReadByte();
                    int gv = input.ReadByte();
                    int rv = input.ReadByte();
                    input.ReadByte();
                    if (i < count)
                    {
                        b[i] = (byte)bv;
                        g[i] = (byte)gv;
                        r[i] = (byte)rv;
                    }
                    curPos += 4;
                }
            }
        }

        void unpack(byte[] rawData, int rawOffset, int bpp, byte[] byteData, int byteOffset, int w)
        {
            int j = byteOffset;
            int k = rawOffset;
            byte mask;
            int pixPerByte;

            switch (bpp)
            {
                case 1: mask = 0x01; pixPerByte = 8; break;
                case 4: mask = 0x0f; pixPerByte = 2; break;
                case 8: mask = 0xff; pixPerByte = 1; break;
                default:
                    throw new IOException("Unsupported bits-per-pixel value: " + bpp);
            }

            for (int i = 0; ;)
            {
                int shift = 8 - bpp;
                for (int ii = 0; ii < pixPerByte; ii++)
                {
                    int br = rawData[k] >> shift;
                    byteData[j++] = (byte)(br & mask);
                    i++;
                    if (i == w) return;
                    shift -= bpp;
                }
                k++;
            }
        }

        void unpack24(byte[] rawData, int rawOffset, int[] intData, int intOffset, int w)
        {
            int j = intOffset;
            int k = rawOffset;
            for (int i = 0; i < w; i++)
            {
                int b0 = rawData[k++] & 0xff;
                int b1 = (rawData[k++] & 0xff) << 8;
                int b2 = (rawData[k++] & 0xff) << 16;
                intData[j++] = unchecked((int)0xff000000) | b0 | b1 | b2;
            }
        }

        void unpack32(byte[] rawData, int rawOffset, int[] intData, int intOffset, int w)
        {
            int j = intOffset;
            int k = rawOffset;
            for (int i = 0; i < w; i++)
            {
                int b0 = rawData[k++] & 0xff;
                int b1 = (rawData[k++] & 0xff) << 8;
                int b2 = (rawData[k++] & 0xff) << 16;
                k++; // ignore alpha
                intData[j++] = unchecked((int)0xff000000) | b0 | b1 | b2;
            }
        }

        void getPixelData()
        {
            long skip = bitmapOffset - curPos;
            while (skip > 0)
            {
                input.ReadByte();
                curPos++;
                skip--;
            }

            int len = scanLineSize;
            if (bitsPerPixel > 8)
                intData = new int[width * height];
            else
                byteData = new byte[width * height];
            byte[] rawData = new byte[actualSizeOfBitmap];
            int rawOffset = 0;
            int offset = (height - 1) * width;
            for (int i = height - 1; i >= 0; i--)
            {
                int totalRead = 0;
                while (totalRead < len)
                {
                    int n = input.Read(rawData, rawOffset + totalRead, len - totalRead);
                    if (n <= 0) throw new IOException("Scan line ended prematurely after " + totalRead + " bytes");
                    totalRead += n;
                }
                if (bitsPerPixel == 24)
                    unpack24(rawData, rawOffset, intData, offset, width);
                else if (bitsPerPixel == 32)
                    unpack32(rawData, rawOffset, intData, offset, width);
                else
                    unpack(rawData, rawOffset, bitsPerPixel, byteData, offset, width);
                rawOffset += len;
                offset -= width;
            }
        }

        public void read(Stream input)
        {
            this.input = input;
            getFileHeader();
            getBitmapHeader();
            if (compression != 0)
                throw new IOException("Compression not supported");
            getPalette();
            getPixelData();
        }

        public ImageProcessor makeProcessor()
        {
            if (bitsPerPixel > 8)
                return new ColorProcessor(width, height, intData);
            ColorModel cm = noOfEntries > 0
                ? new IndexColorModel(8, Math.Min(noOfEntries, 256), r, g, b)
                : LookUpTable.createGrayscaleColorModel(false);
            return new ByteProcessor(width, height, byteData, cm);
        }
    }
}
