using System;
using System.Drawing;
using ImageK.Java;

namespace ImageK.Process
{
    /** Converts an RGB image to 8-bit index color using Heckbert's median-cut
        color quantization algorithm. */
    public class MedianCut
    {
        static readonly int MAXCOLORS = 256;    // maximum # of output colors (max 256)
        static readonly int HSIZE = 32768;      // size of image histogram
        private int[] hist;                     // RGB histogram and reverse color lookup table
        private int[] histPtr;                  // points to colors in "hist"
        private byte[] inverseMap;              // color table entry for each histogram bin
        private long[] sumOffsetR, sumOffsetG, sumOffsetB;
        private Cube[] list;                    // list of cubes
        private int[] pixels32;                 // input pixels in 3x8-bit rgb format
        private int width, height;
        private IndexColorModel cm;

        public MedianCut(int[] pixels, int width, int height)
        {
            pixels32 = pixels;
            this.width = width;
            this.height = height;

            IJ.showProgress(0.3);
            IJ.ShowStatus("Building 32x32x32 RGB histogram");
            hist = new int[HSIZE];
            sumOffsetR = new long[HSIZE];
            sumOffsetG = new long[HSIZE];
            sumOffsetB = new long[HSIZE];
            for (int i = 0; i < width * height; i++)
            {
                int c = pixels32[i];
                int r = (c & 0xff0000) >> 16;
                int g = (c & 0x00ff00) >> 8;
                int b = (c & 0x0000ff);
                int c15 = bgr15(r, g, b);
                hist[c15]++;
                sumOffsetR[c15] += r - ((r >> 3) << 3);
                sumOffsetG[c15] += g - ((g >> 3) << 3);
                sumOffsetB[c15] += b - ((b >> 3) << 3);
            }
        }

        public MedianCut(ColorProcessor ip) : this((int[])ip.getPixels(), ip.getWidth(), ip.getHeight())
        {
        }

        int getColorCount()
        {
            int count = 0;
            for (int i = 0; i < HSIZE; i++)
                if (hist[i] > 0) count++;
            return count;
        }

        Color getModalColor()
        {
            int max = 0;
            int c = 0;
            for (int i = 0; i < HSIZE; i++)
            {
                if (hist[i] > max)
                {
                    max = hist[i];
                    c = i;
                }
            }
            return Color.FromArgb(red(c), green(c), blue(c));
        }

        private static int bgr15(int r, int g, int b)
        {
            int r5 = r >> 3, g5 = g >> 3, b5 = b >> 3;
            return (b5 << 10) | (g5 << 5) | r5;
        }

        private static int bgr15(int c)
        {
            int r = (c & 0xf80000) >> 19;
            int g = (c & 0xf800) >> 6;
            int b = (c & 0xf8) << 7;
            return b | g | r;
        }

        private int red(int x)
        {
            return (x & 31) << 3;
        }

        private int green(int x)
        {
            return (x >> 2) & 0xf8;
        }

        private int blue(int x)
        {
            return (x >> 7) & 0xf8;
        }

        public Image convert(int maxcubes)
        {
            ImageProcessor ip = convertToByte(maxcubes);
            return ip.createImage();
        }

        /** This is a version of convert that returns a ByteProcessor. */
        public ImageProcessor convertToByte(int maxcubes)
        {
            if (maxcubes < 2) maxcubes = 2;
            if (maxcubes > MAXCOLORS) maxcubes = MAXCOLORS;
            int lr, lg, lb;
            int i, median, color;
            int count;
            int k, level, ncubes, splitpos;
            int longdim = 0;
            Cube cube, cubeA, cubeB;

            IJ.ShowStatus("Median cut");
            list = new Cube[MAXCOLORS];
            histPtr = new int[HSIZE];
            ncubes = 0;
            cube = new Cube();
            for (i = 0, color = 0; i <= HSIZE - 1; i++)
            {
                if (hist[i] != 0)
                {
                    histPtr[color++] = i;
                    cube.count = cube.count + hist[i];
                }
            }
            cube.lower = 0;
            cube.upper = color - 1;
            cube.level = 0;
            Shrink(cube);
            list[ncubes++] = cube;

            while (ncubes < maxcubes)
            {
                level = 255;
                splitpos = -1;
                for (k = 0; k <= ncubes - 1; k++)
                {
                    if (list[k].lower == list[k].upper)
                        ; // single color; cannot be split
                    else if (list[k].level < level)
                    {
                        level = list[k].level;
                        splitpos = k;
                    }
                }
                if (splitpos == -1)
                    break;

                cube = list[splitpos];
                lr = cube.rmax - cube.rmin;
                lg = cube.gmax - cube.gmin;
                lb = cube.bmax - cube.bmin;
                if (lr >= lg && lr >= lb) longdim = 0;
                if (lg >= lr && lg >= lb) longdim = 1;
                if (lb >= lr && lb >= lg) longdim = 2;

                reorderColors(histPtr, cube.lower, cube.upper, longdim);
                quickSort(histPtr, cube.lower, cube.upper);
                restoreColorOrder(histPtr, cube.lower, cube.upper, longdim);

                count = 0;
                for (i = cube.lower; i <= cube.upper - 1; i++)
                {
                    if (count >= cube.count / 2) break;
                    color = histPtr[i];
                    count = count + hist[color];
                }
                median = i;

                cubeA = new Cube();
                cubeA.lower = cube.lower;
                cubeA.upper = median - 1;
                cubeA.count = count;
                cubeA.level = cube.level + 1;
                Shrink(cubeA);
                list[splitpos] = cubeA;

                cubeB = new Cube();
                cubeB.lower = median;
                cubeB.upper = cube.upper;
                cubeB.count = cube.count - count;
                cubeB.level = cube.level + 1;
                Shrink(cubeB);
                list[ncubes++] = cubeB;
                if (ncubes % 15 == 0)
                    IJ.showProgress(0.3 + (0.6 * ncubes) / maxcubes);
            }

            IJ.showProgress(0.9);
            makeInverseMap(ncubes);
            IJ.showProgress(0.95);
            return makeImage();
        }

        void Shrink(Cube cube)
        {
            int r, g, b;
            int color;
            int rmin = 255, rmax = 0;
            int gmin = 255, gmax = 0;
            int bmin = 255, bmax = 0;
            for (int i = cube.lower; i <= cube.upper; i++)
            {
                color = histPtr[i];
                r = red(color);
                g = green(color);
                b = blue(color);
                if (r > rmax) rmax = r;
                if (r < rmin) rmin = r;
                if (g > gmax) gmax = g;
                if (g < gmin) gmin = g;
                if (b > bmax) bmax = b;
                if (b < bmin) bmin = b;
            }
            cube.rmin = rmin; cube.rmax = rmax;
            cube.gmin = gmin; cube.gmax = gmax;
            cube.bmin = bmin; cube.bmax = bmax;
        }

        void makeInverseMap(int ncubes)
        {
            byte[] rLUT = new byte[256];
            byte[] gLUT = new byte[256];
            byte[] bLUT = new byte[256];
            inverseMap = new byte[HSIZE];
            IJ.ShowStatus("Making inverse map");
            createInverseMap(ncubes, rLUT, gLUT, bLUT);
            for (int i = 0; i < 5; i++)
            {
                bool changes = improveInverseMap(ncubes, rLUT, gLUT, bLUT);
                if (!changes) break;
            }
            cm = new IndexColorModel(8, ncubes, rLUT, gLUT, bLUT);
        }

        void createInverseMap(int ncubes, byte[] rLUT, byte[] gLUT, byte[] bLUT)
        {
            for (int k = 0; k <= ncubes - 1; k++)
            {
                long rsum = 0, gsum = 0, bsum = 0;
                Cube cube = list[k];
                for (int i = cube.lower; i <= cube.upper; i++)
                {
                    int color15 = histPtr[i];
                    int r = red(color15);
                    rsum += r * (long)hist[color15] + sumOffsetR[color15];
                    int g = green(color15);
                    gsum += g * (long)hist[color15] + sumOffsetG[color15];
                    int b = blue(color15);
                    bsum += b * (long)hist[color15] + sumOffsetB[color15];
                }
                if (cube.count > 0)
                {
                    rLUT[k] = (byte)Math.Round(rsum / (double)cube.count, MidpointRounding.AwayFromZero);
                    gLUT[k] = (byte)Math.Round(gsum / (double)cube.count, MidpointRounding.AwayFromZero);
                    bLUT[k] = (byte)Math.Round(bsum / (double)cube.count, MidpointRounding.AwayFromZero);
                }
            }

            for (int k = 0; k <= ncubes - 1; k++)
            {
                Cube cube = list[k];
                for (int i = cube.lower; i <= cube.upper; i++)
                {
                    int color15 = histPtr[i];
                    inverseMap[color15] = (byte)k;
                }
            }
        }

        bool improveInverseMap(int ncubes, byte[] rLUT, byte[] gLUT, byte[] bLUT)
        {
            bool changes = false;
            bool[] colorChanged = new bool[ncubes];
            double[] distanceSqr = new double[HSIZE];
            for (int i = 0; i < hist.Length; i++)
            {
                if (hist[i] != 0)
                {
                    int nearestColor = -1;
                    double minDistanceSqr = double.MaxValue;
                    double rBin = red(i) + sumOffsetR[i] / (double)hist[i];
                    double gBin = green(i) + sumOffsetG[i] / (double)hist[i];
                    double bBin = blue(i) + sumOffsetB[i] / (double)hist[i];
                    for (int k = 0; k < ncubes; k++)
                    {
                        if (i == bgr15(rLUT[k] & 0xff, gLUT[k] & 0xff, bLUT[k] & 0xff))
                        {
                            minDistanceSqr = 0;
                            nearestColor = k;
                            inverseMap[i] = (byte)k;
                            break;
                        }
                        double dSqr = getDistanceSqr(rLUT[k] & 0xff, gLUT[k] & 0xff, bLUT[k] & 0xff, rBin, gBin, bBin);
                        if (dSqr < minDistanceSqr)
                        {
                            minDistanceSqr = dSqr;
                            nearestColor = k;
                        }
                    }
                    distanceSqr[i] = minDistanceSqr;
                    if (nearestColor != (inverseMap[i] & 0xff))
                    {
                        changes = true;
                        colorChanged[nearestColor] = true;
                        colorChanged[inverseMap[i] & 0xff] = true;
                        inverseMap[i] = (byte)nearestColor;
                    }
                }
            }
            if (changes)
            {
                bool[] unused = new bool[ncubes];
                long[] rsum = new long[ncubes];
                long[] gsum = new long[ncubes];
                long[] bsum = new long[ncubes];
                int[] nPxl = new int[ncubes];
                for (int i = 0; i < hist.Length; i++)
                {
                    int k = inverseMap[i] & 0xff;
                    if (colorChanged[k])
                    {
                        rsum[k] += red(i) * (long)hist[i] + sumOffsetR[i];
                        gsum[k] += green(i) * (long)hist[i] + sumOffsetG[i];
                        bsum[k] += blue(i) * (long)hist[i] + sumOffsetB[i];
                        nPxl[k] += hist[i];
                    }
                }
                for (int k = 0; k <= ncubes - 1; k++)
                {
                    if (colorChanged[k])
                    {
                        if (nPxl[k] > 0)
                        {
                            rLUT[k] = (byte)Math.Round(rsum[k] / (double)nPxl[k], MidpointRounding.AwayFromZero);
                            gLUT[k] = (byte)Math.Round(gsum[k] / (double)nPxl[k], MidpointRounding.AwayFromZero);
                            bLUT[k] = (byte)Math.Round(bsum[k] / (double)nPxl[k], MidpointRounding.AwayFromZero);
                        }
                        else
                            unused[k] = true;
                    }
                }
                for (int k = 0; k <= ncubes - 1; k++)
                {
                    if (unused[k])
                    {
                        double worst = 0;
                        int iOfWorst = -1;
                        for (int i = 0; i < hist.Length; i++)
                        {
                            double badness = distanceSqr[i] * hist[i];
                            if (badness > worst)
                            {
                                worst = badness;
                                iOfWorst = i;
                            }
                        }
                        if (iOfWorst >= 0)
                        {
                            setColorToBinCentroid(iOfWorst, rLUT, gLUT, bLUT, k);
                            inverseMap[iOfWorst] = (byte)k;
                        }
                    }
                }
            }
            return changes;
        }

        void setColorToBinCentroid(int histIndex, byte[] rLUT, byte[] gLUT, byte[] bLUT, int lutIndex)
        {
            rLUT[lutIndex] = (byte)Math.Round(red(histIndex) + sumOffsetR[histIndex] * (1.0 / hist[histIndex]), MidpointRounding.AwayFromZero);
            gLUT[lutIndex] = (byte)Math.Round(green(histIndex) + sumOffsetG[histIndex] * (1.0 / hist[histIndex]), MidpointRounding.AwayFromZero);
            bLUT[lutIndex] = (byte)Math.Round(blue(histIndex) + sumOffsetB[histIndex] * (1.0 / hist[histIndex]), MidpointRounding.AwayFromZero);
        }

        static double getDistanceSqr(double r1, double g1, double b1, double r2, double g2, double b2)
        {
            return (r2 - r1) * (r2 - r1) + (g2 - g1) * (g2 - g1) + (b2 - b1) * (b2 - b1);
        }

        void reorderColors(int[] a, int lo, int hi, int longDim)
        {
            int c, r, g, b;
            switch (longDim)
            {
                case 0: // red
                    for (int i = lo; i <= hi; i++)
                    {
                        c = a[i];
                        r = c & 31;
                        a[i] = (r << 10) | (c >> 5);
                    }
                    break;
                case 1: // green
                    for (int i = lo; i <= hi; i++)
                    {
                        c = a[i];
                        r = c & 31;
                        g = (c >> 5) & 31;
                        b = c >> 10;
                        a[i] = (g << 10) | (b << 5) | r;
                    }
                    break;
                case 2: // blue
                    break;
            }
        }

        void restoreColorOrder(int[] a, int lo, int hi, int longDim)
        {
            int c, r, g, b;
            switch (longDim)
            {
                case 0: // red
                    for (int i = lo; i <= hi; i++)
                    {
                        c = a[i];
                        r = c >> 10;
                        a[i] = ((c & 1023) << 5) | r;
                    }
                    break;
                case 1: // green
                    for (int i = lo; i <= hi; i++)
                    {
                        c = a[i];
                        r = c & 31;
                        g = c >> 10;
                        b = (c >> 5) & 31;
                        a[i] = (b << 10) | (g << 5) | r;
                    }
                    break;
                case 2: // blue
                    break;
            }
        }

        void quickSort(int[] a, int lo0, int hi0)
        {
            int lo = lo0;
            int hi = hi0;
            int mid, t;

            if (hi0 > lo0)
            {
                mid = a[(lo0 + hi0) / 2];
                while (lo <= hi)
                {
                    while ((lo < hi0) && (a[lo] < mid))
                        ++lo;
                    while ((hi > lo0) && (a[hi] > mid))
                        --hi;
                    if (lo <= hi)
                    {
                        t = a[lo];
                        a[lo] = a[hi];
                        a[hi] = t;
                        ++lo;
                        --hi;
                    }
                }
                if (lo0 < hi)
                    quickSort(a, lo0, hi);
                if (lo < hi0)
                    quickSort(a, lo, hi0);
            }
        }

        ImageProcessor makeImage()
        {
            IJ.ShowStatus("Creating 8-bit image");
            byte[] pixels8 = new byte[width * height];
            for (int i = 0; i < width * height; i++)
            {
                int color16 = bgr15(pixels32[i]);
                pixels8[i] = inverseMap[color16];
            }
            ImageProcessor ip = new ByteProcessor(width, height, pixels8, cm);
            IJ.showProgress(1.0);
            return ip;
        }
    }

    internal class Cube
    {
        internal int lower;
        internal int upper;
        internal int count;
        internal int level;
        internal int rmin, rmax;
        internal int gmin, gmax;
        internal int bmin, bmax;
    }
}
