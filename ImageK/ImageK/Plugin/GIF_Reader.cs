using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using ImageK.IO;
using ImageK.Process;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** This plugin opens GIFs and Animated GIFs. */
    public class GIF_Reader : ImagePlus, PlugIn
    {
        private int frameCount;
        private int loopCount = 1;

        public void run(string arg)
        {
            var od = new OpenDialog("Open GIF...", arg);
            string? name = od.getFileName();
            if (name == null)
                return;
            string dir = od.getDirectory() ?? "";
            string fullPath = Path.Combine(dir, name);

            var d = new GifDecoder();
            int status = d.read(fullPath);
            int n = d.getFrameCount();
            frameCount = n;
            loopCount = d.getLoopCount();
            if (n <= 0 || status == GifDecoder.STATUS_OPEN_ERROR)
                return;

            if (n == 1)
            {
                ImageProcessor? ip = d.getFrame(0);
                if (ip == null)
                    return;
                setProcessor(name, ip);
                if (getType() == COLOR_RGB)
                    Opener.convertGrayJpegTo8Bits(this);
            }
            else
            {
                ImageStack? stack = null;
                int firstDelayMs = 0;
                for (int i = 0; i < n; i++)
                {
                    ImageProcessor? frame = d.getFrame(i);
                    if (frame == null) continue;
                    stack ??= new ImageStack(frame.getWidth(), frame.getHeight());
                    int delayMs = d.getDelay(i);
                    if (i == 0 && delayMs > 0)
                        firstDelayMs = delayMs;
                    stack.addSlice(null, frame);
                }
                if (stack == null || stack.getSize() == 0)
                    return;
                setStack(name, stack);
                if (firstDelayMs > 0)
                    getCalibration().fps = 1000.0 / firstDelayMs;
                if (getType() == COLOR_RGB)
                    Opener.convertGrayJpegTo8Bits(this);
            }

            var fi = new IOFileInfo
            {
                fileFormat = IOFileInfo.GIF_OR_JPG,
                fileName = name,
                directory = dir
            };
            setFileInfo(fi);

            if (string.IsNullOrEmpty(arg) && IJ.GetInstance() != null)
                Show();
        }

        public int getFrameCount() => frameCount;
        public int getLoopCount() => loopCount;
    }

    internal sealed class GifFrame
    {
        public GifFrame(ImageProcessor im, int del)
        {
            Image = im;
            Delay = del;
        }

        public ImageProcessor Image { get; }
        public int Delay { get; }
    }

    /** Managed GIF87a/GIF89a multi-frame LZW decoder adapted from Kevin Weiner / ImageJ. */
    internal sealed class GifDecoder
    {
        public const int STATUS_OK = 0;
        public const int STATUS_FORMAT_ERROR = 1;
        public const int STATUS_OPEN_ERROR = 2;

        private const int MaxStackSize = 4096;

        private Stream? input;
        private int status;

        private int width;
        private int height;
        private bool gctFlag;
        private int gctSize;
        private int loopCount = 1;

        private int[]? gct;
        private int[]? lct;
        private int[]? act;

        private int bgIndex;
        private int bgColor;
        private int lastBgColor;

        private bool lctFlag;
        private bool interlace;
        private int lctSize;

        private int ix, iy, iw, ih;
        private Rectangle lastRect;
        private ImageProcessor? image;
        private ImageProcessor? lastImage;

        private readonly byte[] block = new byte[256];
        private int blockSize;

        private int dispose;
        private int lastDispose;
        private bool transparency;
        private int delay;
        private int transIndex;

        private short[]? prefix;
        private byte[]? suffix;
        private byte[]? pixelStack;
        private byte[]? pixels;

        private readonly List<GifFrame> frames = new List<GifFrame>();
        private int frameCount;

        public int getDelay(int n)
        {
            if (n >= 0 && n < frameCount)
                return frames[n].Delay;
            return -1;
        }

        public ImageProcessor? getFrame(int n)
        {
            if (n >= 0 && n < frameCount)
                return frames[n].Image;
            return null;
        }

        public int getFrameCount() => frameCount;

        public int getLoopCount() => loopCount;

        public int read(string name)
        {
            status = STATUS_OK;
            try
            {
                name = name.Trim();
                using var fs = new BufferedStream(File.OpenRead(name));
                return read(fs);
            }
            catch
            {
                status = STATUS_OPEN_ERROR;
                return status;
            }
        }

        public int read(Stream? stream)
        {
            init();
            if (stream != null)
            {
                input = stream;
                readHeader();
                if (!err())
                {
                    readContents();
                    if (frameCount <= 0)
                        status = STATUS_FORMAT_ERROR;
                }
            }
            else
            {
                status = STATUS_OPEN_ERROR;
            }
            return status;
        }

        private void init()
        {
            status = STATUS_OK;
            frameCount = 0;
            frames.Clear();
            gct = null;
            lct = null;
            lastImage = null;
            lastDispose = 0;
            dispose = 0;
            transparency = false;
            delay = 0;
        }

        private bool err() => status != STATUS_OK;

        private int readByte()
        {
            if (input == null)
            {
                status = STATUS_FORMAT_ERROR;
                return 0;
            }
            int b = input.ReadByte();
            if (b < 0)
            {
                status = STATUS_FORMAT_ERROR;
                return 0;
            }
            return b;
        }

        private int readShort() => readByte() | (readByte() << 8);

        private int readBlock()
        {
            blockSize = readByte();
            int n = 0;
            if (blockSize > 0 && input != null)
            {
                while (n < blockSize)
                {
                    int count = input.Read(block, n, blockSize - n);
                    if (count <= 0)
                        break;
                    n += count;
                }
                if (n < blockSize)
                    status = STATUS_FORMAT_ERROR;
            }
            return n;
        }

        private int[] readColorTable(int ncolors)
        {
            int nbytes = 3 * ncolors;
            byte[] c = new byte[nbytes];
            int total = 0;
            while (total < nbytes && input != null)
            {
                int count = input.Read(c, total, nbytes - total);
                if (count <= 0)
                    break;
                total += count;
            }
            int[] tab = new int[256];
            if (total < nbytes)
            {
                status = STATUS_FORMAT_ERROR;
                return tab;
            }

            int j = 0;
            for (int i = 0; i < ncolors; i++)
            {
                int r = c[j++] & 0xff;
                int g = c[j++] & 0xff;
                int b = c[j++] & 0xff;
                tab[i] = unchecked((int)(0xff000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b));
            }
            return tab;
        }

        private void readHeader()
        {
            string id = "";
            for (int i = 0; i < 6; i++)
                id += (char)readByte();
            if (!id.StartsWith("GIF", StringComparison.Ordinal))
            {
                status = STATUS_FORMAT_ERROR;
                return;
            }
            readLSD();
            if (gctFlag && !err())
            {
                gct = readColorTable(gctSize);
                if (bgIndex < gct.Length)
                    bgColor = gct[bgIndex];
            }
        }

        private void readLSD()
        {
            width = readShort();
            height = readShort();
            int packed = readByte();
            gctFlag = (packed & 0x80) != 0;
            gctSize = 2 << (packed & 7);
            bgIndex = readByte();
            _ = readByte(); // pixelAspect
        }

        private void readContents()
        {
            bool done = false;
            while (!(done || err()))
            {
                int code = readByte();
                switch (code)
                {
                    case 0x2C:
                        readImage();
                        break;
                    case 0x21:
                        code = readByte();
                        switch (code)
                        {
                            case 0xF9:
                                readGraphicControlExt();
                                break;
                            case 0xFF:
                                readBlock();
                                string app = "";
                                for (int i = 0; i < 11; i++)
                                    app += (char)block[i];
                                if (app == "NETSCAPE2.0")
                                    readNetscapeExt();
                                else
                                    skip();
                                break;
                            default:
                                skip();
                                break;
                        }
                        break;
                    case 0x3B:
                        done = true;
                        break;
                    default:
                        status = STATUS_FORMAT_ERROR;
                        break;
                }
            }
        }

        private void readGraphicControlExt()
        {
            readByte(); // block size
            int packed = readByte();
            dispose = (packed & 0x1c) >> 2;
            transparency = (packed & 1) != 0;
            delay = readShort() * 10;
            transIndex = readByte();
            readByte(); // block terminator
        }

        private void readNetscapeExt()
        {
            do
            {
                readBlock();
                if (block[0] == 0x03)
                {
                    int b1 = block[1] & 0xff;
                    int b2 = block[2] & 0xff;
                    loopCount = (b2 << 8) | b1;
                }
            } while (blockSize > 0 && !err());
        }

        private void readImage()
        {
            ix = readShort();
            iy = readShort();
            iw = readShort();
            ih = readShort();

            int packed = readByte();
            lctFlag = (packed & 0x80) != 0;
            interlace = (packed & 0x40) != 0;
            lctSize = 2 << (packed & 7);

            if (lctFlag)
            {
                lct = readColorTable(lctSize);
                act = lct;
            }
            else
            {
                act = gct;
                if (bgIndex == transIndex)
                    bgColor = 0;
            }

            if (act == null)
            {
                status = STATUS_FORMAT_ERROR;
                return;
            }

            int save = 0;
            if (transparency)
            {
                save = act[transIndex];
                act[transIndex] = 0;
            }

            decodeImageData();
            skip();
            if (err())
            {
                if (transparency) act[transIndex] = save;
                return;
            }

            frameCount++;
            image = new ColorProcessor(width, height);
            setPixels();
            frames.Add(new GifFrame(image, delay));

            if (transparency)
                act[transIndex] = save;
            resetFrame();
        }

        private void decodeImageData()
        {
            const int nullCode = -1;
            int npix = iw * ih;
            if (pixels == null || pixels.Length < npix)
                pixels = new byte[npix];

            prefix ??= new short[MaxStackSize];
            suffix ??= new byte[MaxStackSize];
            pixelStack ??= new byte[MaxStackSize + 1];

            int dataSize = readByte();
            if (dataSize < 2 || dataSize > 11)
            {
                status = STATUS_FORMAT_ERROR;
                return;
            }

            int clear = 1 << dataSize;
            int endOfInfo = clear + 1;
            int available = clear + 2;
            int oldCode = nullCode;
            int codeSize = dataSize + 1;
            int codeMask = (1 << codeSize) - 1;
            for (int code = 0; code < clear; code++)
            {
                prefix[code] = 0;
                suffix[code] = (byte)code;
            }

            int datum = 0, bits = 0, count = 0, first = 0, top = 0, pi = 0, bi = 0;
            for (int i = 0; i < npix;)
            {
                if (top == 0)
                {
                    if (bits < codeSize)
                    {
                        if (count == 0)
                        {
                            count = readBlock();
                            if (count <= 0)
                                break;
                            bi = 0;
                        }
                        datum += (block[bi] & 0xff) << bits;
                        bits += 8;
                        bi++;
                        count--;
                        continue;
                    }

                    int code = datum & codeMask;
                    datum >>= codeSize;
                    bits -= codeSize;

                    if (code > available || code == endOfInfo)
                        break;
                    if (code == clear)
                    {
                        codeSize = dataSize + 1;
                        codeMask = (1 << codeSize) - 1;
                        available = clear + 2;
                        oldCode = nullCode;
                        continue;
                    }
                    if (oldCode == nullCode)
                    {
                        pixelStack[top++] = suffix[code];
                        oldCode = code;
                        first = code;
                        continue;
                    }
                    int inCode = code;
                    if (code == available)
                    {
                        pixelStack[top++] = (byte)first;
                        code = oldCode;
                    }
                    while (code > clear)
                    {
                        pixelStack[top++] = suffix[code];
                        code = prefix[code];
                    }
                    first = suffix[code] & 0xff;
                    if (available >= MaxStackSize)
                        break;
                    pixelStack[top++] = (byte)first;
                    prefix[available] = (short)oldCode;
                    suffix[available] = (byte)first;
                    available++;
                    if ((available & codeMask) == 0 && available < MaxStackSize)
                    {
                        codeSize++;
                        codeMask += available;
                    }
                    oldCode = inCode;
                }

                top--;
                pixels[pi++] = pixelStack[top];
                i++;
            }

            for (int i = pi; i < npix; i++)
                pixels[i] = 0;
        }

        private void resetFrame()
        {
            lastDispose = dispose;
            lastRect = new Rectangle(ix, iy, iw, ih);
            lastImage = image;
            lastBgColor = bgColor;
            dispose = 0;
            transparency = false;
            delay = 0;
            lct = null;
        }

        private void setPixels()
        {
            if (image == null || pixels == null || act == null)
                return;

            int[] dest = (int[])image.getPixels();
            if (lastDispose > 0)
            {
                if (lastDispose == 3)
                {
                    int n = frameCount - 2;
                    lastImage = n > 0 ? getFrame(n - 1) : null;
                }
                if (lastImage != null)
                {
                    int[] prev = (int[])lastImage.getPixels();
                    Array.Copy(prev, 0, dest, 0, width * height);
                    if (lastDispose == 2 && lastBgColor != 0)
                    {
                        image.setColor(Color.FromArgb(lastBgColor));
                        image.setRoi(lastRect);
                        image.fill();
                        image.resetRoi();
                    }
                }
            }

            int pass = 1, inc = 8, iline = 0;
            for (int i = 0; i < ih; i++)
            {
                int line = i;
                if (interlace)
                {
                    if (iline >= ih)
                    {
                        pass++;
                        switch (pass)
                        {
                            case 2: iline = 4; break;
                            case 3: iline = 2; inc = 4; break;
                            case 4: iline = 1; inc = 2; break;
                        }
                    }
                    line = iline;
                    iline += inc;
                }
                line += iy;
                if (line < height)
                {
                    int k = line * width;
                    int dx = k + ix;
                    int dlim = Math.Min(dx + iw, k + width);
                    int sx = i * iw;
                    while (dx < dlim)
                    {
                        int index = pixels[sx++] & 0xff;
                        int rgb = act[index];
                        if (!transparency || rgb != 0)
                            dest[dx] = rgb;
                        dx++;
                    }
                }
            }
        }

        private void skip()
        {
            do
            {
                readBlock();
            } while (blockSize > 0 && !err());
        }
    }
}
