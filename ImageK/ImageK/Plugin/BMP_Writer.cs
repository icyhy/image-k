using System;
using System.Drawing;
using System.IO;
using ImageK.IO;

namespace ImageK.Plugin
{
    /** Implements the File/Save As/BMP command. */
    public class BMP_Writer : PlugIn
    {
        private const int BITMAPFILEHEADER_SIZE = 14;
        private const int BITMAPINFOHEADER_SIZE = 40;
        private readonly byte[] bfType = { (byte)'B', (byte)'M' };
        private int bfSize = 0;
        private int bfReserved1 = 0;
        private int bfReserved2 = 0;
        private int bfOffBits = BITMAPFILEHEADER_SIZE + BITMAPINFOHEADER_SIZE;
        private int biSize = BITMAPINFOHEADER_SIZE;
        private int biWidth = 0;
        private int padWidth = 0;
        private int biHeight = 0;
        private int biPlanes = 1;
        private int biBitCount = 24;
        private int biCompression = 0;
        private int biSizeImage = 0;
        private int biXPelsPerMeter = 0x0;
        private int biYPelsPerMeter = 0x0;
        private int biClrUsed = 0;
        private int biClrImportant = 0;
        private int[] intBitmap;
        private byte[] byteBitmap;
        private Stream bfo;
        ImagePlus imp;

        public void run(string path)
        {
            IJ.showProgress(0);
            imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            try
            {
                writeImage(imp, path);
            }
            catch (Exception e)
            {
                string msg = string.IsNullOrEmpty(e.Message) ? "" + e : e.Message;
                IJ.error("BMP Writer", "An error occurred writing the file.\n \n" + msg);
            }
            IJ.showProgress(1);
            IJ.ShowStatus("");
        }

        public void writeImage(ImagePlus imp, string path)
        {
            this.imp = imp;
            bfOffBits = BITMAPFILEHEADER_SIZE + BITMAPINFOHEADER_SIZE;
            biClrUsed = 0;
            if (imp.getBitDepth() == 24)
            {
                biBitCount = 24;
            }
            else
            {
                biBitCount = 8;
                LookUpTable lut = imp.createLut();
                biClrUsed = lut.getMapSize();
                if (biClrUsed <= 0) biClrUsed = 256;
                bfOffBits += biClrUsed * 4;
            }
            if (string.IsNullOrEmpty(path))
            {
                string prompt = "Save as " + biBitCount + " bit BMP";
                SaveDialog sd = new SaveDialog(prompt, imp.getTitle(), ".bmp");
                if (sd.getFileName() == null)
                    return;
                path = sd.getDirectory() + sd.getFileName();
            }
            imp.startTiming();
            saveBitmap(path, imp.getImage(), imp.getWidth(), imp.getHeight());
        }

        public void saveBitmap(string parFilename, Image parImage, int parWidth, int parHeight)
        {
            using FileStream fs = new FileStream(parFilename, FileMode.Create, FileAccess.Write);
            using BufferedStream bs = new BufferedStream(fs, 32768);
            bfo = bs;
            save(parImage, parWidth, parHeight);
            bs.Flush();
        }

        private void save(Image parImage, int parWidth, int parHeight)
        {
            convertImage(parImage, parWidth, parHeight);
            writeBitmapFileHeader();
            writeBitmapInfoHeader();
            if (biBitCount == 8)
                writeBitmapPalette();
            writeBitmap();
        }

        private void writeBitmapPalette()
        {
            LookUpTable lut = imp.createLut();
            byte[] g = lut.getGreens();
            byte[] r = lut.getReds();
            byte[] b = lut.getBlues();
            for (int i = 0; i < biClrUsed; i++)
            {
                bfo.WriteByte(b != null && i < b.Length ? b[i] : (byte)i);
                bfo.WriteByte(g != null && i < g.Length ? g[i] : (byte)i);
                bfo.WriteByte(r != null && i < r.Length ? r[i] : (byte)i);
                bfo.WriteByte(0x00);
            }
        }

        private void convertImage(Image parImage, int parWidth, int parHeight)
        {
            if (biBitCount == 24)
                intBitmap = (int[])imp.getProcessor().getPixels();
            else
                byteBitmap = (byte[])imp.getProcessor().convertToByte(true).getPixels();
            biWidth = parWidth;
            biHeight = parHeight;
            int pad = biBitCount == 24 ? 4 - ((biWidth * 3) % 4) : 4 - (biWidth % 4);
            if (pad == 4)
                pad = 0;
            padWidth = biWidth * (biBitCount == 24 ? 3 : 1) + pad;
        }

        private void writeBitmap()
        {
            byte[] rgb = new byte[3];
            int pad = biBitCount == 24 ? 4 - ((biWidth * 3) % 4) : 4 - (biWidth % 4);
            if (pad == 4)
                pad = 0;

            for (int row = biHeight; row > 0; row--)
            {
                if (row % 20 == 0)
                    IJ.showProgress((double)(biHeight - row) / biHeight);
                for (int col = 0; col < biWidth; col++)
                {
                    if (biBitCount == 24)
                    {
                        int value = intBitmap[(row - 1) * biWidth + col];
                        rgb[0] = (byte)(value & 0xFF);
                        rgb[1] = (byte)((value >> 8) & 0xFF);
                        rgb[2] = (byte)((value >> 16) & 0xFF);
                        bfo.Write(rgb, 0, 3);
                    }
                    else
                    {
                        bfo.WriteByte(byteBitmap[(row - 1) * biWidth + col]);
                    }
                }
                for (int i = 1; i <= pad; i++)
                    bfo.WriteByte(0x00);
            }
        }

        private void writeBitmapFileHeader()
        {
            bfo.Write(bfType, 0, 2);
            bfSize = bfOffBits + padWidth * biHeight;
            bfo.Write(intToDWord(bfSize), 0, 4);
            bfo.Write(intToWord(bfReserved1), 0, 2);
            bfo.Write(intToWord(bfReserved2), 0, 2);
            bfo.Write(intToDWord(bfOffBits), 0, 4);
        }

        private void writeBitmapInfoHeader()
        {
            bfo.Write(intToDWord(biSize), 0, 4);
            bfo.Write(intToDWord(biWidth), 0, 4);
            bfo.Write(intToDWord(biHeight), 0, 4);
            bfo.Write(intToWord(biPlanes), 0, 2);
            bfo.Write(intToWord(biBitCount), 0, 2);
            bfo.Write(intToDWord(biCompression), 0, 4);
            bfo.Write(intToDWord(biSizeImage), 0, 4);
            bfo.Write(intToDWord(biXPelsPerMeter), 0, 4);
            bfo.Write(intToDWord(biYPelsPerMeter), 0, 4);
            bfo.Write(intToDWord(biClrUsed), 0, 4);
            bfo.Write(intToDWord(biClrImportant), 0, 4);
        }

        private static byte[] intToWord(int parValue)
        {
            return new byte[]
            {
                (byte)(parValue & 0x00FF),
                (byte)((parValue >> 8) & 0x00FF)
            };
        }

        private static byte[] intToDWord(int parValue)
        {
            return new byte[]
            {
                (byte)(parValue & 0x00FF),
                (byte)((parValue >> 8) & 0x000000FF),
                (byte)((parValue >> 16) & 0x000000FF),
                (byte)((parValue >> 24) & 0x000000FF)
            };
        }
    }
}
