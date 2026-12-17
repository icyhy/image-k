using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ImageK.IO;
using ImageConverter = ImageK.Process.ImageConverter;

namespace ImageK.Plugin
{
    /** Saves in PNG format using System.Drawing. */
    public class PNG_Writer : PlugIn
    {
        ImagePlus imp;

        public void run(string path)
        {
            imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            if (string.IsNullOrEmpty(path))
            {
                SaveDialog sd = new SaveDialog("Save as PNG...", imp.getTitle(), ".png");
                string name = sd.getFileName();
                if (name == null)
                    return;
                string dir = sd.getDirectory();
                path = dir + name;
            }
            try
            {
                writeImage(imp, path, -1);
            }
            catch (Exception e)
            {
                string msg = string.IsNullOrEmpty(e.Message) ? "" + e : e.Message;
                IJ.error("PNG Writer", "An error occurred writing the file.\n \n" + msg + "\n \n" + path);
            }
            IJ.ShowStatus("");
        }

        public void writeImage(ImagePlus imp, string path, int transparentIndex)
        {
            if (imp.getType() == ImagePlus.COLOR_256)
            {
                imp = imp.duplicate();
                new ImageConverter(imp).convertToRGB();
            }
            Image img = imp.getImage();
            using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using Bitmap bmp = new Bitmap(img);
            if (transparentIndex >= 0 && transparentIndex <= 255 && imp.getBitDepth() == 8)
            {
                LookUpTable lut = imp.createLut();
                byte[] r = lut.getReds();
                byte[] g = lut.getGreens();
                byte[] b = lut.getBlues();
                if (r != null && transparentIndex < r.Length)
                    bmp.MakeTransparent(Color.FromArgb(r[transparentIndex], g[transparentIndex], b[transparentIndex]));
            }
            bmp.Save(fs, ImageFormat.Png);
        }
    }
}
