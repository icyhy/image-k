using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using ImageK.IO;

namespace ImageK.Plugin
{
    /** The File/Save As/Jpeg command (FileSaver.saveAsJpeg() method)
        uses this plugin to save images in JPEG format. */
    public class JpegWriter : PlugIn
    {
        public const int DEFAULT_QUALITY = 85;
        private static bool _disableChromaSubsampling;

        public void run(string arg)
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null) return;
            imp.startTiming();
            int quality = FileSaver.getJpegQuality();
            if (quality <= 0) quality = DEFAULT_QUALITY;
            saveAsJpeg(imp, arg, quality);
            IJ.ShowTime(imp, imp.getStartTime(), "JpegWriter: ", 1);
        }

        /** Thread-safe method. */
        public static string save(ImagePlus imp, string path, int quality)
        {
            if (imp == null)
                imp = IJ.getImage();
            if (imp == null)
                return "No image";
            if (string.IsNullOrEmpty(path))
            {
                SaveDialog sd = new SaveDialog("Save as JPEG...", imp.getTitle(), ".jpg");
                if (sd.getFileName() == null)
                    return null;
                path = sd.getDirectory() + sd.getFileName();
            }
            if (quality <= 0) quality = DEFAULT_QUALITY;
            return new JpegWriter().saveAsJpeg(imp, path, quality);
        }

        string saveAsJpeg(ImagePlus imp, string path, int quality)
        {
            if (quality < 0) quality = 0;
            if (quality > 100) quality = 100;
            try
            {
                Image img = imp.getImage();
                using Bitmap bi = new Bitmap(imp.getWidth(), imp.getHeight(), PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(bi))
                {
                    g.DrawImage(img, 0, 0, imp.getWidth(), imp.getHeight());
                }
                ImageCodecInfo jpegEncoder = ImageCodecInfo.GetImageEncoders()
                    .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
                using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                if (jpegEncoder != null)
                {
                    using EncoderParameters ep = new EncoderParameters(1);
                    ep.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
                    bi.Save(fs, jpegEncoder, ep);
                }
                else
                {
                    bi.Save(fs, ImageFormat.Jpeg);
                }
                return null;
            }
            catch (Exception e)
            {
                string error = "" + e;
                IJ.error("JPEG Writer", error);
                return error;
            }
        }

        public static void setQuality(int jpegQuality)
        {
            FileSaver.setJpegQuality(jpegQuality);
        }

        public static int getQuality()
        {
            return FileSaver.getJpegQuality();
        }

        public static void enhanceQuality(bool enhance)
        {
            _disableChromaSubsampling = enhance;
        }

        public static void disableChromaSubsampling(bool disable)
        {
            enhanceQuality(disable);
        }
    }
}
