using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Plugin;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** This plugin implements the Mean, Minimum, Maximum, Variance, Median,
     *  Remove Outliers, Remove NaNs, Despeckle and Top Hat commands.
     */
    public class RankFilters : BasePlugInFilter, ExtendedPlugInFilter, DialogListener
    {
        public const int MEAN = 0, MIN = 1, MAX = 2, VARIANCE = 3, MEDIAN = 4, OUTLIERS = 5, DESPECKLE = 6, REMOVE_NAN = 7,
            OPEN = 8, CLOSE = 9, TOP_HAT = 10;
        public const int BRIGHT_OUTLIERS = 0, DARK_OUTLIERS = 1;
        private static readonly string[] outlierStrings = { "Bright", "Dark" };
        private const int HIGHEST_FILTER = TOP_HAT;

        private int filterType;
        private double radius;
        private double threshold = 50.0;
        private int whichOutliers;
        private bool lightBackground = Prefs.get("bs.background", true);
        private bool dontSubtract;

        private static readonly double[] lastRadius = new double[HIGHEST_FILTER + 1];
        private static double lastThreshold = 50.0;
        private static int lastWhichOutliers = BRIGHT_OUTLIERS;
        private static bool lastLightBackground = false;
        private static bool lastDontSubtract = false;

        int flags = DOES_ALL | SUPPORTS_MASKING | ExtendedPlugInFilter.Constants.KEEP_PREVIEW;
        private ImagePlus imp;
        private int nPasses = 1;
        private PlugInFilterRunner pfr;
        private int pass;
        private bool previewing = false;

        private bool isMultiStepFilter(int type)
        {
            return type >= OPEN && type <= TOP_HAT;
        }

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            arg = arg ?? "";
            if (arg.Equals("mean"))
                filterType = MEAN;
            else if (arg.Equals("min"))
                filterType = MIN;
            else if (arg.Equals("max"))
                filterType = MAX;
            else if (arg.Equals("variance"))
            {
                filterType = VARIANCE;
                flags |= FINAL_PROCESSING;
            }
            else if (arg.Equals("median"))
                filterType = MEDIAN;
            else if (arg.Equals("outliers"))
                filterType = OUTLIERS;
            else if (arg.Equals("despeckle"))
                filterType = DESPECKLE;
            else if (arg.Equals("tophat"))
                filterType = TOP_HAT;
            else if (arg.Equals("nan"))
            {
                filterType = REMOVE_NAN;
                if (imp != null && imp.getBitDepth() != 32)
                {
                    IJ.error("RankFilters", "\"Remove NaNs\" requires a 32-bit image");
                    return DONE;
                }
            }
            else if (arg.Equals("final"))
            {
                if (imp != null)
                    setDisplayRange(imp.getProcessor());
                return DONE;
            }
            else if (arg.Equals("masks"))
            {
                showMasks();
                return DONE;
            }
            else
            {
                IJ.error("RankFilters", "Argument missing or undefined: " + arg);
                return DONE;
            }
            if (isMultiStepFilter(filterType) && imp != null)
            {
                Roi roi = imp.getRoi();
                Rectangle full = new Rectangle(0, 0, imp.getWidth(), imp.getHeight());
                if (roi != null && !roi.getBounds().Contains(full))
                    flags |= SNAPSHOT;
            }
            return flags;
        }

        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr)
        {
            if (filterType == DESPECKLE)
            {
                filterType = MEDIAN;
                radius = 1.0;
            }
            else
            {
                GenericDialog gd = GUI.newNonBlockingDialog(command, imp);
                radius = lastRadius[filterType] <= 0 ? 2.0 : lastRadius[filterType];
                if (filterType != OUTLIERS)
                {
                    gd.addNumericField("Radius:", radius, 1);
                }
                if (filterType == OUTLIERS)
                {
                    gd.addSlider("Radius:", 0.5, 25, radius, 0.5);
                    double maxValue = lastThreshold * 2;
                    ImageStatistics stats = imp.getRawStatistics();
                    if (stats.stdDev > maxValue)
                        maxValue = stats.stdDev;
                    gd.addSlider("Threshold:", 0, maxValue, lastThreshold);
                    gd.addChoice("Which outliers:", outlierStrings, outlierStrings[lastWhichOutliers]);
                }
                else if (filterType == TOP_HAT)
                {
                    gd.addCheckbox("Light Background", lastLightBackground);
                    gd.addCheckbox("Don't subtract (grayscale open)", lastDontSubtract);
                }
                gd.addPreviewCheckbox(pfr);
                gd.addDialogListener(this);
                previewing = true;
                gd.showDialog();
                previewing = false;
                if (gd.wasCanceled()) return DONE;
                IJ.register(typeof(RankFilters));
                if (Macro.GetOptions() == null)
                {
                    lastRadius[filterType] = radius;
                    if (filterType == OUTLIERS)
                    {
                        lastThreshold = threshold;
                        lastWhichOutliers = whichOutliers;
                    }
                    else if (filterType == TOP_HAT)
                    {
                        lastLightBackground = lightBackground;
                        lastDontSubtract = dontSubtract;
                    }
                }
            }
            this.pfr = pfr;
            flags = IJ.setupDialog(imp, flags);
            if ((flags & DOES_STACKS) != 0)
                flags |= PARALLELIZE_STACKS;
            return flags;
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            radius = gd.getNextNumber();
            if (filterType == OUTLIERS)
            {
                threshold = gd.getNextNumber();
                whichOutliers = gd.getNextChoiceIndex();
                if (whichOutliers < 0) whichOutliers = 0;
            }
            else if (filterType == TOP_HAT || filterType == OPEN || filterType == CLOSE)
            {
                lightBackground = gd.getNextBoolean();
                dontSubtract = gd.getNextBoolean();
            }
            int maxRadius = (filterType == MEDIAN || filterType == OUTLIERS || filterType == REMOVE_NAN) ? 100 : 1000;
            if (gd.invalidNumber() || radius < 0 || radius > maxRadius || (filterType == OUTLIERS && threshold < 0))
                return false;
            if (filterType == TOP_HAT)
            {
                if (dontSubtract)
                    flags &= ~FINAL_PROCESSING;
                else
                    flags |= FINAL_PROCESSING;
            }
            return true;
        }

        public override void run(ImageProcessor ip)
        {
            rank(ip, radius, filterType, whichOutliers, (float)threshold, lightBackground, dontSubtract);
            if (IJ.escapePressed())
                ip.reset();
            else if (previewing && (flags & FINAL_PROCESSING) != 0)
                setDisplayRange(ip);
        }

        public void rank(ImageProcessor ip, double radius, int filterType)
        {
            rank(ip, radius, filterType, 0, 50f);
        }

        public void rank(ImageProcessor ip, double radius, int filterType, int whichOutliers, float threshold)
        {
            rank(ip, radius, filterType, whichOutliers, threshold, false, false);
        }

        public void rank(ImageProcessor ip, double radius, int filterType, int whichOutliers, float threshold, bool lightBackground, bool dontSubtract)
        {
            Rectangle roi = ip.getRoi();
            ImageProcessor mask = ip.getMask();
            Rectangle roi1 = Rectangle.Empty;
            int[] lineRadii = makeLineRadii(radius);

            bool snapshotRequired = (filterType == TOP_HAT && !dontSubtract) ||
                (isMultiStepFilter(filterType) && (roi.Width != ip.getWidth() || roi.Height != ip.getHeight()));
            if (snapshotRequired && ip.getSnapshotPixels() == null)
                ip.snapshot();

            float minMaxOutliersSign = filterType == MIN || filterType == OPEN ? -1f : 1f;
            if (filterType == OUTLIERS)
                minMaxOutliersSign = (ip.isInvertedLut() == (whichOutliers == DARK_OUTLIERS)) ? -1f : 1f;

            if (filterType == TOP_HAT)
            {
                bool invertedLut = ip.isInvertedLut();
                bool invert = (invertedLut && !lightBackground) || (!invertedLut && lightBackground);
                minMaxOutliersSign = invert ? 1f : -1f;
            }

            ImageProcessor snapIp = null;
            FloatProcessor fp = null, snapFp = null;
            bool isImagePart = (roi.Width < ip.getWidth()) || (roi.Height < ip.getHeight());
            bool aborted = false;
            if (filterType == TOP_HAT && !dontSubtract)
            {
                snapIp = ip.createProcessor(ip.getWidth(), ip.getHeight());
                snapIp.setPixels(ip.getSnapshotPixels());
            }
            for (int ch = 0; ch < ip.getNChannels(); ch++)
            {
                int filterType1 = filterType;
                if (isMultiStepFilter(filterType))
                {
                    filterType1 = (minMaxOutliersSign == -1f) ? MIN : MAX;
                    if (isImagePart)
                    {
                        int kRad = kRadius(lineRadii);
                        int kH = kHeight(lineRadii);
                        Rectangle roiClone = roi;
                        roiClone.Inflate(kRad, kH / 2);
                        roi1 = Rectangle.Intersect(roiClone, new Rectangle(0, 0, ip.getWidth(), ip.getHeight()));
                        ip.setRoi(roi1);
                    }
                }
                doFilteringSingleThread(ip, lineRadii, filterType1, minMaxOutliersSign, threshold, ch, ref aborted);
                if (isMultiStepFilter(filterType))
                {
                    ip.setRoi(roi);
                    ip.setMask(mask);
                    if (aborted) break;
                    int filterType2 = (minMaxOutliersSign == -1f) ? MAX : MIN;
                    doFilteringSingleThread(ip, lineRadii, filterType2, -minMaxOutliersSign, threshold, ch, ref aborted);
                    if (isImagePart)
                        resetRoiBoundary(ip, roi, roi1);
                }
                if (aborted) break;

                if (filterType == TOP_HAT && !dontSubtract)
                {
                    float offset = 0f;
                    if (minMaxOutliersSign == 1f && !(ip is FloatProcessor))
                        offset = ip is ShortProcessor ? 65535f : 255f;
                    fp = ip.toFloat(ch, fp);
                    snapFp = snapIp.toFloat(ch, snapFp);
                    float[] pixels = (float[])fp.getPixels();
                    float[] snapPixels = (float[])snapFp.getPixels();
                    int width = ip.getWidth();
                    for (int y = roi.Y; y < roi.Y + roi.Height; y++)
                        for (int ix = 0, p = y * width + roi.X; ix < roi.Width; ix++, p++)
                            pixels[p] = snapPixels[p] - pixels[p] + offset;
                    ip.setPixels(ch, fp);
                }
            }
        }

        // shortcut: single-threaded per slice (parallelized across stacks via PARALLELIZE_STACKS); upgrade to shared stripe ring-buffer only if single huge slice latency requires it
        private void doFilteringSingleThread(ImageProcessor ip, int[] lineRadii, int filterType,
            float minMaxOutliersSign, float threshold, int colorChannel, ref bool aborted)
        {
            Rectangle roi = ip.getRoi();
            if (roi.Width <= 0 || roi.Height <= 0)
                return;
            int width = ip.getWidth();
            int height = ip.getHeight();
            object pixels = ip.getPixels();

            int kH = kHeight(lineRadii);
            int kRad = kRadius(lineRadii);
            int kNPts = kNPoints(lineRadii);
            int cacheWidth = roi.Width + 2 * kRad;
            int cacheHeight = kH;
            float[] cache = new float[cacheWidth * cacheHeight];
            int[] cachePointers = makeCachePointers(lineRadii, cacheWidth);

            int xmin = roi.X - kRad;
            int xmax = roi.X + roi.Width + kRad;
            int padLeft = xmin < 0 ? -xmin : 0;
            int padRight = xmax > width ? xmax - width : 0;
            int xminInside = xmin > 0 ? xmin : 0;
            int xmaxInside = xmax < width ? xmax : width;
            int widthInside = xmaxInside - xminInside;

            bool minOrMax = filterType == MIN || filterType == MAX;
            bool minOrMaxOrOutliers = minOrMax || filterType == OUTLIERS;
            bool sumFilter = filterType == MEAN || filterType == VARIANCE;
            bool medianFilter = filterType == MEDIAN || filterType == OUTLIERS;
            double[] sums = sumFilter ? new double[2] : null;
            float[] medianBuf1 = (medianFilter || filterType == REMOVE_NAN) ? new float[kNPts] : null;
            float[] medianBuf2 = (medianFilter || filterType == REMOVE_NAN) ? new float[kNPts] : null;
            bool smallKernel = kRad < 2;

            bool isFloat = pixels is float[];
            float maxValue = isFloat ? float.NaN : (ip is ShortProcessor ? 65535f : 255f);
            float[] values = isFloat ? (float[])pixels : new float[roi.Width];
            bool rgb = ip is ColorProcessor;

            long lastTime = Environment.TickCount64;
            int previousY = kH / 2 - cacheHeight;

            for (int y = roi.Y; y < roi.Y + roi.Height; y++)
            {
                long time = Environment.TickCount64;
                if (time - lastTime > 100)
                {
                    lastTime = time;
                    showProgress((y - roi.Y) / (double)roi.Height, rgb);
                    if (imp != null && IJ.escapePressed())
                    {
                        aborted = true;
                        return;
                    }
                }

                for (int i = 0; i < cachePointers.Length; i++)
                    cachePointers[i] = (cachePointers[i] + cacheWidth * (y - previousY)) % cache.Length;
                previousY = y;

                int yStartReading = y == roi.Y ? Math.Max(roi.Y - kH / 2, 0) : y + kH / 2;
                for (int yNew = yStartReading; yNew <= y + kH / 2; yNew++)
                {
                    readLineToCacheOrPad(pixels, width, height, roi.Y, xminInside, widthInside,
                        cache, cacheWidth, cacheHeight, padLeft, padRight, colorChannel, kH, yNew);
                }

                int cacheLineP = cacheWidth * (y % cacheHeight) + kRad;
                filterLine(values, width, cache, cachePointers, kNPts, cacheLineP, roi, y,
                    sums, medianBuf1, medianBuf2, minMaxOutliersSign, maxValue, isFloat, filterType,
                    smallKernel, sumFilter, minOrMax, minOrMaxOrOutliers, threshold);
                if (!isFloat)
                    writeLineToPixels(values, pixels, roi.X + y * width, roi.Width, colorChannel);
            }
            showProgress(1.0, rgb);
            pass++;
        }

        private void filterLine(float[] values, int width, float[] cache, int[] cachePointers, int kNPoints, int cacheLineP, Rectangle roi, int y,
            double[] sums, float[] medianBuf1, float[] medianBuf2, float minMaxOutliersSign, float maxValue, bool isFloat, int filterType,
            bool smallKernel, bool sumFilter, bool minOrMax, bool minOrMaxOrOutliers, float threshold)
        {
            int valuesP = isFloat ? roi.X + y * width : 0;
            float max = 0f;
            float median = float.IsNaN(cache[cacheLineP]) ? 0f : cache[cacheLineP];
            bool fullCalculation = true;
            for (int x = 0; x < roi.Width; x++, valuesP++)
            {
                if (fullCalculation)
                {
                    fullCalculation = smallKernel;
                    if (minOrMaxOrOutliers)
                        max = getAreaMax(cache, x, cachePointers, 0, -float.MaxValue, minMaxOutliersSign);
                    if (minOrMax)
                    {
                        values[valuesP] = max * minMaxOutliersSign;
                        continue;
                    }
                    else if (sumFilter)
                        getAreaSums(cache, x, cachePointers, sums);
                }
                else
                {
                    if (minOrMaxOrOutliers)
                    {
                        float newPointsMax = getSideMax(cache, x, cachePointers, true, minMaxOutliersSign);
                        if (newPointsMax >= max)
                        {
                            max = newPointsMax;
                        }
                        else
                        {
                            float removedPointsMax = getSideMax(cache, x, cachePointers, false, minMaxOutliersSign);
                            if (removedPointsMax >= max)
                                max = getAreaMax(cache, x, cachePointers, 1, newPointsMax, minMaxOutliersSign);
                        }
                        if (minOrMax)
                        {
                            values[valuesP] = max * minMaxOutliersSign;
                            continue;
                        }
                    }
                    else if (sumFilter)
                    {
                        addSideSums(cache, x, cachePointers, sums);
                        if (double.IsNaN(sums[0]))
                            fullCalculation = true;
                    }
                }
                if (sumFilter)
                {
                    if (filterType == MEAN)
                        values[valuesP] = (float)(sums[0] / kNPoints);
                    else
                    {
                        float value = (float)((sums[1] - sums[0] * sums[0] / kNPoints) / kNPoints);
                        if (value > maxValue) value = maxValue;
                        if (value < 0) value = 0;
                        values[valuesP] = value;
                    }
                }
                else if (filterType == MEDIAN)
                {
                    if (isFloat)
                    {
                        median = float.IsNaN(values[valuesP]) ? float.NaN : values[valuesP];
                        median = getNaNAwareMedian(cache, x, cachePointers, medianBuf1, medianBuf2, kNPoints, median);
                    }
                    else
                        median = getMedian(cache, x, cachePointers, medianBuf1, medianBuf2, kNPoints, median);
                    values[valuesP] = median;
                }
                else if (filterType == OUTLIERS)
                {
                    float v = cache[cacheLineP + x];
                    if (v * minMaxOutliersSign + threshold < max)
                    {
                        median = getMedian(cache, x, cachePointers, medianBuf1, medianBuf2, kNPoints, median);
                        if (v * minMaxOutliersSign + threshold < median * minMaxOutliersSign)
                            v = median;
                    }
                    values[valuesP] = v;
                }
                else if (filterType == REMOVE_NAN)
                {
                    if (float.IsNaN(values[valuesP]))
                        values[valuesP] = getNaNAwareMedian(cache, x, cachePointers, medianBuf1, medianBuf2, kNPoints, median);
                    else
                        median = values[valuesP];
                }
            }
        }

        private static void readLineToCacheOrPad(object pixels, int width, int height, int roiY, int xminInside, int widthInside,
            float[] cache, int cacheWidth, int cacheHeight, int padLeft, int padRight, int colorChannel,
            int kHeight, int y)
        {
            int lineInCache = y % cacheHeight;
            if (y < height)
            {
                readLineToCache(pixels, y * width, xminInside, widthInside,
                    cache, lineInCache * cacheWidth, padLeft, padRight, colorChannel);
                if (y == 0)
                {
                    for (int prevY = roiY - kHeight / 2; prevY < 0; prevY++)
                    {
                        int prevLineInCache = cacheHeight + prevY;
                        Array.Copy(cache, 0, cache, prevLineInCache * cacheWidth, cacheWidth);
                    }
                }
            }
            else
            {
                Array.Copy(cache, cacheWidth * ((height - 1) % cacheHeight), cache, lineInCache * cacheWidth, cacheWidth);
            }
        }

        private static void readLineToCache(object pixels, int pixelLineP, int xminInside, int widthInside,
            float[] cache, int cacheLineP, int padLeft, int padRight, int colorChannel)
        {
            if (pixels is byte[] bPixels)
            {
                for (int pp = pixelLineP + xminInside, cp = cacheLineP + padLeft; pp < pixelLineP + xminInside + widthInside; pp++, cp++)
                    cache[cp] = bPixels[pp];
            }
            else if (pixels is short[] sPixels)
            {
                for (int pp = pixelLineP + xminInside, cp = cacheLineP + padLeft; pp < pixelLineP + xminInside + widthInside; pp++, cp++)
                    cache[cp] = (ushort)sPixels[pp];
            }
            else if (pixels is float[] fPixels)
            {
                Array.Copy(fPixels, pixelLineP + xminInside, cache, cacheLineP + padLeft, widthInside);
            }
            else if (pixels is int[] cPixels)
            {
                int shift = 16 - 8 * colorChannel;
                int byteMask = 255 << shift;
                for (int pp = pixelLineP + xminInside, cp = cacheLineP + padLeft; pp < pixelLineP + xminInside + widthInside; pp++, cp++)
                    cache[cp] = ((cPixels[pp] & byteMask) >> shift) & 0xff;
            }
            for (int cp = cacheLineP; cp < cacheLineP + padLeft; cp++)
                cache[cp] = cache[cacheLineP + padLeft];
            for (int cp = cacheLineP + padLeft + widthInside; cp < cacheLineP + padLeft + widthInside + padRight; cp++)
                cache[cp] = cache[cacheLineP + padLeft + widthInside - 1];
        }

        private static void writeLineToPixels(float[] values, object pixels, int pixelP, int length, int colorChannel)
        {
            if (pixels is byte[] bPixels)
            {
                for (int i = 0, p = pixelP; i < length; i++, p++)
                    bPixels[p] = (byte)(((int)(values[i] + 0.5f)) & 0xff);
            }
            else if (pixels is short[] sPixels)
            {
                for (int i = 0, p = pixelP; i < length; i++, p++)
                    sPixels[p] = (short)(((int)(values[i] + 0.5f)) & 0xffff);
            }
            else if (pixels is int[] cPixels)
            {
                int shift = 16 - 8 * colorChannel;
                int resetMask = ~(0xff << shift);
                for (int i = 0, p = pixelP; i < length; i++, p++)
                    cPixels[p] = (cPixels[p] & resetMask) | ((((int)(values[i] + 0.5f)) & 0xff) << shift);
            }
        }

        private static float getAreaMax(float[] cache, int xCache0, int[] kernel, int ignoreRight, float max, float sign)
        {
            for (int kk = 0; kk < kernel.Length; kk++)
            {
                for (int p = kernel[kk++] + xCache0; p <= kernel[kk] + xCache0 - ignoreRight; p++)
                {
                    float v = cache[p] * sign;
                    if (max < v) max = v;
                }
            }
            return max;
        }

        private static float getSideMax(float[] cache, int xCache0, int[] kernel, bool isRight, float sign)
        {
            float max = -float.MaxValue;
            if (!isRight) xCache0--;
            for (int kk = isRight ? 1 : 0; kk < kernel.Length; kk += 2)
            {
                float v = cache[xCache0 + kernel[kk]] * sign;
                if (max < v) max = v;
            }
            return max;
        }

        private static void getAreaSums(float[] cache, int xCache0, int[] kernel, double[] sums)
        {
            double sum = 0, sum2 = 0;
            for (int kk = 0; kk < kernel.Length; kk++)
            {
                for (int p = kernel[kk++] + xCache0; p <= kernel[kk] + xCache0; p++)
                {
                    double v = cache[p];
                    sum += v;
                    sum2 += v * v;
                }
            }
            sums[0] = sum;
            sums[1] = sum2;
        }

        private static void addSideSums(float[] cache, int xCache0, int[] kernel, double[] sums)
        {
            double sum = 0, sum2 = 0;
            for (int kk = 0; kk < kernel.Length;)
            {
                double v = cache[kernel[kk++] + (xCache0 - 1)];
                sum -= v;
                sum2 -= v * v;
                v = cache[kernel[kk++] + xCache0];
                sum += v;
                sum2 += v * v;
            }
            sums[0] += sum;
            sums[1] += sum2;
        }

        private static float getMedian(float[] cache, int xCache0, int[] kernel,
            float[] aboveBuf, float[] belowBuf, int kNPoints, float guess)
        {
            int nAbove = 0, nBelow = 0;
            for (int kk = 0; kk < kernel.Length; kk++)
            {
                for (int p = kernel[kk++] + xCache0; p <= kernel[kk] + xCache0; p++)
                {
                    float v = cache[p];
                    if (v > guess)
                        aboveBuf[nAbove++] = v;
                    else if (v < guess)
                        belowBuf[nBelow++] = v;
                }
            }
            int half = kNPoints / 2;
            if (nAbove > half)
                return findNthLowestNumber(aboveBuf, nAbove, nAbove - half - 1);
            else if (nBelow > half)
                return findNthLowestNumber(belowBuf, nBelow, half);
            else
                return guess;
        }

        private static float getNaNAwareMedian(float[] cache, int xCache0, int[] kernel,
            float[] aboveBuf, float[] belowBuf, int kNPoints, float guess)
        {
            int nAbove = 0, nBelow = 0;
            bool nanGuess = float.IsNaN(guess);
            for (int kk = 0; kk < kernel.Length; kk++)
            {
                for (int p = kernel[kk++] + xCache0; p <= kernel[kk] + xCache0; p++)
                {
                    float v = cache[p];
                    if (float.IsNaN(v))
                    {
                        kNPoints--;
                    }
                    else if (nanGuess)
                    {
                        guess = v;
                        nanGuess = false;
                    }
                    else if (v > guess)
                    {
                        aboveBuf[nAbove++] = v;
                    }
                    else if (v < guess)
                    {
                        belowBuf[nBelow++] = v;
                    }
                }
            }
            if (kNPoints == 0) return float.NaN;
            int half = kNPoints / 2;
            if (nAbove > half)
                return findNthLowestNumber(aboveBuf, nAbove, nAbove - half - 1);
            else if (nBelow > half)
                return findNthLowestNumber(belowBuf, nBelow, half);
            else
                return guess;
        }

        public static float findNthLowestNumber(float[] buf, int bufLength, int n)
        {
            int i, j;
            int l = 0;
            int m = bufLength - 1;
            float med = buf[n];
            float dum;

            while (l < m)
            {
                i = l;
                j = m;
                do
                {
                    while (buf[i] < med) i++;
                    while (med < buf[j]) j--;
                    dum = buf[j];
                    buf[j] = buf[i];
                    buf[i] = dum;
                    i++;
                    j--;
                } while ((j >= n) && (i <= n));
                if (j < n) l = i;
                if (n < i) m = j;
                med = buf[n];
            }
            return med;
        }

        private void resetRoiBoundary(ImageProcessor ip, Rectangle roi, Rectangle roi1)
        {
            int width = ip.getWidth();
            Array pixels = (Array)ip.getPixels();
            Array snapshot = (Array)ip.getSnapshotPixels();
            for (int y = roi1.Y, p = roi1.X + y * width; y < roi.Y; y++, p += width)
                Array.Copy(snapshot, p, pixels, p, roi1.Width);
            int leftWidth = roi.X - roi1.X;
            int rightWidth = roi1.X + roi1.Width - (roi.X + roi.Width);
            for (int y = roi.Y, pL = roi1.X + y * width, pR = roi.X + roi.Width + y * width; y < roi.Y + roi.Height; y++, pL += width, pR += width)
            {
                if (leftWidth > 0)
                    Array.Copy(snapshot, pL, pixels, pL, leftWidth);
                if (rightWidth > 0)
                    Array.Copy(snapshot, pR, pixels, pR, rightWidth);
            }
            for (int y = roi.Y + roi.Height, p = roi1.X + y * width; y < roi1.Y + roi1.Height; y++, p += width)
                Array.Copy(snapshot, p, pixels, p, roi1.Width);
        }

        public void makeKernel(double radius)
        {
            this.radius = radius;
        }

        private void setDisplayRange(ImageProcessor ip)
        {
            if ((ip is ByteProcessor) || (ip is ColorProcessor)) return;
            new ContrastEnhancer().stretchHistogram(ip, 0.5);
        }

        protected int[] makeLineRadii(double radius)
        {
            if (radius >= 1.5 && radius < 1.75)
                radius = 1.75;
            else if (radius >= 2.5 && radius < 2.85)
                radius = 2.85;
            int r2 = (int)(radius * radius) + 1;
            int kRad = (int)Math.Sqrt(r2 + 1e-10);
            int kH = 2 * kRad + 1;
            int[] kernel = new int[2 * kH + 2];
            kernel[2 * kRad] = -kRad;
            kernel[2 * kRad + 1] = kRad;
            int nPoints = 2 * kRad + 1;
            for (int y = 1; y <= kRad; y++)
            {
                int dx = (int)Math.Sqrt(r2 - y * y + 1e-10);
                kernel[2 * (kRad - y)] = -dx;
                kernel[2 * (kRad - y) + 1] = dx;
                kernel[2 * (kRad + y)] = -dx;
                kernel[2 * (kRad + y) + 1] = dx;
                nPoints += 4 * dx + 2;
            }
            kernel[kernel.Length - 2] = nPoints;
            kernel[kernel.Length - 1] = kRad;
            return kernel;
        }

        private int kHeight(int[] lineRadii)
        {
            return (lineRadii.Length - 2) / 2;
        }

        private int kRadius(int[] lineRadii)
        {
            return lineRadii[lineRadii.Length - 1];
        }

        private int kNPoints(int[] lineRadii)
        {
            return lineRadii[lineRadii.Length - 2];
        }

        private int[] makeCachePointers(int[] lineRadii, int cacheWidth)
        {
            int kRad = kRadius(lineRadii);
            int kH = kHeight(lineRadii);
            int[] cachePointers = new int[2 * kH];
            for (int i = 0; i < kH; i++)
            {
                cachePointers[2 * i] = i * cacheWidth + kRad + lineRadii[2 * i];
                cachePointers[2 * i + 1] = i * cacheWidth + kRad + lineRadii[2 * i + 1];
            }
            return cachePointers;
        }

        void showMasks()
        {
            int w = 150, h = 150;
            ImageStack stack = new ImageStack(w, h);
            for (double r = 0.5; r < 50; r += 0.5)
            {
                ImageProcessor ip = new FloatProcessor(w, h, new int[w * h]);
                float[] pixels = (float[])ip.getPixels();
                int[] lineRadii = makeLineRadii(r);
                int kH = kHeight(lineRadii);
                int kRad = kRadius(lineRadii);
                int y0 = h / 2 - kH / 2;
                for (int i = 0, y = y0; i < kH; i++, y++)
                    for (int x = w / 2 + lineRadii[2 * i], p = x + y * w; x <= w / 2 + lineRadii[2 * i + 1]; x++, p++)
                        pixels[p] = 1f;
                stack.addSlice("radius=" + r + ", size=" + (2 * kRad + 1), ip);
            }
            new ImagePlus("Masks", stack).Show();
        }

        public void setNPasses(int nPasses)
        {
            this.nPasses = nPasses;
            pass = 0;
        }

        private void showProgress(double percent, bool rgb)
        {
            if (nPasses == 0) return;
            int nPasses2 = rgb ? nPasses * 3 : nPasses;
            percent = (double)pass / nPasses2 + percent / nPasses2;
            IJ.showProgress(percent);
        }
    }
}
