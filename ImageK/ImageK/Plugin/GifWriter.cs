using System;
using System.Drawing;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Saves the active image in GIF format, or as an animated GIF if the image is a stack. */
    public class GifWriter : PlugIn
    {
        private string? error;

        public static string? save(ImagePlus? imp, string? path)
        {
            imp ??= WindowManager.getCurrentImage() ?? IJ.getImage();
            if (imp == null)
                return "No image";
            if (string.IsNullOrEmpty(path))
                path = SaveDialog.getPath(imp, ".gif");
            if (string.IsNullOrEmpty(path))
                return null;
            var gf = new GifWriter();
            gf.saveImage(imp, path);
            return gf.error;
        }

        public void run(string arg)
        {
            ImagePlus? imp = WindowManager.getCurrentImage() ?? IJ.getImage();
            if (imp == null)
                return;
            string? path = arg;
            if (string.IsNullOrWhiteSpace(path))
            {
                var sd = new SaveDialog("Save as Gif", imp.getTitle(), ".gif");
                if (sd.getFileName() == null)
                    return;
                path = Path.Combine(sd.getDirectory(), sd.getFileName());
            }
            saveImage(imp, path);
        }

        private void saveImage(ImagePlus imp, string path)
        {
            try
            {
                int transparentIndex = Prefs.getTransparentIndex();
                ImageStack stack = imp.getStack();
                Overlay? overlay = imp.getOverlay();
                int nSlices = stack.getSize();

                double fps = imp.getCalibration().fps;
                if (fps == 0.0) fps = Animator.getFrameRate();
                if (fps <= 0.2) fps = 0.2;
                if (fps > 60.0) fps = 60.0;
                int delayCentisec = nSlices > 1 ? Math.Max(1, (int)Math.Round(100.0 / fps)) : 0;

                using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                using var bw = new BinaryWriter(fs);

                // GIF89a header + Logical Screen Descriptor
                bw.Write(new byte[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a' });
                WriteShort(bw, (ushort)imp.getWidth());
                WriteShort(bw, (ushort)imp.getHeight());
                bw.Write((byte)0x70); // no global color table, 8-bit color resolution
                bw.Write((byte)0);    // background color index
                bw.Write((byte)0);    // pixel aspect ratio

                if (nSlices > 1)
                    WriteNetscapeLoopExt(bw, 0);

                for (int i = 1; i <= nSlices; i++)
                {
                    IJ.ShowStatus("writing: " + i + "/" + nSlices);
                    IJ.showProgress((double)i / nSlices);

                    ImageProcessor sliceIp = stack.getProcessor(i);
                    if (overlay != null && !imp.tempOverlay())
                    {
                        var tmp = new ImagePlus("slice", sliceIp);
                        Overlay overlay2 = overlay.duplicate();
                        overlay2.crop(i, i);
                        if (overlay2.size() > 0)
                        {
                            tmp.setOverlay(overlay2);
                            tmp = tmp.flatten();
                        }
                        sliceIp = tmp.getProcessor();
                    }

                    EncodeSliceToIndexed(sliceIp, out byte[] paletteRgb, out byte[] indexedPixels, out int sliceTransIdx);
                    int effectiveTrans = transparentIndex >= 0 && transparentIndex <= 255 ? transparentIndex : sliceTransIdx;

                    WriteGraphicControlExt(bw, delayCentisec, effectiveTrans);
                    WriteImageDescriptor(bw, imp.getWidth(), imp.getHeight(), 256);
                    bw.Write(paletteRgb, 0, 768);
                    WriteLzwImageData(bw, indexedPixels);
                }

                bw.Write((byte)0x3B); // GIF trailer
                bw.Flush();
            }
            catch (Exception e)
            {
                error = e.Message;
                IJ.error("GIF Writer", "An error occurred writing the file.\n \n" + error);
            }
            finally
            {
                IJ.ShowStatus("");
                IJ.showProgress(1.0);
            }
        }

        private static void EncodeSliceToIndexed(ImageProcessor ip, out byte[] paletteRgb, out byte[] indexed, out int transparentIndex)
        {
            transparentIndex = -1;
            ImageProcessor byteIp;
            if (ip is ColorProcessor cp)
            {
                byteIp = new MedianCut((int[])cp.getPixels(), cp.getWidth(), cp.getHeight()).convertToByte(256);
            }
            else if (ip is ByteProcessor)
            {
                byteIp = ip;
            }
            else
            {
                byteIp = ip.convertToByte(true);
            }

            indexed = (byte[])byteIp.getPixels();
            paletteRgb = new byte[256 * 3];

            if (byteIp.getColorModel() is IndexColorModel icm)
            {
                int mapSize = Math.Min(256, icm.getMapSize());
                for (int i = 0; i < mapSize; i++)
                {
                    paletteRgb[i * 3] = (byte)icm.getRed(i);
                    paletteRgb[i * 3 + 1] = (byte)icm.getGreen(i);
                    paletteRgb[i * 3 + 2] = (byte)icm.getBlue(i);
                }
            }
            else
            {
                for (int i = 0; i < 256; i++)
                {
                    paletteRgb[i * 3] = (byte)i;
                    paletteRgb[i * 3 + 1] = (byte)i;
                    paletteRgb[i * 3 + 2] = (byte)i;
                }
            }
        }

        private static void WriteShort(BinaryWriter bw, ushort value)
        {
            bw.Write((byte)(value & 0xff));
            bw.Write((byte)((value >> 8) & 0xff));
        }

        private static void WriteNetscapeLoopExt(BinaryWriter bw, int loopCount)
        {
            bw.Write(new byte[]
            {
                0x21, 0xFF, 0x0B,
                (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E', (byte)'2', (byte)'.', (byte)'0',
                0x03, 0x01,
                (byte)(loopCount & 0xff), (byte)((loopCount >> 8) & 0xff),
                0x00
            });
        }

        private static void WriteGraphicControlExt(BinaryWriter bw, int delayCentisec, int transIndex)
        {
            bw.Write((byte)0x21);
            bw.Write((byte)0xF9);
            bw.Write((byte)0x04);
            bool hasTrans = transIndex >= 0 && transIndex <= 255;
            byte packed = hasTrans ? (byte)0x09 : (byte)0x00; // dispose = 2 when transparent
            bw.Write(packed);
            WriteShort(bw, (ushort)Math.Max(0, Math.Min(ushort.MaxValue, delayCentisec)));
            bw.Write(hasTrans ? (byte)transIndex : (byte)0);
            bw.Write((byte)0x00);
        }

        private static void WriteImageDescriptor(BinaryWriter bw, int width, int height, int tableColors)
        {
            bw.Write((byte)0x2C);
            WriteShort(bw, 0);
            WriteShort(bw, 0);
            WriteShort(bw, (ushort)width);
            WriteShort(bw, (ushort)height);
            bw.Write((byte)0x87); // local color table present, size = 2^(7+1) = 256
        }

        private static void WriteLzwImageData(BinaryWriter bw, byte[] indexedPixels)
        {
            const int minCodeSize = 8;
            const int clearCode = 1 << minCodeSize;
            const int eoiCode = clearCode + 1;
            const int maxTableSize = 4096;

            bw.Write((byte)minCodeSize);

            var blockBuf = new byte[255];
            int blockLen = 0;
            int bitAcc = 0;
            int bitCount = 0;

            void FlushBlock()
            {
                if (blockLen > 0)
                {
                    bw.Write((byte)blockLen);
                    bw.Write(blockBuf, 0, blockLen);
                    blockLen = 0;
                }
            }

            void EmitCode(int code, int width)
            {
                bitAcc |= code << bitCount;
                bitCount += width;
                while (bitCount >= 8)
                {
                    blockBuf[blockLen++] = (byte)(bitAcc & 0xff);
                    if (blockLen == 255)
                        FlushBlock();
                    bitAcc >>= 8;
                    bitCount -= 8;
                }
            }

            var table = new System.Collections.Generic.Dictionary<int, int>(4096);
            int codeWidth = minCodeSize + 1;
            int nextCode = eoiCode + 1;
            int maxCodeForWidth = 1 << codeWidth;

            void ResetDictionary()
            {
                table.Clear();
                codeWidth = minCodeSize + 1;
                nextCode = eoiCode + 1;
                maxCodeForWidth = 1 << codeWidth;
            }

            EmitCode(clearCode, codeWidth);
            if (indexedPixels.Length > 0)
            {
                int current = indexedPixels[0] & 0xff;
                for (int i = 1; i < indexedPixels.Length; i++)
                {
                    int k = indexedPixels[i] & 0xff;
                    int key = (current << 8) | k;
                    if (table.TryGetValue(key, out int entry))
                    {
                        current = entry;
                    }
                    else
                    {
                        EmitCode(current, codeWidth);
                        if (nextCode < maxTableSize)
                        {
                            table[key] = nextCode++;
                            if (nextCode > maxCodeForWidth && codeWidth < 12)
                            {
                                codeWidth++;
                                maxCodeForWidth = 1 << codeWidth;
                            }
                        }
                        else
                        {
                            EmitCode(clearCode, codeWidth);
                            ResetDictionary();
                        }
                        current = k;
                    }
                }
                EmitCode(current, codeWidth);
            }

            EmitCode(eoiCode, codeWidth);
            if (bitCount > 0)
            {
                blockBuf[blockLen++] = (byte)(bitAcc & 0xff);
                if (blockLen == 255)
                    FlushBlock();
            }
            FlushBlock();
            bw.Write((byte)0x00); // block terminator
        }
    }
}
