using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ImageK.Java;

namespace ImageK.Process
{
    /** This is an extended ColorProcessor that supports signed 32-bit int images. */
    public class IntProcessor : ColorProcessor
    {
        private byte[]? pixels8;
        private new bool minMaxSet;

        /** Creates a blank IntProcessor with the specified dimensions. */
        public IntProcessor(int width, int height)
            : this(width, height, new int[width * height])
        {
        }

        /** Creates an IntProcessor from a pixel array. */
        public IntProcessor(int width, int height, int[] pixels)
            : base(width, height, pixels)
        {
            makeDefaultColorModel();
        }

        /** Create an 8-bit image by scaling pixels in the range min-max to 0-255. */
        public override Image createImage()
        {
            if (!minMaxSet)
                findMinAndMax();
            bool firstTime = pixels8 == null;
            bool thresholding = minThreshold != NO_THRESHOLD && lutUpdateMode < NO_LUT_UPDATE;
            if (firstTime || !lutAnimation)
                create8BitImage(thresholding && lutUpdateMode == RED_LUT);
            if (cm == null)
                makeDefaultColorModel();
            if (thresholding && pixels8 != null)
            {
                int t1 = (int)minThreshold;
                int t2 = (int)maxThreshold;
                int size = width * height;
                if (lutUpdateMode == BLACK_AND_WHITE_LUT)
                {
                    for (int i = 0; i < size; i++)
                    {
                        int value = _pixels[i] & 0xffff;
                        pixels8[i] = (value >= t1 && value <= t2) ? (byte)255 : (byte)0;
                    }
                }
                else
                {
                    for (int i = 0; i < size; i++)
                    {
                        int value = _pixels[i] & 0xffff;
                        if (value >= t1 && value <= t2)
                            pixels8[i] = (byte)255;
                    }
                }
            }
            return createBufferedImage();
        }

        // creates 8-bit image by linearly scaling from int to 8-bits
        private byte[] create8BitImage(bool thresholding)
        {
            int size = width * height;
            if (pixels8 == null || pixels8.Length != size)
                pixels8 = new byte[size];
            double min2 = getMin();
            double max2 = getMax();
            double range = max2 - min2;
            double scale = range > 0 ? 255.0 / range : 0.0;
            int maxValue = thresholding ? 254 : 255;
            for (int i = 0; i < size; i++)
            {
                double value = _pixels[i] - min2;
                if (value < 0.0) value = 0.0;
                int ivalue = (int)(value * scale + 0.5);
                if (ivalue > maxValue) ivalue = maxValue;
                pixels8[i] = (byte)ivalue;
            }
            return pixels8;
        }

        public override byte[] create8BitImage()
        {
            return create8BitImage(false);
        }

        private Image createBufferedImage()
        {
            byte[] p8 = pixels8 ?? create8BitImage(false);
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format8bppIndexed);
            ColorPalette pal = bmp.Palette;
            if (cm is IndexColorModel icm)
            {
                int mapSize = Math.Min(256, icm.getMapSize());
                for (int i = 0; i < mapSize; i++)
                    pal.Entries[i] = Color.FromArgb(255, icm.getRed(i), icm.getGreen(i), icm.getBlue(i));
            }
            else
            {
                for (int i = 0; i < 256; i++)
                    pal.Entries[i] = Color.FromArgb(255, i, i, i);
            }
            bmp.Palette = pal;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                int stride = data.Stride;
                for (int y = 0; y < height; y++)
                    Marshal.Copy(p8, y * width, IntPtr.Add(data.Scan0, y * stride), width);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            lutAnimation = false;
            return bmp;
        }

        /** Returns this image as an 8-bit Bitmap. */
        public Bitmap getBufferedImage()
        {
            return (Bitmap)createImage();
        }

        public override void setColorModel(ColorModel cm)
        {
            if (cm != null && !(cm is IndexColorModel))
                throw new ArgumentException("IndexColorModel required");
            if (cm is LUT lut)
                cm = lut.getColorModel();
            this.cm = cm;
            baseCM = null;
            rLUT1 = rLUT2 = null;
            inversionTested = false;
            minThreshold = NO_THRESHOLD;
        }

        public override float getPixelValue(int x, int y)
        {
            if (x >= 0 && x < width && y >= 0 && y < height)
                return _pixels[y * width + x];
            return float.NaN;
        }

        /** Returns the number of channels (1). */
        public override int getNChannels()
        {
            return 1;
        }

        public void findMinAndMax()
        {
            int size = width * height;
            if (size == 0)
            {
                min = 0;
                max = 0;
                minMaxSet = true;
                return;
            }
            int minVal = _pixels[0];
            int maxVal = _pixels[0];
            for (int i = 1; i < size; i++)
            {
                int value = _pixels[i];
                if (value < minVal)
                    minVal = value;
                else if (value > maxVal)
                    maxVal = value;
            }
            this.min = minVal;
            this.max = maxVal;
            minMaxSet = true;
        }

        public override double getMin()
        {
            if (!minMaxSet)
                findMinAndMax();
            return min;
        }

        public override double getMax()
        {
            if (!minMaxSet)
                findMinAndMax();
            return max;
        }

        public override void resetMinAndMax()
        {
            findMinAndMax();
            resetThreshold();
        }

        public override void setMinAndMax(double minimum, double maximum)
        {
            setMinAndMax(minimum, maximum, 7);
        }

        public override void setMinAndMax(double minimum, double maximum, int channels)
        {
            min = (int)minimum;
            max = (int)maximum;
            minMaxSet = true;
            resetThreshold();
        }
    }
}
