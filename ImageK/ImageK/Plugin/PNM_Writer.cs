using System;
using System.IO;
using System.Text;
using ImageK.IO;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Saves grayscale images in PGM (P5) format and RGB images in PPM (P6) format. */
    public class PNM_Writer : PlugIn
    {
        public void run(string path)
        {
            ImagePlus? img = WindowManager.getCurrentImage() ?? IJ.getImage();
            if (img == null)
                return;

            bool isGray = false;
            string extension;
            ImageProcessor ip = img.getProcessor();
            if (img.getBitDepth() == 24)
            {
                extension = ".pnm";
            }
            else
            {
                if (img.getBitDepth() == 8 && ip.isInvertedLut())
                {
                    ip = ip.duplicate();
                    ip.invert();
                }
                if (img.getBitDepth() != 16)
                    ip = ip.convertToByte(true);
                isGray = true;
                extension = ".pgm";
            }

            string title = img.getTitle() ?? "image";
            int length = title.Length;
            for (int i = 2; i < 5; i++)
            {
                if (length > i + 1 && title[length - i] == '.')
                {
                    title = title.Substring(0, length - i);
                    break;
                }
            }

            if (string.IsNullOrWhiteSpace(path))
            {
                var sd = new SaveDialog("PNM Writer", title, extension);
                string? name = sd.getFileName();
                if (name == null)
                    return;
                path = Path.Combine(sd.getDirectory(), name);
            }

            IJ.ShowStatus("Writing PNM " + path + "...");
            if (img.getBitDepth() == 16)
            {
                save16BitImage(ip, path);
                IJ.ShowStatus("");
                return;
            }

            try
            {
                using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                int w = img.getWidth();
                int h = img.getHeight();
                string header = (isGray ? "P5" : "P6") + "\n# Written by ImageJ PNM Writer\n" + w + " " + h + "\n255\n";
                byte[] headerBytes = Encoding.ASCII.GetBytes(header);
                fs.Write(headerBytes, 0, headerBytes.Length);

                if (isGray)
                {
                    byte[] pixels = (byte[])ip.getPixels();
                    fs.Write(pixels, 0, w * h);
                }
                else
                {
                    byte[] pixels = new byte[w * h * 3];
                    var proc = (ColorProcessor)ip;
                    for (int j = 0; j < h; j++)
                    {
                        for (int i = 0; i < w; i++)
                        {
                            int c = proc.getPixel(i, j);
                            int dst = 3 * (i + w * j);
                            pixels[dst] = (byte)((c & 0xff0000) >> 16);
                            pixels[dst + 1] = (byte)((c & 0xff00) >> 8);
                            pixels[dst + 2] = (byte)(c & 0xff);
                        }
                    }
                    fs.Write(pixels, 0, pixels.Length);
                }
            }
            catch (IOException e)
            {
                IJ.handleException(e);
            }
            IJ.ShowStatus("");
        }

        private static void save16BitImage(ImageProcessor ip, string path)
        {
            ip.resetMinAndMax();
            int max = (int)ip.getMax();
            if (max < 256) max = 256;
            try
            {
                using var fs = new BufferedStream(new FileStream(path, FileMode.Create, FileAccess.Write));
                string header = "P5\n# Written by ImageJ PNM Writer\n" + ip.getWidth() + " " + ip.getHeight() + "\n" + max + "\n";
                byte[] headerBytes = Encoding.ASCII.GetBytes(header);
                fs.Write(headerBytes, 0, headerBytes.Length);

                int count = ip.getPixelCount();
                byte[] buf = new byte[count * 2];
                for (int i = 0; i < count; i++)
                {
                    int v = ip.get(i);
                    buf[2 * i] = (byte)((v >> 8) & 0xff);
                    buf[2 * i + 1] = (byte)(v & 0xff);
                }
                fs.Write(buf, 0, buf.Length);
            }
            catch (IOException e)
            {
                IJ.handleException(e);
            }
        }
    }
}
