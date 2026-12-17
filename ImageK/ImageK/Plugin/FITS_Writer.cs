using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Saves an 8, 16, or 32-bit grayscale image in FITS format. */
    public class FITS_Writer : PlugIn
    {
        private double bZero;
        private double bScale = 1.0;

        public void run(string arg)
        {
            ImagePlus? imp = WindowManager.getCurrentImage() ?? IJ.getImage();
            if (imp == null)
                return;

            string? path = arg;
            if (string.IsNullOrWhiteSpace(path))
            {
                var sd = new SaveDialog("Write FITS image", "image.fits", ".fits");
                if (sd.getFileName() == null)
                    return;
                path = Path.Combine(sd.getDirectory(), sd.getFileName());
            }

            save(imp, path);
        }

        public void save(ImagePlus imp, string path)
        {
            ImageProcessor ip = imp.getProcessor();
            int bitDepth = imp.getBitDepth();
            if (bitDepth == 24)
            {
                IJ.error("RGB images are not supported");
                return;
            }

            if (File.Exists(path))
                File.Delete(path);

            bZero = 0.0;
            bScale = 1.0;
            Calibration cal = imp.getCalibration();
            bool unsigned16 = bitDepth == 16 && cal.getFunction() == Calibration.NONE && cal.getCoefficients() == null;

            int numBytes;
            if (bitDepth == 8)
            {
                numBytes = 1;
                if (cal.getFunction() != Calibration.NONE && cal.getCoefficients() != null)
                {
                    bZero = cal.getCoefficients()[0];
                    if (cal.getCoefficients()[1] != 0) bScale = cal.getCoefficients()[1];
                }
            }
            else if (ip is ShortProcessor)
            {
                numBytes = 2;
                if (unsigned16)
                {
                    bZero = 32768.0;
                    bScale = 1.0;
                }
                else
                {
                    double[]? coeff = cal.getCoefficients();
                    if (coeff != null && coeff.Length >= 2)
                    {
                        if (coeff[1] != 0) bScale = coeff[1];
                        bZero = coeff[0] + 32768.0 * bScale;
                    }
                    else
                    {
                        bZero = 32768.0;
                    }
                }
            }
            else if (ip is FloatProcessor)
            {
                numBytes = 4;
                bZero = 0.0;
                bScale = 1.0;
            }
            else
            {
                numBytes = 1;
            }

            string[]? hdr = getHeader(imp);
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            WriteHeader(fs, hdr, ip, numBytes);
            WriteData(fs, ip);

            int dataBytes = numBytes * ip.getWidth() * ip.getHeight();
            int mod = dataBytes % 2880;
            int fillerLength = mod == 0 ? 0 : 2880 - mod;
            if (fillerLength > 0)
                fs.Write(new byte[fillerLength], 0, fillerLength);
        }

        private void WriteHeader(Stream fs, string[]? hdr, ImageProcessor ip, int numBytes)
        {
            int cardsWritten = 0;
            void WriteCard(string title, string value, string comment)
            {
                byte[] card = new byte[80];
                for (int i = 0; i < 80; i++) card[i] = (byte)' ';
                byte[] tBytes = Encoding.ASCII.GetBytes(title);
                Array.Copy(tBytes, 0, card, 0, Math.Min(8, tBytes.Length));
                card[8] = (byte)'=';
                byte[] vBytes = Encoding.ASCII.GetBytes(value);
                Array.Copy(vBytes, 0, card, 10, Math.Min(20, vBytes.Length));
                card[31] = (byte)'/';
                card[32] = (byte)' ';
                byte[] cBytes = Encoding.ASCII.GetBytes(comment);
                Array.Copy(cBytes, 0, card, 33, Math.Min(47, cBytes.Length));
                fs.Write(card, 0, 80);
                cardsWritten++;
            }

            string bitpix = numBytes switch
            {
                2 => "                  16",
                4 => "                 -32",
                _ => "                   8"
            };

            WriteCard("SIMPLE", "                   T", "Created by ImageJ FITS_Writer");
            WriteCard("BITPIX", bitpix, "number of bits per data pixel");
            WriteCard("NAXIS", "                   2", "number of data axes");
            WriteCard("NAXIS1", ip.getWidth().ToString(CultureInfo.InvariantCulture).PadLeft(20), "length of data axis 1");
            WriteCard("NAXIS2", ip.getHeight().ToString(CultureInfo.InvariantCulture).PadLeft(20), "length of data axis 2");
            if (bZero != 0.0 || bScale != 1.0)
            {
                WriteCard("BZERO", bZero.ToString(CultureInfo.InvariantCulture), "data range offset");
                WriteCard("BSCALE", bScale.ToString(CultureInfo.InvariantCulture), "scaling factor");
            }

            if (hdr != null)
            {
                foreach (string s in hdr)
                {
                    if (s.StartsWith("SIMPLE", StringComparison.Ordinal) ||
                        s.StartsWith("BITPIX", StringComparison.Ordinal) ||
                        s.StartsWith("NAXIS", StringComparison.Ordinal) ||
                        s.StartsWith("BZERO", StringComparison.Ordinal) ||
                        s.StartsWith("BSCALE", StringComparison.Ordinal) ||
                        s.StartsWith("END", StringComparison.Ordinal) ||
                        s.Trim().Length <= 1)
                    {
                        continue;
                    }
                    byte[] raw = new byte[80];
                    for (int i = 0; i < 80; i++) raw[i] = (byte)' ';
                    byte[] sBytes = Encoding.ASCII.GetBytes(s);
                    Array.Copy(sBytes, 0, raw, 0, Math.Min(80, sBytes.Length));
                    fs.Write(raw, 0, 80);
                    cardsWritten++;
                }
            }

            byte[] endCard = new byte[80];
            for (int i = 0; i < 80; i++) endCard[i] = (byte)' ';
            endCard[0] = (byte)'E';
            endCard[1] = (byte)'N';
            endCard[2] = (byte)'D';
            fs.Write(endCard, 0, 80);
            cardsWritten++;

            int usedBytes = cardsWritten * 80;
            int rem = usedBytes % 2880;
            if (rem != 0)
            {
                int pad = 2880 - rem;
                byte[] filler = new byte[pad];
                for (int i = 0; i < pad; i++) filler[i] = (byte)' ';
                fs.Write(filler, 0, pad);
            }
        }

        private static void WriteData(Stream fs, ImageProcessor ip)
        {
            int w = ip.getWidth();
            int h = ip.getHeight();

            if (ip is ByteProcessor bp)
            {
                byte[] pixels = (byte[])bp.getPixels();
                for (int y = h - 1; y >= 0; y--)
                    fs.Write(pixels, y * w, w);
            }
            else if (ip is ShortProcessor sp)
            {
                short[] pixels = (short[])sp.getPixels();
                byte[] rowBuf = new byte[w * 2];
                for (int y = h - 1; y >= 0; y--)
                {
                    int rowStart = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int v = (ushort)pixels[rowStart + x] ^ 0x8000;
                        rowBuf[2 * x] = (byte)((v >> 8) & 0xff);
                        rowBuf[2 * x + 1] = (byte)(v & 0xff);
                    }
                    fs.Write(rowBuf, 0, rowBuf.Length);
                }
            }
            else if (ip is FloatProcessor fp)
            {
                float[] pixels = (float[])fp.getPixels();
                byte[] rowBuf = new byte[w * 4];
                for (int y = h - 1; y >= 0; y--)
                {
                    int rowStart = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int bits = BitConverter.SingleToInt32Bits(pixels[rowStart + x]);
                        rowBuf[4 * x] = (byte)((bits >> 24) & 0xff);
                        rowBuf[4 * x + 1] = (byte)((bits >> 16) & 0xff);
                        rowBuf[4 * x + 2] = (byte)((bits >> 8) & 0xff);
                        rowBuf[4 * x + 3] = (byte)(bits & 0xff);
                    }
                    fs.Write(rowBuf, 0, rowBuf.Length);
                }
            }
        }

        public static string[]? getHeader(ImagePlus img)
        {
            string? content = null;
            int depth = img.getStackSize();
            if (depth <= 1)
            {
                content = img.getProperty("Info") as string;
            }
            else
            {
                int slice = img.getCurrentSlice();
                content = img.getStack().getSliceLabel(slice) ?? img.getProperty("Info") as string;
            }
            if (string.IsNullOrEmpty(content))
                return null;

            string[] lines = content.Split('\n');
            int istart = 0;
            while (istart < lines.Length && !lines[istart].StartsWith("SIMPLE", StringComparison.Ordinal))
                istart++;
            if (istart >= lines.Length)
                return null;

            int iend = istart + 1;
            while (iend < lines.Length)
            {
                string s = lines[iend].Trim();
                if (s == "END" || s.StartsWith("END ", StringComparison.Ordinal))
                    break;
                iend++;
            }
            if (iend >= lines.Length)
                return null;

            var list = new List<string>(iend - istart + 1);
            for (int i = istart; i <= iend; i++)
                list.Add(lines[i]);
            return list.ToArray();
        }
    }
}
