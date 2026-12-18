using System;
using ImageK.Java;

namespace ImageK.Process
{
    /**
     * This class contains a C# implementation of ImageJ's Fast Hartley Transform (FHT).
     */
    public class FHT : FloatProcessor
    {
        private bool isFrequencyDomain;
        private int maxN;
        private float[] C;
        private float[] S;
        private int[] bitrev;
        private float[] tempArr;
        private new bool showProgress;

        /** Used by the FFT class. */
        public bool quadrantSwapNeeded;
        /** Used by the FFT class. */
        public ColorProcessor rgb;
        /** Used by the FFT class. */
        public int originalWidth;
        /** Used by the FFT class. */
        public int originalHeight;
        /** Used by the FFT class. */
        public int originalBitDepth;
        /** Used by the FFT class. */
        public ColorModel originalColorModel;
        /** Used by the FFT class. */
        public double powerSpectrumMean;

        public const int NO_WINDOW = 0, HAMMING = 1, HANN = 2, FLATTOP = 3;

        /** Constructs a FHT object from an ImageProcessor. Byte, short and RGB images
            are converted to float. Float images are duplicated. */
        public FHT(ImageProcessor ip)
            : this(ip, false)
        {
        }

        public FHT(ImageProcessor ip, bool isFrequencyDomain)
            : base(ip.getWidth(), ip.getHeight(), (float[])((ip is FloatProcessor) ? ip.duplicate().getPixels() : ip.convertToFloat().getPixels()), null)
        {
            this.isFrequencyDomain = isFrequencyDomain;
            maxN = getWidth();
            resetRoi();
        }

        public FHT()
            : base(8, 8)
        {
        }

        /** Returns true if this FHT contains a square image with a width that is a power of two. */
        public bool powerOf2Size()
        {
            int i = 2;
            while (i < width) i *= 2;
            return i == width && width == height;
        }

        /** Performs a forward transform, converting this image into the frequency domain. */
        public void transform()
        {
            transform(false);
        }

        /** Performs an inverse transform, converting this image into the space domain. */
        public void inverseTransform()
        {
            transform(true);
        }

        /** Calculates the Fourier amplitudes of an array, based on a 1D Fast Hartley Transform. */
        public float[] fourier1D(float[] data, int windowType)
        {
            int n = data.Length;
            int size = 2;
            while (size < n) size *= 2;
            float[] y = new float[size];
            Array.Copy(data, 0, y, 0, n);
            double sum = 0;
            if (windowType != NO_WINDOW)
            {
                for (int x = 0; x < n; x++)
                {
                    double z = (x + 0.5) * (2 * Math.PI / n);
                    double w;
                    if (windowType == HAMMING)
                        w = 0.54 - 0.46 * Math.Cos(z);
                    else if (windowType == HANN)
                        w = 1.0 - Math.Cos(z);
                    else if (windowType == FLATTOP)
                        w = 1.0 - 1.90796 * Math.Cos(z) + 1.07349 * Math.Cos(2 * z) - 0.18199 * Math.Cos(3 * z);
                    else
                        throw new ArgumentException("Invalid Fourier Window Type");
                    y[x] = (float)(y[x] * w);
                    sum += w;
                }
            }
            else
                sum = n;
            for (int x = 0; x < n; x++)
                y[x] = (float)(y[x] * (1.0 / sum));
            transform1D(y);
            float[] result = new float[size / 2];
            result[0] = (float)Math.Sqrt(y[0] * y[0]);
            for (int x = 1; x < size / 2; x++)
                result[x] = (float)Math.Sqrt(y[x] * y[x] + y[size - x] * y[size - x]);
            return result;
        }

        /** Performs an optimized 1D Fast Hartley Transform (FHT) of an array. */
        public void transform1D(float[] x)
        {
            int n = x.Length;
            if (S == null || n != maxN)
            {
                if (!isPowerOf2(n))
                    throw new ArgumentException("Not power of 2 length: " + n);
                maxN = n;
                initializeTables(n);
            }
            dfht3(x, 0, false, n);
        }

        /** Performs an inverse 1D Fast Hartley Transform (FHT) of an array. */
        public void inverseTransform1D(float[] fht)
        {
            int n = fht.Length;
            if (S == null || n != maxN)
            {
                if (!isPowerOf2(n))
                    throw new ArgumentException("Not power of 2 length: " + n);
                maxN = n;
                initializeTables(n);
            }
            dfht3(fht, 0, true, n);
        }

        private void transform(bool inverse)
        {
            if (!powerOf2Size())
                throw new ArgumentException("Image not power of 2 size or not square: " + width + "x" + height);
            setShowProgress(true);
            if (S == null || maxN != width)
            {
                maxN = width;
                initializeTables(maxN);
            }
            float[] fht = (float[])getPixels();
            rc2DFHT(fht, inverse, maxN);
            isFrequencyDomain = !inverse;
        }

        private void initializeTables(int maxN)
        {
            if (maxN > 0x40000000)
                throw new ArgumentException("Too large for FHT: " + maxN + " >2^30");
            makeSinCosTables(maxN);
            makeBitReverseTable(maxN);
            tempArr = new float[maxN];
        }

        private void makeSinCosTables(int maxN)
        {
            int n = maxN / 4;
            C = new float[n];
            S = new float[n];
            double theta = 0.0;
            double dTheta = 2.0 * Math.PI / maxN;
            for (int i = 0; i < n; i++)
            {
                C[i] = (float)Math.Cos(theta);
                S[i] = (float)Math.Sin(theta);
                theta += dTheta;
            }
        }

        private void makeBitReverseTable(int maxN)
        {
            bitrev = new int[maxN];
            int nLog2 = log2(maxN);
            for (int i = 0; i < maxN; i++)
                bitrev[i] = bitRevX(i, nLog2);
        }

        /** Performs a 2D FHT (Fast Hartley Transform). */
        public void rc2DFHT(float[] x, bool inverse, int maxN)
        {
            if (S == null || this.maxN != maxN)
            {
                this.maxN = maxN;
                initializeTables(maxN);
            }
            for (int row = 0; row < maxN; row++)
                dfht3(x, row * maxN, inverse, maxN);
            progress(0.4);
            transposeR(x, maxN);
            progress(0.5);
            for (int row = 0; row < maxN; row++)
                dfht3(x, row * maxN, inverse, maxN);
            progress(0.7);
            transposeR(x, maxN);
            progress(0.8);

            for (int row = 0; row <= maxN / 2; row++)
            {
                for (int col = 0; col <= maxN / 2; col++)
                {
                    int mRow = (maxN - row) % maxN;
                    int mCol = (maxN - col) % maxN;
                    float A = x[row * maxN + col];
                    float B = x[mRow * maxN + col];
                    float Cval = x[row * maxN + mCol];
                    float D = x[mRow * maxN + mCol];
                    float E = ((A + D) - (B + Cval)) / 2f;
                    x[row * maxN + col] = A - E;
                    x[mRow * maxN + col] = B + E;
                    x[row * maxN + mCol] = Cval + E;
                    x[mRow * maxN + mCol] = D - E;
                }
            }
            progress(0.95);
        }

        private void progress(double percent)
        {
            if (showProgress)
                IJ.showProgress(percent);
        }

        /** Performs an optimized 1D FHT of an array or part of an array. */
        public void dfht3(float[] x, int baseIdx, bool inverse, int maxN)
        {
            if (S == null || this.maxN != maxN)
            {
                this.maxN = maxN;
                initializeTables(maxN);
            }
            int Nlog2 = log2(maxN);
            BitRevRArr(x, baseIdx, Nlog2, maxN);
            int gpSize = 2;
            int numGps = maxN / 4;
            for (int gpNum = 0; gpNum < numGps; gpNum++)
            {
                int Ad1 = gpNum * 4;
                int Ad2 = Ad1 + 1;
                int Ad3 = Ad1 + gpSize;
                int Ad4 = Ad2 + gpSize;
                float rt1 = x[baseIdx + Ad1] + x[baseIdx + Ad2];
                float rt2 = x[baseIdx + Ad1] - x[baseIdx + Ad2];
                float rt3 = x[baseIdx + Ad3] + x[baseIdx + Ad4];
                float rt4 = x[baseIdx + Ad3] - x[baseIdx + Ad4];
                x[baseIdx + Ad1] = rt1 + rt3;
                x[baseIdx + Ad2] = rt2 + rt4;
                x[baseIdx + Ad3] = rt1 - rt3;
                x[baseIdx + Ad4] = rt2 - rt4;
            }

            if (Nlog2 > 2)
            {
                gpSize = 4;
                int numBfs = 2;
                numGps = numGps / 2;
                for (int stage = 2; stage < Nlog2; stage++)
                {
                    for (int gpNum = 0; gpNum < numGps; gpNum++)
                    {
                        int Ad0 = gpNum * gpSize * 2;
                        int Ad1 = Ad0;
                        int Ad2 = Ad1 + gpSize;
                        int Ad3 = Ad1 + gpSize / 2;
                        int Ad4 = Ad3 + gpSize;
                        float rt1 = x[baseIdx + Ad1];
                        x[baseIdx + Ad1] = x[baseIdx + Ad1] + x[baseIdx + Ad2];
                        x[baseIdx + Ad2] = rt1 - x[baseIdx + Ad2];
                        rt1 = x[baseIdx + Ad3];
                        x[baseIdx + Ad3] = x[baseIdx + Ad3] + x[baseIdx + Ad4];
                        x[baseIdx + Ad4] = rt1 - x[baseIdx + Ad4];
                        for (int bfNum = 1; bfNum < numBfs; bfNum++)
                        {
                            Ad1 = bfNum + Ad0;
                            Ad2 = Ad1 + gpSize;
                            Ad3 = gpSize - bfNum + Ad0;
                            Ad4 = Ad3 + gpSize;

                            int CSAd = bfNum * numGps;
                            rt1 = x[baseIdx + Ad2] * C[CSAd] + x[baseIdx + Ad4] * S[CSAd];
                            float rt2 = x[baseIdx + Ad4] * C[CSAd] - x[baseIdx + Ad2] * S[CSAd];

                            x[baseIdx + Ad2] = x[baseIdx + Ad1] - rt1;
                            x[baseIdx + Ad1] = x[baseIdx + Ad1] + rt1;
                            x[baseIdx + Ad4] = x[baseIdx + Ad3] + rt2;
                            x[baseIdx + Ad3] = x[baseIdx + Ad3] - rt2;
                        }
                    }
                    gpSize *= 2;
                    numBfs *= 2;
                    numGps = numGps / 2;
                }
            }

            if (inverse)
            {
                for (int i = 0; i < maxN; i++)
                    x[baseIdx + i] = x[baseIdx + i] / maxN;
            }
        }

        private static void transposeR(float[] x, int maxN)
        {
            for (int r = 0; r < maxN; r++)
            {
                for (int c = r + 1; c < maxN; c++)
                {
                    float rTemp = x[r * maxN + c];
                    x[r * maxN + c] = x[c * maxN + r];
                    x[c * maxN + r] = rTemp;
                }
            }
        }

        private static int log2(int x)
        {
            int count = 31;
            while (count > 0 && !btst(x, count))
                count--;
            return count;
        }

        private static bool btst(int x, int bit)
        {
            return (x & (1 << bit)) != 0;
        }

        private void BitRevRArr(float[] x, int baseIdx, int bitlen, int maxN)
        {
            for (int i = 0; i < maxN; i++)
                tempArr[i] = x[baseIdx + bitrev[i]];
            for (int i = 0; i < maxN; i++)
                x[baseIdx + i] = tempArr[i];
        }

        private static int bitRevX(int x, int bitlen)
        {
            int temp = 0;
            for (int i = 0; i <= bitlen; i++)
            {
                if ((x & (1 << i)) != 0)
                    temp |= (1 << (bitlen - i - 1));
            }
            return temp;
        }

        /** Returns an 8-bit power spectrum, log-scaled to 1-254. */
        public ImageProcessor getPowerSpectrum()
        {
            if (!isFrequencyDomain)
                throw new ArgumentException("Frequency domain image required");
            float min = float.MaxValue;
            float max = float.Epsilon; // Java Float.MIN_VALUE is positive 1.4e-45f
            float[] fps = new float[maxN * maxN];
            byte[] ps = new byte[maxN * maxN];
            float[] fht = (float[])getPixels();

            for (int row = 0; row < maxN; row++)
            {
                fht2ps(row, maxN, fht, fps);
                int baseIdx = row * maxN;
                for (int col = 0; col < maxN; col++)
                {
                    float r = fps[baseIdx + col];
                    if (r < min) min = r;
                    if (r > max) max = r;
                }
            }

            max = (float)Math.Log(max);
            min = (float)Math.Log(min);
            if (float.IsNaN(min) || float.IsInfinity(min) || max - min > 50f)
                min = max - 50f;
            float scale = (max > min) ? (float)(253.999 / (max - min)) : 0f;

            for (int row = 0; row < maxN; row++)
            {
                int baseIdx = row * maxN;
                for (int col = 0; col < maxN; col++)
                {
                    float r = fps[baseIdx + col];
                    r = ((float)Math.Log(r) - min) * scale;
                    if (float.IsNaN(r) || float.IsInfinity(r) || r < 0f)
                        r = 0f;
                    ps[baseIdx + col] = (byte)(r + 1f);
                }
            }
            ImageProcessor ip = new ByteProcessor(maxN, maxN, ps);
            swapQuadrants(ip);
            return ip;
        }

        /** Returns the unscaled 32-bit power spectrum. */
        public FloatProcessor getRawPowerSpectrum()
        {
            if (!isFrequencyDomain)
                throw new ArgumentException("Frequency domain image required");
            float[] fps = new float[maxN * maxN];
            float[] fht = (float[])getPixels();
            for (int row = 0; row < maxN; row++)
                fht2ps(row, maxN, fht, fps);
            return new FloatProcessor(maxN, maxN, fps);
        }

        private static void fht2ps(int row, int maxN, float[] fht, float[] ps)
        {
            int baseIdx = row * maxN;
            for (int c = 0; c < maxN; c++)
            {
                int l = ((maxN - row) % maxN) * maxN + (maxN - c) % maxN;
                ps[baseIdx + c] = (sqr(fht[baseIdx + c]) + sqr(fht[l])) / 2f;
            }
        }

        /** Converts this FHT to a complex Fourier transform and returns it as a two slice stack. */
        public ImageStack getComplexTransform()
        {
            if (!isFrequencyDomain)
                throw new ArgumentException("Frequency domain image required");
            float[] fht = (float[])getPixels();
            float[] re = new float[maxN * maxN];
            float[] im = new float[maxN * maxN];
            for (int i = 0; i < maxN; i++)
            {
                FHTreal(i, maxN, fht, re);
                FHTimag(i, maxN, fht, im);
            }
            swapQuadrants(new FloatProcessor(maxN, maxN, re));
            swapQuadrants(new FloatProcessor(maxN, maxN, im));
            ImageStack stack = new ImageStack(maxN, maxN);
            stack.addSlice("Real", re);
            stack.addSlice("Imaginary", im);
            return stack;
        }

        internal static void FHTreal(int row, int maxN, float[] fht, float[] real)
        {
            int baseIdx = row * maxN;
            int offs = ((maxN - row) % maxN) * maxN;
            for (int c = 0; c < maxN; c++)
                real[baseIdx + c] = (fht[baseIdx + c] + fht[offs + ((maxN - c) % maxN)]) * 0.5f;
        }

        internal static void FHTimag(int row, int maxN, float[] fht, float[] imag)
        {
            int baseIdx = row * maxN;
            int offs = ((maxN - row) % maxN) * maxN;
            for (int c = 0; c < maxN; c++)
                imag[baseIdx + c] = (-fht[baseIdx + c] + fht[offs + ((maxN - c) % maxN)]) * 0.5f;
        }

        internal ImageProcessor calculateAmplitude(float[] fht, int maxN)
        {
            float[] amp = new float[maxN * maxN];
            for (int row = 0; row < maxN; row++)
                amplitude(row, maxN, fht, amp);
            ImageProcessor ip = new FloatProcessor(maxN, maxN, amp, null);
            swapQuadrants(ip);
            return ip;
        }

        private static void amplitude(int row, int maxN, float[] fht, float[] amp)
        {
            int baseIdx = row * maxN;
            for (int c = 0; c < maxN; c++)
            {
                int l = ((maxN - row) % maxN) * maxN + (maxN - c) % maxN;
                amp[baseIdx + c] = (float)Math.Sqrt(sqr(fht[baseIdx + c]) + sqr(fht[l]));
            }
        }

        private static float sqr(float x) => x * x;

        /** Swap quadrants 1 and 3 and 2 and 4 of the specified ImageProcessor. */
        public void swapQuadrants(ImageProcessor ip)
        {
            swapQuadrantsStatic(ip);
        }

        public static void swapQuadrantsStatic(ImageProcessor ip)
        {
            int size = ip.getWidth() / 2;
            ip.setRoi(size, 0, size, size);
            ImageProcessor t1 = ip.crop();
            ip.setRoi(0, size, size, size);
            ImageProcessor t2 = ip.crop();
            ip.insert(t1, 0, size);
            ip.insert(t2, size, 0);
            ip.setRoi(0, 0, size, size);
            t1 = ip.crop();
            ip.setRoi(size, size, size, size);
            t2 = ip.crop();
            ip.insert(t1, size, size);
            ip.insert(t2, 0, 0);
            ip.resetRoi();
        }

        /** Swap quadrants 1 and 3 and 2 and 4 of the image contained in this FHT. */
        public void swapQuadrants()
        {
            swapQuadrants(this);
        }

        internal static void changeValues(ImageProcessor ip, int v1, int v2, int v3)
        {
            byte[] pixels = (byte[])ip.getPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                int v = pixels[i] & 255;
                if (v >= v1 && v <= v2)
                    pixels[i] = (byte)v3;
            }
        }

        /** Returns the image resulting from point-by-point Hartley multiplication. */
        public FHT multiply(FHT fht)
        {
            return multiply(fht, false);
        }

        /** Returns the image resulting from point-by-point Hartley conjugate multiplication. */
        public FHT conjugateMultiply(FHT fht)
        {
            return multiply(fht, true);
        }

        internal FHT multiply(FHT fht, bool conjugate)
        {
            float[] h1 = (float[])getPixels();
            float[] h2 = (float[])fht.getPixels();
            float[] tmp = new float[maxN * maxN];
            for (int r = 0; r < maxN; r++)
            {
                int rowMod = (maxN - r) % maxN;
                for (int c = 0; c < maxN; c++)
                {
                    int colMod = (maxN - c) % maxN;
                    double h2e = (h2[r * maxN + c] + h2[rowMod * maxN + colMod]) / 2.0;
                    double h2o = (h2[r * maxN + c] - h2[rowMod * maxN + colMod]) / 2.0;
                    if (conjugate)
                        tmp[r * maxN + c] = (float)(h1[r * maxN + c] * h2e - h1[rowMod * maxN + colMod] * h2o);
                    else
                        tmp[r * maxN + c] = (float)(h1[r * maxN + c] * h2e + h1[rowMod * maxN + colMod] * h2o);
                }
            }
            FHT fht2 = new FHT(new FloatProcessor(maxN, maxN, tmp, null));
            fht2.isFrequencyDomain = true;
            return fht2;
        }

        /** Returns the image resulting from point-by-point Hartley division. */
        public FHT divide(FHT fht)
        {
            float[] h1 = (float[])getPixels();
            float[] h2 = (float[])fht.getPixels();
            float[] outArr = new float[maxN * maxN];
            for (int r = 0; r < maxN; r++)
            {
                int rowMod = (maxN - r) % maxN;
                for (int c = 0; c < maxN; c++)
                {
                    int colMod = (maxN - c) % maxN;
                    double mag = h2[r * maxN + c] * h2[r * maxN + c] + h2[rowMod * maxN + colMod] * h2[rowMod * maxN + colMod];
                    if (mag < 1e-20)
                        mag = 1e-20;
                    double h2e = h2[r * maxN + c] + h2[rowMod * maxN + colMod];
                    double h2o = h2[r * maxN + c] - h2[rowMod * maxN + colMod];
                    double tmp = h1[r * maxN + c] * h2e - h1[rowMod * maxN + colMod] * h2o;
                    outArr[r * maxN + c] = (float)(tmp / mag);
                }
            }
            FHT fht2 = new FHT(new FloatProcessor(maxN, maxN, outArr, null));
            fht2.isFrequencyDomain = true;
            return fht2;
        }

        /** Enables/disables display of the progress bar during transforms. */
        public void setShowProgress(bool showProgress)
        {
            this.showProgress = showProgress;
        }

        /** Returns a clone of this FHT. */
        public FHT getCopy()
        {
            ImageProcessor ip = base.duplicate();
            FHT fht = new FHT(ip);
            fht.isFrequencyDomain = isFrequencyDomain;
            fht.quadrantSwapNeeded = quadrantSwapNeeded;
            fht.rgb = rgb;
            fht.originalWidth = originalWidth;
            fht.originalHeight = originalHeight;
            fht.originalBitDepth = originalBitDepth;
            fht.originalColorModel = originalColorModel;
            fht.powerSpectrumMean = powerSpectrumMean;
            return fht;
        }

        public static bool isPowerOf2(int n)
        {
            int i = 2;
            while (i < n) i *= 2;
            return i == n;
        }

        public new string toString()
        {
            return "FHT, " + getWidth() + "x" + getHeight() + ", fd=" + isFrequencyDomain;
        }

        public override string ToString() => toString();
    }
}
