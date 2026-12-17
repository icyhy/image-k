using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Process;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin.Filter
{
    /** Implements the File/Save As/AVI... command.
        Supports uncompressed 8-bit/24-bit and PNG/JPEG per-frame compression. */
    public class AVI_Writer : BasePlugInFilter
    {
        public const int NO_COMPRESSION = 0;
        public const int JPEG_COMPRESSION = 0x47504a4d; // 'MJPG'
        public const int PNG_COMPRESSION = 0x20676e70;  // 'png '

        private const int FOURCC_00db = 0x62643030;
        private const int FOURCC_00dc = 0x63643030;
        private const int MAX_INDX_SIZE = 3072;
        private const long JUNK_SIZE_THRESHOLD = 950L * 1024 * 1024;

        private static readonly string[] CompressionStrings = { "None", "PNG", "JPEG" };
        private static readonly int[] CompressionTypes = { NO_COMPRESSION, PNG_COMPRESSION, JPEG_COMPRESSION };

        private int compressionIndex = 2;
        private static int jpegQuality = 90;

        private ImagePlus? imp;
        private FileStream? fs;
        private int xDim, yDim, zDim;
        private int bytesPerPixel;
        private int frameDataSize;
        private int biCompression;
        private int linePad;
        private byte[]? bufferWrite;

        private readonly long[] sizePointers = new long[8];
        private int stackPointer;
        private int endHeadPointer;
        private long pointer2indx;
        private int nIndxEntries;
        private long pointer2indxNEntriesInUse;
        private long pointer2indxNextEntry;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            if (imp == null || !showDialog(imp))
                return;
            var sd = new SaveDialog("Save as AVI...", imp.getTitle(), ".avi");
            string? fileName = sd.getFileName();
            if (fileName == null)
                return;
            string fileDir = sd.getDirectory();
            IOFileInfo? fi = imp.getOriginalFileInfo();
            if (fi != null && imp.getStack().isVirtual() &&
                string.Equals(fileDir, fi.directory, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(fileName, fi.fileName, StringComparison.OrdinalIgnoreCase))
            {
                IJ.error("AVI Writer", "Virtual stacks cannot be saved in place.");
                return;
            }
            try
            {
                writeImage(imp, Path.Combine(fileDir, fileName), CompressionTypes[compressionIndex], jpegQuality);
                IJ.ShowStatus("");
            }
            catch (IOException e)
            {
                IJ.error("AVI Writer", "An error occurred writing the file.\n \n" + e.Message);
            }
            IJ.ShowStatus("");
        }

        private bool showDialog(ImagePlus image)
        {
            string? options = Macro.GetOptions();
            if (options != null)
            {
                if (!options.Contains("compression=", StringComparison.Ordinal))
                    options = "compression=JPEG " + options;
                options = options.Replace("compression=Uncompressed", "compression=None", StringComparison.Ordinal);
                Macro.setOptions(options);
            }

            double fps = getFrameRate(image);
            int decimalPlaces = (int)fps == fps ? 0 : 1;
            var gd = new GenericDialog("Save as AVI...");
            gd.addChoice("Compression:", CompressionStrings, CompressionStrings[compressionIndex]);
            gd.addNumericField("Frame Rate:", fps, decimalPlaces, 3, "fps");
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            compressionIndex = gd.getNextChoiceIndex();
            fps = gd.getNextNumber();
            if (fps <= 0.5) fps = 0.5;
            image.getCalibration().fps = fps;
            return true;
        }

        /** Writes an ImagePlus (or stack) as an AVI file. */
        public void writeImage(ImagePlus image, string path, int compression, int quality)
        {
            if (compression != NO_COMPRESSION && compression != JPEG_COMPRESSION && compression != PNG_COMPRESSION)
                throw new ArgumentException("Unsupported Compression 0x" + compression.ToString("x"));

            biCompression = compression;
            jpegQuality = Math.Clamp(quality, 0, 100);
            stackPointer = 0;
            nIndxEntries = 0;

            fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            try
            {
                image.startTiming();

                bool isComposite = image.isComposite();
                bool isHyperstack = image.isHyperStack();
                bool isOverlay = image.getOverlay() != null && !image.getHideOverlay();
                xDim = image.getWidth();
                yDim = image.getHeight();
                zDim = image.getStackSize();

                bool saveFrames = false, saveSlices = false, saveChannels = false;
                int channels = image.getNChannels();
                int slices = image.getNSlices();
                int frames = image.getNFrames();
                int channel = image.getChannel();
                int slice = image.getSlice();
                int frame = image.getFrame();

                if (isHyperstack || isComposite)
                {
                    if (frames > 1) { saveFrames = true; zDim = frames; }
                    else if (slices > 1) { saveSlices = true; zDim = slices; }
                    else if (channels > 1) { saveChannels = true; zDim = channels; }
                    else isHyperstack = false;
                }

                if (image.getType() == ImagePlus.COLOR_RGB || isComposite || biCompression == JPEG_COMPRESSION || isOverlay)
                    bytesPerPixel = 3;
                else
                    bytesPerPixel = 1;

                bool writeLut = bytesPerPixel == 1;
                linePad = 0;
                int minLineLength = bytesPerPixel * xDim;
                if (biCompression == NO_COMPRESSION && minLineLength % 4 != 0)
                    linePad = 4 - (minLineLength % 4);
                frameDataSize = (bytesPerPixel * xDim + linePad) * yDim;
                int microSecPerFrame = (int)Math.Round((1.0 / getFrameRate(image)) * 1.0e6);
                int dwChunkId = biCompression == NO_COMPRESSION ? FOURCC_00db : FOURCC_00dc;
                long sizeEstimate = (long)bytesPerPixel * xDim * yDim * zDim;
                int nAvixEstimate = (int)(sizeEstimate / JUNK_SIZE_THRESHOLD);
                endHeadPointer = 4096 + ((nAvixEstimate * 16 + 1000) / 1024) * 1024;

                writeString("RIFF");
                chunkSizeHere();
                writeString("AVI ");
                writeString("LIST");
                chunkSizeHere();
                writeString("hdrl");
                writeString("avih");
                writeInt(0x38);
                writeInt(microSecPerFrame);
                writeInt(0);
                writeInt(0);
                writeInt(0x10);
                writeInt(zDim);
                writeInt(0);
                writeInt(1);
                writeInt(0);
                writeInt(xDim);
                writeInt(yDim);
                writeInt(0); writeInt(0); writeInt(0); writeInt(0);

                writeString("LIST");
                chunkSizeHere();
                writeString("strl");
                writeString("strh");
                writeInt(56);
                writeString("vids");
                writeString("DIB ");
                writeInt(0);
                writeInt(0);
                writeInt(0);
                writeInt(1);
                writeInt((int)Math.Round(getFrameRate(image)));
                writeInt(0);
                writeInt(zDim);
                writeInt(0);
                writeInt(-1);
                writeInt(0);
                writeShort(0); writeShort(0); writeShort(0); writeShort(0);

                writeString("strf");
                chunkSizeHere();
                writeInt(40);
                writeInt(xDim);
                writeInt(yDim);
                writeShort(1);
                writeShort((short)(8 * bytesPerPixel));
                writeInt(biCompression);
                int biSizeImage = biCompression == NO_COMPRESSION ? 0 : xDim * yDim * bytesPerPixel;
                writeInt(biSizeImage);
                writeInt(0);
                writeInt(0);
                writeInt(writeLut ? 256 : 0);
                writeInt(0);
                if (writeLut)
                    writeLUT(image.getProcessor());
                chunkEndWriteSize();

                writeString("strn");
                writeInt(16);
                writeString("ImageJ AVI     \0");

                pointer2indx = fs.Position;
                writeString("indx");
                chunkSizeHere();
                writeShort(4);
                writeByte(0);
                writeByte(0);
                pointer2indxNEntriesInUse = fs.Position;
                writeInt(0);
                writeInt(dwChunkId);
                writeInt(0); writeInt(0); writeInt(0);
                pointer2indxNextEntry = fs.Position;
                chunkEndWriteSize();

                writeString("JUNK");
                chunkSizeHere();
                fs.Seek(endHeadPointer, SeekOrigin.Begin);
                chunkEndWriteSize();
                chunkEndWriteSize();
                chunkEndWriteSize();

                bufferWrite = biCompression == NO_COMPRESSION ? new byte[frameDataSize] : null;
                int[] dataChunkOffset = new int[zDim];
                int[] dataChunkLength = new int[zDim];
                int currentFilePart = 0;
                bool writeAvi2Index = false;
                int iFrame = 0;

                while (iFrame < zDim)
                {
                    if (currentFilePart > 0)
                    {
                        writeString("RIFF");
                        chunkSizeHere();
                        writeString("AVIX");
                    }

                    writeString("LIST");
                    chunkSizeHere();
                    long moviPointer = fs.Position;
                    writeString("movi");
                    int firstFrameInChunk = iFrame;

                    while (iFrame < zDim)
                    {
                        if (iFrame % 10 == 0)
                        {
                            IJ.showProgress(iFrame, zDim);
                            IJ.ShowStatus(iFrame + "/" + zDim);
                        }

                        ImageProcessor ip;
                        if (isComposite || isHyperstack || isOverlay)
                        {
                            if (saveFrames) image.setPositionWithoutUpdate(channel, slice, iFrame + 1);
                            else if (saveSlices) image.setPositionWithoutUpdate(channel, iFrame + 1, frame);
                            else if (saveChannels) image.setPositionWithoutUpdate(iFrame + 1, slice, frame);
                            ImagePlus imp2 = image;
                            if (isOverlay)
                            {
                                if (!(saveFrames || saveSlices || saveChannels))
                                    image.setSlice(iFrame + 1);
                                imp2 = image.flatten();
                            }
                            ip = new ColorProcessor(imp2.getImage());
                        }
                        else
                        {
                            ip = zDim == 1 ? image.getProcessor() : image.getStack().getProcessor(iFrame + 1);
                        }

                        int chunkPointer = (int)fs.Position;
                        writeInt(dwChunkId);
                        chunkSizeHere();
                        if (biCompression == NO_COMPRESSION)
                        {
                            if (bytesPerPixel == 1) writeByteFrame(ip);
                            else writeRGBFrame(ip);
                        }
                        else
                        {
                            writeCompressedFrame(ip);
                        }
                        dataChunkOffset[iFrame] = (int)(chunkPointer - moviPointer);
                        dataChunkLength[iFrame] = (int)(fs.Position - chunkPointer - 8);
                        chunkEndWriteSize();

                        iFrame++;
                        if (fs.Position - moviPointer > JUNK_SIZE_THRESHOLD)
                            break;
                    }

                    int nFramesInChunk = iFrame - firstFrameInChunk;
                    if (iFrame < zDim)
                        writeAvi2Index = true;

                    if (writeAvi2Index)
                    {
                        long ix00Pointer = fs.Position;
                        writeString("ix00");
                        chunkSizeHere();
                        writeShort(2);
                        writeByte(0);
                        writeByte(1);
                        writeInt(nFramesInChunk);
                        writeInt(dwChunkId);
                        writeLong(moviPointer);
                        writeInt(0);
                        for (int z = firstFrameInChunk; z < iFrame; z++)
                        {
                            writeInt(dataChunkOffset[z] + 8);
                            writeInt(dataChunkLength[z]);
                        }
                        writeMainIndxEntry(ix00Pointer, (int)(fs.Position - ix00Pointer), nFramesInChunk);
                        chunkEndWriteSize();
                    }

                    chunkEndWriteSize(); // LIST movi

                    if (currentFilePart == 0)
                    {
                        writeString("idx1");
                        chunkSizeHere();
                        for (int z = 0; z < iFrame; z++)
                        {
                            writeInt(dwChunkId);
                            writeInt(0x10);
                            writeInt(dataChunkOffset[z]);
                            writeInt(dataChunkLength[z]);
                        }
                        chunkEndWriteSize();
                    }

                    chunkEndWriteSize(); // RIFF
                    currentFilePart++;
                }

                if (!writeAvi2Index)
                {
                    fs.Seek(pointer2indx, SeekOrigin.Begin);
                    writeString("JUNK");
                    chunkSizeHere();
                    fs.Seek(endHeadPointer, SeekOrigin.Begin);
                    chunkEndWriteSize();
                }

                IJ.showProgress(1.0);
                if (isComposite || isHyperstack)
                    image.setPosition(channel, slice, frame);
            }
            finally
            {
                fs?.Dispose();
                fs = null;
            }
        }

        private void chunkSizeHere()
        {
            sizePointers[stackPointer++] = fs!.Position;
            writeInt(0);
        }

        private void chunkEndWriteSize()
        {
            stackPointer--;
            long position = fs!.Position;
            fs.Seek(sizePointers[stackPointer], SeekOrigin.Begin);
            writeInt((int)(position - (sizePointers[stackPointer] + 4)));
            long padded = ((position + 1) / 2) * 2;
            if (padded > fs.Length)
                fs.SetLength(padded);
            fs.Seek(padded, SeekOrigin.Begin);
        }

        private void writeMainIndxEntry(long ix00Pointer, int dwSize, int nFrames)
        {
            if (pointer2indxNextEntry + 16 + 8 > MAX_INDX_SIZE)
                throw new InvalidOperationException("AVI_Writer ERROR: Index Size Overflow");
            long savePos = fs!.Position;
            fs.Seek(pointer2indxNextEntry, SeekOrigin.Begin);
            writeLong(ix00Pointer);
            writeInt(dwSize);
            writeInt(nFrames);
            pointer2indxNextEntry += 16;
            nIndxEntries++;
            writeString("JUNK");
            chunkSizeHere();
            fs.Seek(endHeadPointer, SeekOrigin.Begin);
            chunkEndWriteSize();
            fs.Seek(pointer2indx + 4, SeekOrigin.Begin);
            writeInt((int)(pointer2indxNextEntry - pointer2indx - 8));
            fs.Seek(pointer2indxNEntriesInUse, SeekOrigin.Begin);
            writeInt(nIndxEntries);
            fs.Seek(savePos, SeekOrigin.Begin);
        }

        private void writeByteFrame(ImageProcessor ip)
        {
            ip = ip.convertToByte(true);
            byte[] pixels = (byte[])ip.getPixels();
            int width = ip.getWidth();
            int height = ip.getHeight();
            int index = 0;
            for (int y = height - 1; y >= 0; y--)
            {
                int offset = y * width;
                for (int x = 0; x < width; x++)
                    bufferWrite![index++] = pixels[offset++];
                for (int i = 0; i < linePad; i++)
                    bufferWrite![index++] = 0;
            }
            fs!.Write(bufferWrite!, 0, bufferWrite!.Length);
        }

        private void writeRGBFrame(ImageProcessor ip)
        {
            ip = ip.convertToRGB();
            int[] pixels = (int[])ip.getPixels();
            int width = ip.getWidth();
            int height = ip.getHeight();
            int index = 0;
            for (int y = height - 1; y >= 0; y--)
            {
                int offset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int c = pixels[offset++];
                    bufferWrite![index++] = (byte)(c & 0xff);
                    bufferWrite![index++] = (byte)((c >> 8) & 0xff);
                    bufferWrite![index++] = (byte)((c >> 16) & 0xff);
                }
                for (int i = 0; i < linePad; i++)
                    bufferWrite![index++] = 0;
            }
            fs!.Write(bufferWrite!, 0, bufferWrite!.Length);
        }

        private void writeCompressedFrame(ImageProcessor ip)
        {
            using Image img = ip.createImage();
            using var ms = new MemoryStream();
            if (biCompression == JPEG_COMPRESSION)
            {
                ImageCodecInfo? jpegCodec = GetEncoder(ImageFormat.Jpeg);
                if (jpegCodec != null)
                {
                    using var ep = new EncoderParameters(1);
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)jpegQuality);
                    img.Save(ms, jpegCodec, ep);
                }
                else
                {
                    img.Save(ms, ImageFormat.Jpeg);
                }
            }
            else
            {
                img.Save(ms, ImageFormat.Png);
            }
            byte[] encoded = ms.ToArray();
            fs!.Write(encoded, 0, encoded.Length);
        }

        private static ImageCodecInfo? GetEncoder(ImageFormat format)
        {
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageDecoders())
            {
                if (codec.FormatID == format.Guid)
                    return codec;
            }
            return null;
        }

        private void writeLUT(ImageProcessor ip)
        {
            ColorModel cm = ip.getCurrentColorModel();
            byte[] lutWrite = new byte[4 * 256];
            if (cm is IndexColorModel icm)
            {
                int mapSize = Math.Min(256, icm.getMapSize());
                for (int i = 0; i < mapSize; i++)
                {
                    lutWrite[4 * i] = (byte)icm.getBlue(i);
                    lutWrite[4 * i + 1] = (byte)icm.getGreen(i);
                    lutWrite[4 * i + 2] = (byte)icm.getRed(i);
                    lutWrite[4 * i + 3] = 0;
                }
            }
            else
            {
                for (int i = 0; i < 256; i++)
                {
                    lutWrite[4 * i] = (byte)i;
                    lutWrite[4 * i + 1] = (byte)i;
                    lutWrite[4 * i + 2] = (byte)i;
                    lutWrite[4 * i + 3] = 0;
                }
            }
            fs!.Write(lutWrite, 0, lutWrite.Length);
        }

        private static double getFrameRate(ImagePlus image)
        {
            double rate = image.getCalibration().fps;
            if (rate == 0.0)
                rate = Animator.getFrameRate();
            if (rate <= 0.5) rate = 0.5;
            return rate;
        }

        private void writeString(string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            fs!.Write(bytes, 0, bytes.Length);
        }

        private void writeLong(long v)
        {
            ulong uv = (ulong)v;
            for (int i = 0; i < 8; i++)
            {
                fs!.WriteByte((byte)(uv & 0xff));
                uv >>= 8;
            }
        }

        private void writeInt(int v)
        {
            fs!.WriteByte((byte)(v & 0xff));
            fs.WriteByte((byte)((v >> 8) & 0xff));
            fs.WriteByte((byte)((v >> 16) & 0xff));
            fs.WriteByte((byte)((v >> 24) & 0xff));
        }

        private void writeShort(int v)
        {
            fs!.WriteByte((byte)(v & 0xff));
            fs.WriteByte((byte)((v >> 8) & 0xff));
        }

        private void writeByte(int v) => fs!.WriteByte((byte)(v & 0xff));
    }
}
