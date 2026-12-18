using System;
using System.Drawing;
using ImageK.IO;
using ImageK.Java;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;

namespace ImageK
{
    public class CompositeImage : ImagePlus
    {
        /** Display modes (note: TRANSPARENT mode has not yet been implemented) */
        public const int COMPOSITE = 1, COLOR = 2, GRAYSCALE = 3, TRANSPARENT = 4;
        public const int MAX_CHANNELS = 8;
        public static readonly Color[] colors =
        {
            Color.Red, Color.Lime, Color.Blue, Color.White,
            Color.Cyan, Color.Magenta, Color.Yellow, Color.White
        };

        private int[] rgbPixels;
        private bool newPixels;
        private Image awtImage;
        private ImageProcessor[] cip;
        private LUT[] lut;
        private int currentChannel = -1;
        private int previousChannel;
        private new int currentSlice = 1;
        private int currentFrame = 1;
        private bool singleChannel;
        private readonly bool[] active = new bool[MAX_CHANNELS];
        private int mode = COLOR;
        private int bitDepth;
        private double[] displayRanges;
        private byte[][] channelLuts;
        private bool customLuts;
        private bool syncChannels;
        private readonly object _syncLock = new object();

        public CompositeImage(ImagePlus imp)
            : this(imp, COLOR)
        {
        }

        public CompositeImage(ImagePlus imp, int mode)
        {
            if (imp == null)
                throw new ArgumentNullException(nameof(imp));
            if (mode < COMPOSITE || mode > GRAYSCALE)
                mode = COLOR;
            this.mode = mode;
            int channels = imp.getNChannels();
            bitDepth = getBitDepth();
            ImageStack stack2;
            bool isRGB = imp.getBitDepth() == 24;
            if (isRGB)
            {
                if (imp.getImageStackSize() > 1)
                    throw new ArgumentException("RGB stacks not supported");
                stack2 = getRGBStack(imp);
            }
            else
            {
                stack2 = imp.getImageStack();
            }
            int stackSize = stack2.getSize();
            if (channels == 1 && isRGB)
                channels = 3;
            if (channels == 1 && stackSize <= MAX_CHANNELS && !imp.dimensionsSet)
                channels = stackSize;
            if (channels < 1 || (stackSize % channels) != 0)
                throw new ArgumentException("stacksize not multiple of channels");
            if (mode == COMPOSITE && channels > MAX_CHANNELS)
                this.mode = COLOR;
            compositeImage = true;
            int z = imp.getNSlices();
            int t = imp.getNFrames();
            if (channels == stackSize || channels * z * t != stackSize)
                setDimensions(channels, stackSize / channels, 1);
            else
                setDimensions(channels, z, t);
            setStack(imp.getTitle(), stack2);
            setCalibration(imp.getCalibration());
            global::ImageK.IO.FileInfo fi = imp.getOriginalFileInfo();
            if (fi != null)
            {
                displayRanges = fi.displayRanges;
                channelLuts = fi.channelLuts;
            }
            setFileInfo(fi);
            object info = imp.getProperty("Info");
            if (info != null)
                setProperty("Info", info);
            setProperties(imp.getPropertiesAsArray());
            if (this.mode == COMPOSITE)
            {
                for (int i = 0; i < MAX_CHANNELS; i++)
                    active[i] = true;
            }
            else
            {
                active[0] = true;
            }
            setRoi(imp.getRoi());
            setOverlay(imp.getOverlay());
            if (channels != stackSize)
                setOpenAsHyperStack(true);
        }

        public override Image getImage()
        {
            if (img == null)
                updateImage();
            return img;
        }

        public override void updateChannelAndDraw()
        {
            if (!customLuts) singleChannel = true;
            updateAndDraw();
        }

        public void updateAllChannelsAndDraw()
        {
            if (mode != COMPOSITE)
                updateChannelAndDraw();
            else
            {
                syncChannels = true;
                singleChannel = false;
                updateAndDraw();
            }
        }

        public override ImageProcessor getChannelProcessor()
        {
            if (cip != null && currentChannel != -1 && currentChannel < cip.Length)
                return cip[currentChannel];
            return getProcessor();
        }

        private void setup(int channels, ImageStack stack2)
        {
            lock (_syncLock)
            {
                if (stack2 != null && stack2.getSize() > 0 && (stack2.getProcessor(1) is ColorProcessor))
                {
                    cip = null;
                    lut = null;
                    return;
                }
                setupLuts(channels);
                if (mode == COMPOSITE)
                {
                    cip = new ImageProcessor[channels];
                    for (int i = 0; i < channels; ++i)
                    {
                        cip[i] = stack2.getProcessor(i + 1);
                        cip[i].setLut(lut[i]);
                    }
                    currentSlice = currentFrame = 1;
                }
            }
        }

        private void setupLuts(int channels)
        {
            if (ip == null)
                return;
            if (lut == null || lut.Length < channels)
            {
                if (displayRanges != null && channels != displayRanges.Length / 2)
                    displayRanges = null;
                if (displayRanges == null && ip.getMin() == 0.0 && ip.getMax() == 0.0)
                    ip.resetMinAndMax();
                lut = new LUT[channels];
                LUT lut2 = channels > MAX_CHANNELS ? createLutFromColor(Color.White) : null;
                for (int i = 0; i < channels; ++i)
                {
                    if (channelLuts != null && i < channelLuts.Length)
                    {
                        lut[i] = createLutFromBytes(channelLuts[i]);
                        customLuts = true;
                    }
                    else if (i < MAX_CHANNELS)
                        lut[i] = createLutFromColor(colors[i]);
                    else
                        lut[i] = (LUT)lut2.Clone();
                    if (displayRanges != null)
                    {
                        lut[i].min = displayRanges[i * 2];
                        lut[i].max = displayRanges[i * 2 + 1];
                    }
                    else
                    {
                        lut[i].min = ip.getMin();
                        lut[i].max = ip.getMax();
                    }
                }
                displayRanges = null;
            }
        }

        public void resetDisplayRanges()
        {
            int channels = getNChannels();
            if (lut == null)
                setupLuts(channels);
            ImageStack stack2 = getImageStack();
            if (lut == null || channels != lut.Length || channels > stack2.getSize() || channels > MAX_CHANNELS)
                return;
            for (int i = 0; i < channels; ++i)
            {
                ImageProcessor ip2 = stack2.getProcessor(i + 1);
                ip2.resetMinAndMax();
                lut[i].min = ip2.getMin();
                lut[i].max = ip2.getMax();
            }
        }

        public override void updateAndDraw()
        {
            if (win == null)
            {
                img = null;
                return;
            }
            updateImage();
            if (win != null)
                notifyListeners(UPDATED);
            draw();
        }

        public override void updateImage()
        {
            lock (_syncLock)
            {
                int imageSize = width * height;
                int nChannels = getNChannels();
                int ch = getChannel();
                if (ch > nChannels) ch = nChannels;
                bool newChannel = false;
                if (ch - 1 != currentChannel)
                {
                    previousChannel = currentChannel;
                    currentChannel = ch - 1;
                    newChannel = true;
                }

                ImageProcessor ip = getProcessor();
                if (mode != COMPOSITE)
                {
                    if (newChannel)
                    {
                        setupLuts(nChannels);
                        LUT cm = lut[currentChannel];
                        if (ip != null && !(ip is ColorProcessor))
                        {
                            if (mode == COLOR)
                                ip.setLut(cm);
                            if (!(cm.min == 0.0 && cm.max == 0.0))
                                ip.setMinAndMax(cm.min, cm.max);
                        }
                        if (!IJ.isMacro()) ContrastAdjuster.update();
                        for (int i = 0; i < MAX_CHANNELS; i++)
                            active[i] = i == currentChannel;
                        Channels.updateChannels();
                    }
                    if (ip != null)
                        img = ip.createImage();
                    return;
                }

                if (nChannels == 1)
                {
                    cip = null;
                    rgbPixels = null;
                    awtImage = null;
                    if (ip != null)
                        img = ip.createImage();
                    return;
                }

                if (cip == null || cip[0].getWidth() != width || cip[0].getHeight() != height || getBitDepth() != bitDepth)
                {
                    setup(nChannels, getImageStack());
                    rgbPixels = null;
                    if (currentChannel >= nChannels)
                    {
                        setSlice(1);
                        currentChannel = 0;
                        newChannel = true;
                    }
                    bitDepth = getBitDepth();
                }

                if (newChannel && cip != null && currentChannel >= 0 && currentChannel < cip.Length)
                {
                    getProcessor().setMinAndMax(cip[currentChannel].getMin(), cip[currentChannel].getMax());
                    if (!IJ.isMacro()) ContrastAdjuster.update();
                }

                if (getSlice() != currentSlice || getFrame() != currentFrame)
                {
                    currentSlice = getSlice();
                    currentFrame = getFrame();
                    int position = getStackIndex(1, currentSlice, currentFrame);
                    if (cip == null) return;
                    for (int i = 0; i < nChannels; ++i)
                        cip[i].setPixels(getImageStack().getProcessor(position + i).getPixels());
                }

                if (rgbPixels == null)
                {
                    rgbPixels = new int[imageSize];
                    newPixels = true;
                    awtImage = null;
                }

                if (cip != null && currentChannel >= 0 && currentChannel < cip.Length && ip != null)
                    cip[currentChannel].setMinAndMax(ip.getMin(), ip.getMax());

                int projectionMode = ImageProcessor.SUM_PROJECTION;
                string prop = getProp("CompositeProjection");
                if (prop != null)
                {
                    if (prop.Contains("Max") || prop.Contains("max"))
                        projectionMode = ImageProcessor.MAX_PROJECTION;
                    else if (prop.Contains("Min") || prop.Contains("min"))
                        projectionMode = ImageProcessor.MIN_PROJECTION;
                    else if (prop.Contains("Invert") || prop.Contains("invert"))
                        projectionMode = ImageProcessor.INVERT_PROJECTION;
                }

                if (singleChannel && nChannels <= 3)
                {
                    switch (currentChannel)
                    {
                        case 0: cip[0].updateComposite(rgbPixels, ImageProcessor.UPDATE_RED); break;
                        case 1: cip[1].updateComposite(rgbPixels, ImageProcessor.UPDATE_GREEN); break;
                        case 2: cip[2].updateComposite(rgbPixels, ImageProcessor.UPDATE_BLUE); break;
                    }
                }
                else if (projectionMode == ImageProcessor.INVERT_PROJECTION)
                {
                    makeInvertedComposite(active);
                }
                else
                {
                    if (cip == null) return;
                    if (syncChannels)
                    {
                        ImageProcessor ip2 = getProcessor();
                        double min = ip2.getMin(), max = ip2.getMax();
                        for (int i = 0; i < nChannels; i++)
                        {
                            cip[i].setMinAndMax(min, max);
                            lut[i].min = min;
                            lut[i].max = max;
                        }
                        syncChannels = false;
                    }
                    if (active[0])
                        cip[0].updateComposite(rgbPixels, ImageProcessor.SET_FIRST_CHANNEL);
                    else
                    {
                        int fill = projectionMode == ImageProcessor.MIN_PROJECTION ? 0xffffff : 0;
                        for (int i = 0; i < imageSize; i++)
                            rgbPixels[i] = fill;
                    }
                    if (cip == null || nChannels > cip.Length)
                        return;
                    for (int i = 1; i < nChannels; i++)
                    {
                        if (active[i])
                            cip[i].updateComposite(rgbPixels, projectionMode);
                    }
                }
                createBufferedImage();
                img = awtImage;
                singleChannel = false;
            }
        }

        private void makeInvertedComposite(bool[] chnActive)
        {
            int bDepth = getBitDepth();
            int w = getWidth();
            int h = getHeight();
            int nChn = getNChannels();

            int nChnActive = 0;
            for (int c = 0; c < nChn; c++)
            {
                if (chnActive[c])
                    nChnActive++;
            }

            byte[][] in8 = bDepth == 8 ? new byte[nChn][] : null;
            short[][] in16 = bDepth == 16 ? new short[nChn][] : null;
            float[][] in32 = bDepth == 32 ? new float[nChn][] : null;
            double[] mins = new double[nChn];
            double[] maxs = new double[nChn];
            double[] scale = new double[nChn];
            LUT[] luts = getLuts();

            for (int c = 0; c < nChn; c++)
            {
                mins[c] = cip[c].getMin();
                maxs[c] = cip[c].getMax();
                scale[c] = maxs[c] != mins[c] ? 255.0 / (maxs[c] - mins[c]) : 1.0;
                switch (bDepth)
                {
                    case 8: in8[c] = (byte[])cip[c].getPixels(); break;
                    case 16: in16[c] = (short[])cip[c].getPixels(); break;
                    case 32: in32[c] = (float[])cip[c].getPixels(); break;
                }
            }

            int[] v = new int[nChn];
            int[] r = new int[nChn];
            int[] g = new int[nChn];
            int[] b = new int[nChn];

            for (int idx = 0; idx < w * h; idx++)
            {
                for (int c = 0; c < nChn; c++)
                {
                    switch (bDepth)
                    {
                        case 8: v[c] = (int)Math.Floor(((in8[c][idx] & 0xff) - mins[c]) * scale[c]); break;
                        case 16: v[c] = (int)Math.Floor(((in16[c][idx] & 0xffff) - mins[c]) * scale[c]); break;
                        case 32: v[c] = (int)Math.Floor((in32[c][idx] - mins[c]) * scale[c]); break;
                    }
                    if (v[c] > 255) v[c] = 255;
                    if (v[c] < 0) v[c] = 0;
                    r[c] = luts[c].getRed(v[c]);
                    g[c] = luts[c].getGreen(v[c]);
                    b[c] = luts[c].getBlue(v[c]);
                }

                int sumR = 0, sumG = 0, sumB = 0;
                for (int c = 0; c < nChn; c++)
                {
                    if (chnActive[c])
                    {
                        sumR += r[c];
                        sumG += g[c];
                        sumB += b[c];
                    }
                }
                int newR = Math.Max(sumR - (nChnActive - 1) * 255, 0);
                int newG = Math.Max(sumG - (nChnActive - 1) * 255, 0);
                int newB = Math.Max(sumB - (nChnActive - 1) * 255, 0);
                if (newR > 255) newR = 255;
                if (newG > 255) newG = 255;
                if (newB > 255) newB = 255;
                rgbPixels[idx] = (newR << 16) | (newG << 8) | newB;
            }
        }

        private void createBufferedImage()
        {
            if (rgbPixels == null || width <= 0 || height <= 0)
                return;
            byte[] bgr = ImageUtil.GetBGRBytes(rgbPixels);
            awtImage = ImageUtil.BuildColorByBytes(bgr, width, height);
        }

        private static ImageStack getRGBStack(ImagePlus imp)
        {
            ImageProcessor ip = imp.getProcessor();
            int w = ip.getWidth();
            int h = ip.getHeight();
            int size = w * h;
            byte[] r = new byte[size];
            byte[] g = new byte[size];
            byte[] b = new byte[size];
            ((ColorProcessor)ip).getRGB(r, g, b);
            ImageStack stack = new ImageStack(w, h);
            stack.addSlice("Red", r);
            stack.addSlice("Green", g);
            stack.addSlice("Blue", b);
            stack.setColorModel(ip.getDefaultColorModel());
            return stack;
        }

        public LUT createLutFromColor(Color color)
        {
            return LUT.createLutFromColor(color);
        }

        private LUT createLutFromBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length != 768)
                return createLutFromColor(Color.White);
            byte[] r = new byte[256];
            byte[] g = new byte[256];
            byte[] b = new byte[256];
            for (int i = 0; i < 256; i++) r[i] = bytes[i];
            for (int i = 0; i < 256; i++) g[i] = bytes[256 + i];
            for (int i = 0; i < 256; i++) b[i] = bytes[512 + i];
            return new LUT(r, g, b);
        }

        /** Returns the color used to display the image subtitle and "B&C" histogram. */
        public Color getChannelColor()
        {
            if (lut == null || mode == GRAYSCALE)
                return Color.Black;
            IndexColorModel cm = lut[getChannelIndex()];
            if (cm == null)
                return Color.Black;
            int index = cm.getMapSize() - 1;
            int r = cm.getRed(index);
            int g = cm.getGreen(index);
            int b = cm.getBlue(index);
            if (r < 100 || g < 100 || b < 100)
                return Color.FromArgb(r, g, b);
            return Color.Black;
        }

        public ImageProcessor getProcessor(int channel)
        {
            if (cip == null || channel < 1 || channel > cip.Length)
                return null;
            return cip[channel - 1];
        }

        public bool[] getActiveChannels()
        {
            return active;
        }

        public void setMode(int mode)
        {
            lock (_syncLock)
            {
                if (mode < COMPOSITE || mode > GRAYSCALE)
                    return;
                if (mode == COMPOSITE && getNChannels() > MAX_CHANNELS)
                    mode = COLOR;
                if (!(mode == COMPOSITE && mode == this.mode))
                {
                    for (int i = 0; i < MAX_CHANNELS; i++)
                        active[i] = true;
                }
                if (this.mode != COMPOSITE && mode == COMPOSITE)
                    img = null;
                this.mode = mode;
                if (mode == COLOR || mode == GRAYSCALE)
                {
                    if (cip != null)
                    {
                        for (int i = 0; i < cip.Length; i++)
                        {
                            if (cip[i] != null) cip[i].setPixels(null);
                            cip[i] = null;
                        }
                    }
                    cip = null;
                    rgbPixels = null;
                    awtImage = null;
                    currentChannel = -1;
                }
                if ((mode == GRAYSCALE || mode == TRANSPARENT) && ip != null)
                {
                    ip.setColorModel(ip.getDefaultColorModel());
                    img = null;
                }
                Channels.updateChannels();
            }
        }

        public int getMode()
        {
            return mode;
        }

        public string getModeAsString()
        {
            switch (mode)
            {
                case COMPOSITE: return "composite";
                case COLOR: return "color";
                case GRAYSCALE: return "grayscale";
                default: return "";
            }
        }

        public LUT getChannelLut(int channel)
        {
            int channels = getNChannels();
            if (lut == null) setupLuts(channels);
            if (channel < 1 || channel > lut.Length)
                throw new ArgumentException("Channel out of range: " + channel);
            return lut[channel - 1];
        }

        public LUT getChannelLut()
        {
            int c = getChannelIndex();
            return lut[c];
        }

        public override LUT[] getLuts()
        {
            int channels = getNChannels();
            if (lut == null)
                setupLuts(channels);
            if (lut == null)
                return Array.Empty<LUT>();
            LUT[] luts = new LUT[channels];
            for (int i = 0; i < channels; i++)
            {
                if (i < lut.Length)
                    luts[i] = (LUT)lut[i].Clone();
                else
                    luts[i] = (LUT)lut[0].Clone();
            }
            return luts;
        }

        public void setLuts(LUT[] luts)
        {
            int channels = getNChannels();
            if (lut == null) setupLuts(channels);
            if (luts == null || luts.Length < channels)
                throw new ArgumentException("Lut array is null or too small");
            for (int i = 0; i < channels; i++)
                setChannelLut(luts[i], i + 1);
        }

        public void copyLuts(ImagePlus imp)
        {
            lock (_syncLock)
            {
                int channels = getNChannels();
                if (imp == null || !imp.isComposite() || imp.getNChannels() != channels)
                    return;
                CompositeImage ci = (CompositeImage)imp;
                LUT[] luts = ci.getLuts();
                if (luts != null && luts.Length == channels)
                {
                    lut = luts;
                    cip = null;
                }
                int mode2 = ci.getMode();
                setMode(mode2);
                if (mode2 == COMPOSITE)
                {
                    bool[] active2 = ci.getActiveChannels();
                    for (int i = 0; i < MAX_CHANNELS; i++)
                        active[i] = active2[i];
                }
                if (ci.hasCustomLuts())
                    customLuts = true;
            }
        }

        private int getChannelIndex()
        {
            int channels = getNChannels();
            if (lut == null) setupLuts(channels);
            int index = getChannel() - 1;
            if (index < 0) index = 0;
            if (lut != null && index >= lut.Length) index = lut.Length - 1;
            return index;
        }

        public void reset()
        {
            int nChannels = getNChannels();
            if (nChannels > MAX_CHANNELS && getMode() == COMPOSITE)
                setMode(COLOR);
            setup(nChannels, getImageStack());
        }

        public void completeReset()
        {
            cip = null;
            lut = null;
            img = null;
        }

        public void setChannelLut(LUT table)
        {
            int c = getChannelIndex();
            double min = lut[c].min;
            double max = lut[c].max;
            lut[c] = table;
            lut[c].min = min;
            lut[c].max = max;
            if (mode == COMPOSITE && cip != null && c < cip.Length)
            {
                cip[c].setColorModel(lut[c]);
                newPixels = true;
                img = null;
            }
            currentChannel = -1;
            getProcessor()?.setLut(table);
            customLuts = true;
            if (!IJ.isMacro()) ContrastAdjuster.update();
        }

        public void setChannelLut(LUT table, int channel)
        {
            lock (_syncLock)
            {
                int channels = getNChannels();
                if (lut == null) setupLuts(channels);
                if (channel < 1 || channel > lut.Length)
                    throw new ArgumentException("Channel out of range");
                lut[channel - 1] = (LUT)table.Clone();
                if (getWindow() != null && channel == getChannel())
                    getProcessor()?.setLut(lut[channel - 1]);
                if (cip != null && cip.Length >= channel && cip[channel - 1] != null)
                    cip[channel - 1].setLut(lut[channel - 1]);
                else
                    cip = null;
                img = null;
                customLuts = true;
            }
        }

        public void setChannelColorModel(IndexColorModel cm)
        {
            setChannelLut(new LUT(cm, 0.0, 0.0));
        }

        public override void setDisplayRange(double min, double max)
        {
            ip?.setMinAndMax(min, max);
            int c = getChannelIndex();
            if (lut != null && c < lut.Length)
            {
                lut[c].min = min;
                lut[c].max = max;
                if (getWindow() == null && cip != null && c < cip.Length && cip[c] != null)
                    cip[c].setLut(lut[c]);
            }
            img = null;
        }

        public override double getDisplayRangeMin()
        {
            if (lut == null)
                setupLuts(getNChannels());
            double min = lut[getChannelIndex()].min;
            if (getBitDepth() != 32)
                min = Math.Round(min);
            return min;
        }

        public override double getDisplayRangeMax()
        {
            if (lut == null)
                setupLuts(getNChannels());
            double max = lut[getChannelIndex()].max;
            if (getBitDepth() != 32)
                max = Math.Round(max);
            return max;
        }

        public override void resetDisplayRange()
        {
            if (getType() == GRAY16 && getDefault16bitRange() != 0)
            {
                int defaultRange = getDefault16bitRange();
                for (int i = 1; i <= getNChannels(); i++)
                {
                    LUT l = getChannelLut(i);
                    l.min = 0;
                    l.max = Math.Pow(2, defaultRange) - 1;
                    if (getWindow() != null)
                        setChannelLut(l, i);
                }
            }
            else if (ip != null)
            {
                ip.resetMinAndMax();
                int c = getChannelIndex();
                if (lut != null && c < lut.Length)
                {
                    lut[c].min = ip.getMin();
                    lut[c].max = ip.getMax();
                }
            }
            img = null;
        }

        public bool hasCustomLuts()
        {
            return customLuts && mode != GRAYSCALE;
        }

        public override void close()
        {
            base.close();
            rgbPixels = null;
            awtImage = null;
            if (cip != null)
            {
                for (int i = 0; i < cip.Length; i++)
                    cip[i] = null;
                cip = null;
            }
            if (lut != null)
            {
                for (int i = 0; i < lut.Length; i++)
                    lut[i] = null;
                lut = null;
            }
            if (channelLuts != null)
            {
                for (int i = 0; i < channelLuts.Length; i++)
                    channelLuts[i] = null;
                channelLuts = null;
            }
        }

        /** Deprecated */
        public void setChannelsUpdated()
        {
            lock (_syncLock)
            {
                if (cip != null)
                {
                    for (int i = 0; i < cip.Length; i++)
                    {
                        if (cip[i] != null) cip[i].setPixels(null);
                        cip[i] = null;
                    }
                }
                cip = null;
                lut = null;
                img = null;
                currentChannel = -1;
                previousChannel = 0;
                currentSlice = currentFrame = 1;
                singleChannel = false;
                rgbPixels = null;
                awtImage = null;
                channelLuts = null;
            }
        }
    }
}
