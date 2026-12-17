using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin opens images specified by list of file paths as a virtual stack.
        It implements the File/Import/Stack From List command. */
    public class ListVirtualStack : VirtualStack, PlugIn
    {
        private static bool virtualFlag;
        private string[] list;
        private string[] labels;
        private int nImages;
        private int imageWidth, imageHeight;
        private ImagePlus imp2;

        public void run(string arg)
        {
            OpenDialog od = new OpenDialog("Open Image List", arg);
            string name = od.getFileName();
            if (name == null) return;
            string dir = od.getDirectory() ?? "";
            list = open(dir + name);
            if (list == null) return;
            nImages = list.Length;
            labels = new string[nImages];
            if (list.Length == 0)
            {
                IJ.error("Stack From List", "The file path list is empty");
                return;
            }
            if (!list[0].StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !list[0].StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (!File.Exists(list[0]))
                {
                    IJ.error("Stack From List", "The first file on the list does not exist:\n \n" + list[0]);
                    return;
                }
            }
            ImagePlus imp = IJ.openImage(list[0]);
            if (imp == null) return;
            imageWidth = imp.getWidth();
            imageHeight = imp.getHeight();
            setBitDepth(imp.getBitDepth());
            ImageStack stack = this;
            if (!showDialog(imp)) return;
            if (!virtualFlag)
                stack = convertToRealStack(imp);
            imp2 = new ImagePlus(name, stack);
            imp2.setCalibration(imp.getCalibration());
            imp2.setFileInfo(imp.getOriginalFileInfo());
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                imp2.Show();
            else
                WindowManager.setTempCurrentImage(imp2);
        }

        internal bool showDialog(ImagePlus imp)
        {
            double bytesPerPixel = 1;
            switch (imp.getType())
            {
                case ImagePlus.GRAY16:
                    bytesPerPixel = 2; break;
                case ImagePlus.COLOR_RGB:
                case ImagePlus.GRAY32:
                    bytesPerPixel = 4; break;
            }
            double sizeVal = (imageWidth * imageHeight * bytesPerPixel) / (1024.0 * 1024.0);
            int digits = sizeVal * getSize() < 10.0 ? 1 : 0;
            string size1 = IJ.d2s(sizeVal * getSize(), digits) + " MB";
            string size2 = IJ.d2s(sizeVal, 1) + " MB";
            GenericDialog gd = new GenericDialog("Open Stack From List");
            gd.addCheckbox("Use Virtual Stack", virtualFlag);
            gd.addMessage("This " + imageWidth + "x" + imageHeight + "x" + getSize() + " stack will require " + size1 + ",\n or " + size2 + " if opened as a virtual stack.");
            gd.showDialog();
            if (gd.wasCanceled()) return false;
            virtualFlag = gd.getNextBoolean();
            return true;
        }

        internal ImageStack convertToRealStack(ImagePlus imp)
        {
            ImageStack stack2 = new ImageStack(imageWidth, imageHeight, imp.getProcessor().getColorModel());
            int n = this.getSize();
            for (int i = 1; i <= n; i++)
            {
                IJ.showProgress(i, n);
                IJ.ShowStatus("Opening: " + i + "/" + n);
                ImageProcessor ip2 = this.getProcessor(i);
                if (ip2 != null)
                    stack2.addSlice(this.getSliceLabel(i), ip2);
            }
            return stack2;
        }

        internal string[] open(string path)
        {
            if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return openUrl(path);
            List<string> v = new List<string>();
            try
            {
                using (StreamReader r = new StreamReader(path))
                {
                    while (true)
                    {
                        string s = r.ReadLine();
                        if (s == null || s.Length == 0 || s.StartsWith(" "))
                            break;
                        v.Add(s);
                    }
                }
                return v.ToArray();
            }
            catch (Exception e)
            {
                IJ.error("Open List Error \n\"" + e.Message + "\"\n");
            }
            return null;
        }

        internal string[] openUrl(string url)
        {
            try
            {
                using HttpClient client = new HttpClient();
                string str = client.GetStringAsync(url).GetAwaiter().GetResult();
                return Tools.split(str.Replace("\r\n", "\n"), "\n");
            }
            catch (Exception e)
            {
                IJ.error("Stack From List", "<Error: " + e.Message + ">");
                return null;
            }
        }

        /** Deletes the specified image, where {@literal 1<=n<=nslices}. */
        public override void deleteSlice(int n)
        {
            if (n < 1 || n > nImages)
                throw new ArgumentException("Argument out of range: " + n);
            if (nImages < 1) return;
            for (int i = n; i < nImages; i++)
            {
                list[i - 1] = list[i];
                labels[i - 1] = labels[i];
            }
            list[nImages - 1] = null;
            labels[nImages - 1] = null;
            nImages--;
        }

        /** Returns an ImageProcessor for the specified slice,
            where {@literal 1<=n<=nslices}. Returns null if the stack is empty.
        */
        public override ImageProcessor getProcessor(int n)
        {
            if (n < 1 || n > nImages)
                throw new ArgumentException("Argument out of range: " + n);
            IJ.redirectErrorMessages(true);
            string url = list[n - 1];
            ImagePlus imp = null;
            if (!string.IsNullOrEmpty(url))
                imp = IJ.openImage(url);
            if (imp != null)
            {
                labels[n - 1] = Path.GetFileName(list[n - 1]) + "\n" + (imp.getProperty("Info") as string);
                ImageProcessor ip = imp.getProcessor();
                int bd = getBitDepth();
                if (imp.getBitDepth() != bd)
                {
                    switch (bd)
                    {
                        case 8: ip = ip.convertToByte(true); break;
                        case 16: ip = ip.convertToShort(true); break;
                        case 24: ip = ip.convertToRGB(); break;
                        case 32: ip = ip.convertToFloat(); break;
                    }
                }
                if (ip.getWidth() != imageWidth || ip.getHeight() != imageHeight)
                    ip = ip.resize(imageWidth, imageHeight);
                IJ.redirectErrorMessages(false);
                if (imp2 != null)
                    imp2.setFileInfo(imp.getOriginalFileInfo());
                ip.setSliceNumber(n);
                return ip;
            }
            else
            {
                ImageProcessor ip = null;
                switch (getBitDepth())
                {
                    case 8: ip = new ByteProcessor(imageWidth, imageHeight); break;
                    case 16: ip = new ShortProcessor(imageWidth, imageHeight); break;
                    case 24: ip = new ColorProcessor(imageWidth, imageHeight); break;
                    case 32: ip = new FloatProcessor(imageWidth, imageHeight); break;
                }
                IJ.redirectErrorMessages(false);
                if (ip != null)
                    ip.setSliceNumber(n);
                return ip;
            }
        }

        /** Returns the number of images in this stack. */
        public override int size()
        {
            return getSize();
        }

        /** Returns the number of images in this stack. */
        public override int getSize()
        {
            return nImages;
        }

        /** Returns the name of the specified image. */
        public override string getSliceLabel(int n)
        {
            if (n < 1 || n > nImages)
                throw new ArgumentException("Argument out of range: " + n);
            if (labels[n - 1] != null)
                return labels[n - 1];
            else
                return Path.GetFileName(list[n - 1]);
        }

        public override int getWidth()
        {
            return imageWidth;
        }

        public override int getHeight()
        {
            return imageHeight;
        }

        public override void reduce(int factor)
        {
            if (factor < 2 || nImages / factor < 1)
                return;
            nImages = nImages / factor;
            for (int i = 0; i < nImages; i++)
            {
                list[i] = list[i * factor];
                labels[i] = labels[i * factor];
            }
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
            {
                imp.setSlice(1);
                imp.updateAndRepaintWindow();
            }
        }
    }
}
