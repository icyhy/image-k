#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/8 13:48:16
 * 版本：V1.0.0
 * 描述：
 *
 * ----------------------------------------------------------------
 * 修改人：
 * 时间：
 * 修改说明：
 *
 * 版本：V1.0.1
 *----------------------------------------------------------------*/
#endregion << 版 本 注 释 >>

using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms.VisualStyles;
using ImageK;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using Clipboard = ImageK.Plugin.Clipboard;
using ToolBar = ImageK.Gui.ToolBar;

namespace ImageK
{
    /// <summary>
    /// An ImagePlus contain an ImageProcessor (2D image) or an ImageStack (3D, 4D or 5D image).
    /// It also includes metadata(spatial calibration and possibly the directory/file where
    /// it was read from). The ImageProcessor contains the pixel data(8-bit, 16-bit, float or RGB)
    /// of the 2D image and some basic methods to manipulate it.An ImageStack is essentually
    /// a list ImageProcessors of same type and size.
    /// @see ij.process.ImageProcessor
    /// @see ij.ImageStack
    /// @see ij.gui.ImageWindow
    /// @see ij.gui.ImageCanvas
    /// </summary>
    public class ImagePlus:Measurements
    {
        /** 8-bit grayscale (unsigned)*/
        public const int GRAY8 = 0;

        /** 16-bit grayscale (unsigned) */
        public const int GRAY16 = 1;

        /** 32-bit floating-point grayscale */
        public const int GRAY32 = 2;

        /** 8-bit indexed color */
        public const int COLOR_256 = 3;

        /** 32-bit RGB color */
        public const int COLOR_RGB = 4;

        /** Title of image used by Flatten command */
        public const string flattenTitle = "flatten~canvas";

        /** True if any changes have been made to this image. */
        public bool changes;

        protected Image img;
        protected ImageProcessor ip;
        protected ImageWindow win;
        protected Roi roi;

        protected int currentSlice; // current stack index (one-based)
        protected const int OPENED = 0, CLOSED = 1, UPDATED = 2, SAVED = 3;
        protected bool compositeImage;
        protected int width;
        protected int height;
        protected bool locked;
        private int lockedCount;
        private Thread lockingThread;
        protected int nChannels = 1;
        protected int nSlices = 1;
        protected int nFrames = 1;
        protected internal bool dimensionsSet;

        private ImageK ij = IJ.GetInstance();
        private string title;
        private string url;
        private IO.FileInfo fileInfo;
        private int imageType = GRAY8;
        private bool typeSet;
        private ImageStack stack;
        private static int currentID = -1;
        private int ID;

        // private static Component comp;
        private bool imageLoaded;
        private int imageUpdateY, imageUpdateW;
        //替代java Properties
        private Dictionary<string,object> properties;
        private long startTime;
        private Calibration calibration;
        private static Calibration globalCalibration;
        private bool activated;
        private bool ignoreFlush;
        private bool errorLoadingImage;
        private static ImagePlus clipboard;
        private static List<ImageListener> listeners = new List<ImageListener>();

        private bool openAsHyperStack;

        private int[] position = { 1, 1, 1 };
        private bool noUpdateMode;
        private ImageCanvas flatteningCanvas;
        private Overlay overlay;
        private bool compositeChanges;
        private bool hideOverlay;
        private static int default16bitDisplayRange = 0;
        private bool antialiasRendering = true;
        private bool ignoreGlobalCalibration;
        private bool oneSliceStack;
        public bool SetIJMenuBar = Prefs.setIJMenuBar;
        private Plot plot;
        private Dictionary<string, object> imageProperties;
        private Color borderColor;
        private bool temporary;
        private double defaultMin, defaultMax;

        public ImagePlus()
        {

        }

        /** Constructs an ImagePlus from a file path or URL. */
        public ImagePlus(string pathOrURL)
        {
            if (!string.IsNullOrWhiteSpace(pathOrURL))
            {
                ImagePlus? img = new IO.Opener().openImage(pathOrURL);
                if (img != null)
                {
                    if (img.getStackSize() > 1)
                        setStack(img.getTitle(), img.getStack());
                    else if (img.getProcessor() != null)
                        setProcessor(img.getTitle(), img.getProcessor());
                    if (img.getWindow() == null)
                        copyAttributes(img);
                    else
                    {
                        setTitle(img.getTitle());
                        setCalibration(img.getCalibration());
                        if (img.getOriginalFileInfo() != null)
                            setFileInfo(img.getOriginalFileInfo());
                    }
                    if (ID != 0)
                        return;
                }
            }
            setID();
        }

        /** Constructs an ImagePlus from an Image or BufferedImage. The first
        argument will be used as the title of the window that displays the image.
        Throws an IllegalStateException if an error occurs while loading the image. */
        public ImagePlus(string title, Image image)
        {
            this.title = title;
            if (image!=null)
                setImage(image);
            setID();
        }

        /** Constructs an ImagePlus from an ImageProcessor. */
        public ImagePlus(string title, ImageProcessor ip)
        {
            setProcessor(title, ip);
            setID();
        }

        /** Constructs an ImagePlus from a stack. */
        public ImagePlus(string title, ImageStack stack)
        {
            setStack(title, stack);
            setID();
        }

        private void setID()
        {
            ID = --currentID;
        }

        public void setTemporary()
        {
            if (!temporary)
            {
                temporary = true;
                currentID++;
                ID = -int.MaxValue;
            }
        }

        /** Returns 'true' if the image is locked. */
        public bool isLocked()
        {
            return locked;
        }

        /** Locks the image so other threads can test to see if it is in use.
         * One thread can lock an image multiple times, then it has to unlock
         * it as many times until it is unlocked. This allows nested locking
         * within a thread.
         * Returns true if the image was successfully locked.
         * Beeps, displays a message in the status bar, and returns
         * false if the image is already locked by another thread.
        */
        public bool lockSilently()
        {
            return lockInternal(false);
        }

        public bool Lock()
        {
            return lockInternal(true);
        }

        private bool lockInternal(bool loud)
        {
            lock (this)
            {
                if (locked)
                {
                    if (Thread.CurrentThread == lockingThread)
                    {
                        lockedCount++;
                        return true;
                    }
                    if (loud)
                    {
                        IJ.beep();
                        IJ.ShowStatus("\"" + title + "\" is locked");
                        if (IJ.debugMode) IJ.log(title + " is locked by " + lockingThread + "; refused locking by " + Thread.CurrentThread.Name);
                        if (IJ.MacroRunning())
                            IJ.wait(500);
                    }
                    return false;
                }
                locked = true;
                lockedCount = 1;
                lockingThread = Thread.CurrentThread;
                if (win is StackWindow sw)
                    sw.setSlidersEnabled(false);
                return true;
            }
        }

        public void Unlock()
        {
            lock (this)
            {
                if (Thread.CurrentThread == lockingThread && lockedCount > 1)
                {
                    lockedCount--;
                }
                else
                {
                    locked = false;
                    lockedCount = 0;
                    lockingThread = null;
                    if (win is StackWindow sw)
                        sw.setSlidersEnabled(true);
                }
            }
        }

        public bool isLockedByAnotherThread()
        {
            return locked && Thread.CurrentThread != lockingThread;
        }

        public void updateVirtualSlice()
        {
            ImageStack vstack = getStack();
            if (vstack != null && vstack.isVirtual())
            {
                double min = getDisplayRangeMin(), max = getDisplayRangeMax();
                setProcessor(vstack.getProcessor(getCurrentSlice()));
                setDisplayRange(min, max);
            }
            else
            {
                throw new ArgumentException("Virtual stack required");
            }
        }

        public void setDisplayMode(int mode)
        {
            if (this is CompositeImage ci)
            {
                ci.setMode(mode);
                updateAndDraw();
            }
        }

        public void setActiveChannels(string channels)
        {
            if (!(this is CompositeImage ci) || channels == null)
                return;
            bool[] active = ci.getActiveChannels();
            for (int i = 0; i < active.Length; i++)
                active[i] = i < channels.Length && channels[i] == '1';
            updateAndDraw();
            Plugin.Frame.Channels.updateChannels();
        }

        /** Returns the display mode (IJ.COMPOSITE, IJ.COLOR
        or IJ.GRAYSCALE) if this is a composite color
        image, or 0 if it not. */
        public int getDisplayMode()
        {
            if (this is CompositeImage)
                return ((CompositeImage)this).getMode();
            else
                return 0;
        }

        /** Updates this image from the pixel data in its
        associated ImageProcessor, then displays it.
        The CompositeImage class overrides this method
        to only update the current channel. */
        public virtual void updateChannelAndDraw()
        {
            updateAndDraw();
        }

        /** Returns a reference to the current ImageProcessor. The
        CompositeImage class overrides this method to return
        the processor associated with the current channel. */
        public virtual ImageProcessor getChannelProcessor()
        {
            return getProcessor();
        }

        /**  Returns an array containing the lookup tables used by this image,
         * one per channel, or an empty array if this is an RGB image.
         * @see #getNChannels
         * @see #isComposite
         * @see #getCompositeMode
        */
        public virtual LUT[] getLuts()
        {
            ImageProcessor ip2 = getProcessor();
            if (ip2 == null)
                return new LUT[0];
            LUT lut = ip2.getLut();
            if (lut == null)
                return new LUT[0];
            LUT[] luts = new LUT[1];
            luts[0] = lut;
            return luts;
        }

        /** Calls draw to draw the image and also repaints the
        image window to force the information displayed above
        the image (dimension, type, size) to be updated. */
        public void repaintWindow()
        {
            if (win != null)
            {
                draw();
                win.Invalidate();
            }
        }

        private void waitForImage(Image image)
        {
            // if (comp==null)
            // {
            //     comp = IJ.getInstance();
            //     if (comp==null)
            //         comp = new Canvas();
            // }
            // imageLoaded = false;
            // if (!comp.prepareImage(image, this))
            // {
            //     double progress;
            //     waitStart = System.currentTimeMillis();
            //     while (!imageLoaded && !errorLoadingImage)
            //     {
            //         IJ.wait(30);
            //         if (imageUpdateW>1)
            //         {
            //             progress = (double)imageUpdateY/imageUpdateW;
            //             if (!(progress<1.0))
            //             {
            //                 progress = 1.0 - (progress-1.0);
            //                 if (progress<0.0) progress = 0.9;
            //             }
            //             showProgress(progress);
            //         }
            //     }
            //     showProgress(1.0);
            // }
        }

        long waitStart;
        private void showProgress(double percent)
        {
            // if ((System.currentTimeMillis()-waitStart)>500L)
            //     IJ.showProgress(percent);
        }

        /** Draws the image. If there is an ROI, its
        outline is also displayed.  Does nothing if there
        is no window associated with this image (i.e. show()
        has not been called).*/
        public void draw()
        {
            if (win != null)
            {
                win.getCanvas().Draw();
            }
                
        }

        /** Draws image and roi outline using a clip rect. */
        public void draw(int x, int y, int width, int height)
        {
            if (win != null)
            {
                ImageCanvas ic = win.getCanvas();
                double mag = ic.getMagnification();
                x = ic.screenX(x);
                y = ic.screenY(y);
                width = (int)(width * mag);
                height = (int)(height * mag);
                // ic.repaint(x, y, width, height);
                ic.Draw();
                // if (listeners.size() > 0 && roi != null && roi.getPasteMode() != Roi.NOT_PASTING)
                //     notifyListeners(UPDATED);
            }
        }

        /** Calls updateAndDraw to update from the pixel data
        and draw the image, and also repaints the image
        window to force the information displayed above
        the image (dimension, type, size) to be updated. */
        public void updateAndRepaintWindow()
        {
            if (win != null)
            {
                if (win.InvokeRequired)
                {
                    win.Invoke(new Action(() =>
                    {
                        updateAndDraw();
                        // win.repaint();
                        win.Invalidate();
                    }));
                }
                else
                {
                    updateAndDraw();
                    // win.repaint();
                    win.Invalidate();
                }

            }
        }

        /** ImageCanvas.paint() calls this method when the
         ImageProcessor has generated a new image. */
        public virtual void updateImage()
        {
            if (win == null)
            {
                img = null;
                return;
            }
            if (ip != null)
                img = ip.createImage();
        }

        /// <summary>
        /// Updates this image from the pixel data in its
        /// associated ImageProcessor, then displays it.Does
        /// nothing if there is no window associated with
        /// this image (i.e.show() has not been called).
        /// </summary>
        public virtual void updateAndDraw()
        {
            if (win == null)
            {
                img = null;
                return;
            }
            if (stack != null && !stack.isVirtual() && currentSlice >= 1 && currentSlice <= stack.size())
            {
                if (stack.size() > 1 && win != null && !(win is StackWindow)) {
                    setStack(stack);    //adds scroll bar if stack size has changed to >1
                    return;
                }
                object pixels = stack.getPixels(currentSlice);
                if (ip != null && pixels != null && pixels != ip.getPixels())
                { // was stack updated?
                    try
                    {
                        ip.setPixels(pixels);
                        ip.setSnapshotPixels(null);
                    }
                    catch (Exception e) { }
                }
            }
            if (win != null)
            {
                win.getCanvas().setImageUpdated();
                if (listeners.Count > 0) notifyListeners(UPDATED);
            }
            draw();
        }

        /** Called by ImageWindow.windowActivated(); to end waiting in waitTillActivated. */
        public void setActivated()
        {
            activated = true;
            if (!borderColor.IsEmpty && win != null)
                win.BackColor = borderColor;
        }

        /** Called by <code>new StackWindow(ImagePlus)</code>
         * before showing the StackWindow, to prepare for
         * waitTillActivated().
        */
        public void setDeactivated()
        {
            activated = false;
        }

        /** Returns this image as a AWT image. */
        public virtual Image getImage()
        {
            if (img == null && ip != null)
                img = ip.createImage();
            return img;
        }

        /** Returns a copy of this image as an 8-bit or RGB BufferedImage.
         * @see ij.process.ShortProcessor#get16BitBufferedImage
         */
        // public Bitmap getBufferedImage()
        // {
        //     if (isComposite())
        //         return (new ColorProcessor(getImage())).getBufferedImage();
        //     else
        //         return ip.getBufferedImage();
        // }

        /** Returns this image's unique numeric ID. */
        public int getID()
        {
            return ID;
        }
        /** Replaces the image, if any, with the one specified.
         * Throws an IllegalStateException if an error occurs
         * while loading the image.
        */
        public void setImage(Image image)
        {
            if (image is Bitmap) {
                Bitmap bi = (Bitmap)image;
                int nBands = bi.PixelFormat == System.Drawing.Imaging.PixelFormat.Format24bppRgb ? 3 : 1;
                int pFormat = (int)bi.PixelFormat;
                bool rgb = pFormat == (int)System.Drawing.Imaging.PixelFormat.Format24bppRgb || pFormat == (int)System.Drawing.Imaging.PixelFormat.Format32bppRgb
                    || pFormat == (int)System.Drawing.Imaging.PixelFormat.Format32bppArgb || pFormat == (int)System.Drawing.Imaging.PixelFormat.Format32bppPArgb
                    || pFormat == (int)System.Drawing.Imaging.PixelFormat.Format8bppIndexed || pFormat == (int)System.Drawing.Imaging.PixelFormat.Format4bppIndexed
                    || pFormat == (int)System.Drawing.Imaging.PixelFormat.Format1bppIndexed;
                if (IJ.debugMode) IJ.log("setImage: type="+pFormat+", bands="+nBands+", rgb="+rgb);
                if (nBands>1 && !rgb)
                {
                    ImageStack biStack = new ImageStack(bi.Width, bi.Height);
                    for (int b = 0; b<nBands; b++)
                        biStack.addSlice(convertToImageProcessor(bi, b));
                    setImage(new ImagePlus("", biStack));
                    return;
                }
                if (bi.PixelFormat == System.Drawing.Imaging.PixelFormat.Format16bppGrayScale)
                {
                    setProcessor(null, new ShortProcessor(bi));
                    return;
                }
                else if (bi.PixelFormat == System.Drawing.Imaging.PixelFormat.Format8bppIndexed)
                {
                    setProcessor(null, new ByteProcessor(bi));
                    return;
                }
            }
            roi = null;
            errorLoadingImage = false;
            waitForImage(image);
            if (errorLoadingImage)
                throw new ArgumentException("Error loading image");
            // int newWidth = image.getWidth(ij);
            // int newHeight = image.getHeight(ij);
            int newWidth = image.Width;
            int newHeight = image.Height;
            bool dimensionsChanged = newWidth!=width || newHeight!=height;
            width = newWidth;
            height = newHeight;
            setStackNull();
            LookUpTable lut = new LookUpTable(image);
            int type = lut.getMapSize()>0 ? GRAY8 : COLOR_RGB;
            if (image!=null && type==COLOR_RGB)
                ip = new ColorProcessor(image);
            if (ip==null && image!=null)
                ip = new ByteProcessor(image);
            setType(type);
            this.img = ip.createImage();
            if (win!=null)
            {
                if (dimensionsChanged)
                    win = new ImageWindow(this);
                else
                    repaintWindow();
            }
        }

        /**
         * Extract pixels as an an ImageProcessor from a single band of a BufferedImage.
         * @param img
         * @param band
         * @return
         */
        public static ImageProcessor convertToImageProcessor(Bitmap img, int band)
        {
            int w = img.Width;
            int h = img.Height;
            System.Drawing.Imaging.PixelFormat format = img.PixelFormat;
            // Read data as float (no matter what it is - it's the most accuracy ImageJ can provide)
            FloatProcessor fp = new FloatProcessor(w, h);
            float[] pixels = (float[])fp.getPixels();
            BitmapData bmpData = img.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, format);
            IntPtr ptr = bmpData.Scan0;
            Marshal.Copy(ptr, pixels, 0, w * h);
            img.UnlockBits(bmpData);

            // Convert to 8 or 16-bit, if appropriate
            if (format == System.Drawing.Imaging.PixelFormat.Format8bppIndexed)
            {
                ByteProcessor bp = new ByteProcessor(w, h);
                bp.setPixels(0, fp);
                return bp;
            }
            else if (format == System.Drawing.Imaging.PixelFormat.Format16bppGrayScale)
            {
                ShortProcessor sp = new ShortProcessor(w, h);
                sp.setPixels(0, fp);
                return sp;
            }
            else
                return fp;
        }

        /// <summary>
        /// Replaces this image with the specified ImagePlus. May
        /// not work as expected if 'imp' is a CompositeImage
        /// and this image is not.
        /// </summary>
        /// <param name="imp"></param>
        public void setImage(ImagePlus imp)
        {
            Dictionary<string, object> newProperties = imp.getProperties();
            // if (newProperties!=null)
            //     newProperties = (Properties)(newProperties.clone());
            if (imp.getWindow()!=null)
                imp = imp.duplicate();
            ImageStack stack2 = imp.getStack();
            if (imp.isHyperStack())
                setOpenAsHyperStack(true);
            LUT[] luts = null;
            if (imp.isComposite() && (this is CompositeImage)) {
                if (((CompositeImage)imp).getMode()!=((CompositeImage)this).getMode())
                    ((CompositeImage)this).setMode(((CompositeImage)imp).getMode());
                luts = ((CompositeImage)imp).getLuts();
            }
            LUT lut = !imp.isComposite() ? imp.getProcessor().getLut() : null;
            setStack(stack2, imp.getNChannels(), imp.getNSlices(), imp.getNFrames());
            compositeImage = imp.isComposite();
            if (luts!=null)
            {
                ((CompositeImage)this).setLuts(luts);
                ((CompositeImage)this).setMode(((CompositeImage)imp).getMode());
                updateAndRepaintWindow();
            }
            else if (lut!=null)
            {
                getProcessor().setLut(lut);
                updateAndRepaintWindow();
            }
            setTitle(imp.getTitle());
            setCalibration(imp.getCalibration());
            setOverlay(imp.getOverlay());
            properties = newProperties;
            if (getProperty(Plot.PROPERTY_KEY)!=null && win is PlotWindow) {
                //todo:
                // Plot plot = (Plot)(getProperty(Plot.PROPERTY_KEY));
                // ((PlotWindow)win).setPlot(plot);
                // plot.setImagePlus(this);
            }
            setFileInfo(imp.getOriginalFileInfo());
            setProperty("Info", imp.getProperty("Info"));
            setProperties(imp.getPropertiesAsArray());
        }

        /** Replaces the ImageProcessor with the one specified and updates the
         display. With stacks, the ImageProcessor must be the same type as the
         other images in the stack and it must be the same width and height. */
        public void setProcessor(ImageProcessor ip)
        {
            setProcessor(null, ip);
        }

        /** Replaces the ImageProcessor with the one specified and updates the display. With
        stacks, the ImageProcessor must be the same type as other images in the stack and
        it must be the same width and height.  Set 'title' to null to leave the title unchanged. */
        public void setProcessor(string title, ImageProcessor ip)
        {
            if (ip == null || ip.getPixels() == null)
                throw new ArgumentException("ip null or ip.getPixels() null");
            if (getStackSize() > 1)
            {
                if (ip.getWidth() != width || ip.getHeight() != height)
                    throw new ArgumentException("Wrong dimensions for this stack");
                int stackBitDepth = stack != null ? stack.getBitDepth() : 0;
                if (stackBitDepth > 0 && getBitDepth() != stackBitDepth)
                    throw new ArgumentException("Wrong type for this stack");
            }
            else
            {
                setStackNull();
                setCurrentSlice(1);
            }
            setProcessor2(title, ip, null);
        }

        void setProcessor2(string title, ImageProcessor ip, ImageStack newStack)
        {
            if (title != null) setTitle(title);
            if (ip == null)
                return;
            this.ip = ip;
            if (this.ip != null && getWindow() != null)
                notifyListeners(UPDATED);
            if (ij != null)
                ip.setProgressBar(ij.getProgressBar());
            int stackSize = 1;
            bool dimensionsChanged = width > 0 && height > 0 && (width != ip.getWidth() || height != ip.getHeight());
            if (stack != null)
            {
                stackSize = stack.size();
                if (currentSlice > stackSize)
                    setCurrentSlice(stackSize);
                if (currentSlice >= 1 && currentSlice <= stackSize && !dimensionsChanged)
                    stack.setPixels(ip.getPixels(), currentSlice);
            }
            img = null;
            if (dimensionsChanged) roi = null;
            int type;
            if (ip is ByteProcessor)
                type = GRAY8;
            else if (ip is ColorProcessor)
                type = COLOR_RGB;
            else if (ip is ShortProcessor)
                type = GRAY16;
            else
                type = GRAY32;
            if (width == 0)
                imageType = type;
            else
                setType(type);
            width = ip.getWidth();
            height = ip.getHeight();
            if (win != null)
            {
                if (dimensionsChanged && stackSize == 1)
                    win.updateImage(this);
                else if (newStack == null)
                {
                    repaintWindow();
                    draw();
                }
            }
        }

        /** Replaces the image with the specified stack and updates the display. */
        public void setStack(ImageStack stack)
        {
            setStack(null, stack);
        }

        /** Replaces the image with the specified stack and updates
            the display. Set 'title' to null to leave the title unchanged. */
        public void setStack(string title, ImageStack newStack)
        {
            int bitDepth1 = getBitDepth();
            int previousStackSize = getStackSize();
            int newStackSize = newStack.getSize();
            if (newStackSize == 0)
                throw new ArgumentException("Stack is empty");
            if (!newStack.isVirtual())
            {
                object[] arrays = newStack.getImageArray();
                if (arrays == null || (arrays.Length > 0 && arrays[0] == null))
                    throw new ArgumentException("Stack pixel array null");
            }
            bool sliderChange = false;
            if (win != null && (win is StackWindow)) {
                int nScrollbars = ((StackWindow)win).getNScrollbars();
                if (nScrollbars > 0 && newStackSize == 1)
                    sliderChange = true;
                else if (nScrollbars == 0 && newStackSize > 1)
                    sliderChange = true;
            }
            if (currentSlice < 1)
            {
                setCurrentSlice(1);
            }
            bool resetCurrentSlice = currentSlice > newStackSize;
            if (resetCurrentSlice)
            {
                setCurrentSlice(newStackSize);
            }
            ImageProcessor ip = newStack.getProcessor(currentSlice);
            bool dimensionsChanged = width > 0 && height > 0 && (width != ip.getWidth() || height != ip.getHeight());
            if (this.stack == null)
                newStack.viewers(+1);
            this.stack = newStack;
            oneSliceStack = false;
            setProcessor2(title, ip, newStack);
            if (bitDepth1 != 0 && bitDepth1 != getBitDepth())
                compositeChanges = true;
            if (compositeChanges && (this is CompositeImage)) {
                this.compositeImage = getStackSize() != getNSlices();
                ((CompositeImage)this).completeReset();
                if (bitDepth1 != 0 && bitDepth1 != getBitDepth())
                    ((CompositeImage)this).resetDisplayRanges();
            }
            compositeChanges = false;

            if (win == null)
            {
                if (resetCurrentSlice) setSlice(currentSlice);
                return;
            }
            bool invalidDimensions = (isDisplayedHyperStack() || (this is CompositeImage)) && (win is StackWindow) && !((StackWindow)win).validDimensions();
            if (newStackSize > 1 && !(win is StackWindow)) {
                if (isDisplayedHyperStack())
                    setOpenAsHyperStack(true);
                activated = false;
                win = new StackWindow(this, dimensionsChanged ? null : getCanvas());   // replaces this window
                //todo:
                // if (IJ.isMacro()) waitTillActivated(); // wait for stack window to be activated
                setPosition(1, 1, 1);
            } else if (newStackSize > 1 && invalidDimensions)
            {
                if (isDisplayedHyperStack())
                    setOpenAsHyperStack(true);
                win = new StackWindow(this);   // replaces this window
                setPosition(1, 1, 1);
            }
            else if (dimensionsChanged || sliderChange)
            {
                win.updateImage(this);
            }
            else
            {
                if (win != null && win is StackWindow)
				    ((StackWindow)win).updateSliceSelector();
                if (isComposite())
                {
                    ((CompositeImage)this).reset();
                    updateAndDraw();
                }
                repaintWindow();
            }
            if (resetCurrentSlice)
                setSlice(currentSlice);
        }

        public void setStack(ImageStack newStack, int channels, int slices, int frames)
        {
            if (newStack==null || channels*slices*frames!=newStack.getSize())
                throw new ArgumentException("channels*slices*frames!=stackSize");
            if (IJ.debugMode) IJ.log("setStack: "+newStack.getSize()+" "+channels+" "+slices+" "+frames+" "+isComposite());
            compositeChanges = channels!=this.nChannels;
            this.nChannels = channels;
            this.nSlices = slices;
            this.nFrames = frames;
            setStack(null, newStack);
        }

        private void setStackNull()
        {
            if (oneSliceStack && stack != null && stack.size() > 0)
            {
                string label = stack.getSliceLabel(1);
                setProp("Slice_Label", label);
            }
            stack = null;
            oneSliceStack = false;
        }

        /**	Saves this image's FileInfo so it can be later
        retieved using getOriginalFileInfo(). */
        public void setFileInfo(IO.FileInfo fi)
        {
            if (fi != null)
            {
                fi.pixels = null;
                if (fi.imageSaved)
                {
                    notifyListeners(SAVED);
                    fi.imageSaved = false;
                }
            }
            fileInfo = fi;
        }

        /** Returns the ImageWindow that is being used to display
        this image. Returns null if show() has not be called
        or the ImageWindow has been closed. */
        public ImageWindow getWindow()
        {
            return win;
        }

        /** Returns true if this image is currently being displayed in a window. */
        public bool isVisible()
        {
            return win != null && win.Visible;
        }

        /** This method should only be called from an ImageWindow. */
        public void setWindow(ImageWindow win)
        {
            this.win = win;
            if (roi != null)
                roi.setImage(this);  // update roi's 'ic' field
        }


        void setupProcessor()
        {
        }

        /** Sets current foreground color. */
        public void setColor(Color c)
        {
            if (ip != null)
                ip.setColor(c);
        }

        public bool isProcessor()
        {
            return ip != null;
        }

        /** Returns a reference to the current ImageProcessor. If there
        is no ImageProcessor, it creates one. Returns null if this
        ImagePlus contains no ImageProcessor and no AWT Image.
        Sets the line width to the current line width and sets the
        calibration table if the image is density calibrated. */
        public ImageProcessor getProcessor()
        {
            if (ip == null)
                return null;
            if (roi != null && roi.isArea())
                ip.setRoi(roi.getBounds());
            else
                ip.resetRoi();
            if (!compositeImage)
                ip.setLineWidth(Line.getWidth());
            if (ij != null)
                ip.setProgressBar(ij.getProgressBar());
            Calibration cal = getCalibration();
            if (cal.calibrated())
                ip.setCalibrationTable(cal.getCTable());
            else
                ip.setCalibrationTable(null);
            if (Recorder.OnRecord)
            {
                //todo:
                // Recorder recorder = Recorder.getInstance();
                // if (recorder != null) recorder.imageUpdated(this);
            }
            return ip;
        }

        /** Frees RAM by setting the snapshot (undo) buffer in
        the current ImageProcessor to null. */
        public void trimProcessor()
        {
            ImageProcessor ip2 = ip;
            if (!locked && ip2 != null)
            {
                if (IJ.debugMode) IJ.log(title + ": trimProcessor");
                Roi roi2 = getRoi();
                //todo:
                // if (roi2 != null && roi2.getPasteMode() != Roi.NOT_PASTING)
                //     roi2.endPaste();
                ip2.setSnapshotPixels(null);
            }
        }

        /** For images with irregular ROIs, returns a byte mask, otherwise, returns
         * null. Mask pixels have a non-zero value.and the dimensions of the
         * mask are equal to the width and height of the ROI.
         * @see ij.ImagePlus#createRoiMask
         * @see ij.ImagePlus#createThresholdMask
        */
        public ImageProcessor getMask()
        {
            if (roi == null)
            {
                if (ip != null) ip.resetRoi();
                return null;
            }
            ImageProcessor mask = roi.getMask();
            if (mask == null)
                return null;
            if (ip != null && roi != null)
            {
                ip.setMask(mask);
                ip.setRoi(roi.getBounds());
            }
            return mask;
        }

        /** Closes this image and sets the ImageProcessor to null. To avoid the
        "Save changes?" dialog, first set the public 'changes' variable to false. */
        public virtual void close()
        {
            ImageWindow win = getWindow();
            if (win != null)
                win.close();
            else
            {
                if (WindowManager.getCurrentImage() == this)
                    WindowManager.setTempCurrentImage(null);
                deleteRoi(); //save any ROI so it can be restored later
                Interpreter.removeBatchModeImage(this);
            }
        }

        /// <summary>
        /// Opens a window to display this image and clears the status bar.
        /// </summary>
        public virtual void Show()
        {
            Show("");
        }

        /// <summary>
        /// Opens a window to display this image and displays 'statusMessage' in the status bar.
        /// </summary>
        /// <param name="statusMessage"></param>
        public void Show(string statusMessage)
        {
            if (isVisible() || temporary)
                return;
            win = null;
            if ((IJ.isMacro() && ij == null) || Interpreter.isBatchMode())
            {
                if (isComposite()) ((CompositeImage)this).reset();
                ImagePlus imp = WindowManager.getCurrentImage();
                if (imp != null) imp.saveRoi();
                WindowManager.setTempCurrentImage(this);
                Interpreter.addBatchModeImage(this);
                return;
            }
            if (Prefs.useInvertingLut && getBitDepth() == 8 && ip != null && !ip.isInvertedLut() && !ip.isColorLut())
                invertLookupTable();
            img = getImage();
            if ((img != null) && (width >= 0) && (height >= 0))
            {
                activated = false;
                int stackSize = getStackSize();
                if (stackSize > 1)
                    win = new StackWindow(this);    // displays the window and (if macro) waits for window to be activated
                else if (getProperty(Plot.PROPERTY_KEY) != null)
                    win = new PlotWindow(this, (Plot)(getProperty(Plot.PROPERTY_KEY)));
                else
                    win = new ImageWindow(this);
                if (roi != null) roi.setImage(this);
                if (overlay != null && getCanvas() != null)
                    getCanvas().setOverlay(overlay);
                IJ.ShowStatus(statusMessage);
                if (IJ.isMacro() && stackSize == 1) // for non-stacks, wait for window to be activated
                {
                    //todo:
                    //waitTillActivated();
                }
                if (imageType == GRAY16 && default16bitDisplayRange != 0)
                {
                    resetDisplayRange();
                    updateAndDraw();
                }
                if (stackSize > 1)
                {
                    int c = getChannel();
                    int z = getSlice();
                    int t = getFrame();
                    if (c > 1 || z > 1 || t > 1)
                        setPosition(c, z, t);
                }
                if (SetIJMenuBar)
                    IJ.wait(25);
                notifyListeners(OPENED);
            }
        }

        void invertLookupTable()
        {
            //todo:

            // int nImages = getStackSize();
            // ip.invertLut();
            // if (nImages == 1)
            //     ip.invert();
            // else
            // {
            //     ImageStack stack2 = getStack();
            //     for (int i = 1; i <= nImages; i++)
            //         stack2.getProcessor(i).invert();
            //     stack2.setColorModel(ip.getColorModel());
            // }
        }

        /* Returns uncalibrated statistics for this image or ROI, including
        256 bin histogram, pixelCount, mean, mode, min and max. */
        public ImageStatistics getRawStatistics()
        {
            if (roi != null && roi.isArea())
                ip.setRoi(roi);
            else
                ip.resetRoi();
            return ImageStatistics.getStatistics(ip, AREA + MEAN + MODE + MIN_MAX, null);
        }

        /** Returns the image name. */
        public string getTitle()
        {
            if (title == null)
                return "";
            else
                return title;
        }

        /** If the image title is a file name, returns the name
            without the extension and with spaces removed,
            otherwise returns the title shortened to the first space.
        */
        public string getShortTitle()
        {
            string title = getTitle().Trim();
            int index = title.LastIndexOf('.');
            bool fileName = index>0;
            if (fileName)
            {
                title = title.Substring(0, index);
                title = title.Replace(" ", "");
            }
            else
            {
                index = title.IndexOf(' ');
                if (index>-1 && !fileName)
                    title = title.Substring(0, index);
            }
            return title;
        }

        /** Sets the image name. */
        public void setTitle(string title)
        {
            if (title == null)
                return;
            if (win != null)
            {
                if (ij != null)
                {
                    Menus.updateWindowMenuItem(this, this.title, title);
                }
                string vt = (stack!=null && stack.isVirtual())?" (V)":"";
                string gb = getGlobalCalibration() != null ? " (G)" : "";
                string scale = "";
                double magnification = win.getCanvas().getMagnification();
                if (magnification!=1.0) {
                    double percent = magnification * 100.0;
                    int digits = percent > 100.0 || percent == (int)percent ? 0 : 1;
                    scale = " (" + IJ.d2s(percent, digits) + "%)";
                }
                //设置窗体标题 
                win.Text = (title+vt+gb+scale);
            }
            bool titleChanged = !title.Equals(this.title);
            this.title = title;
            if (titleChanged && listeners.Count > 0)
                notifyListeners(UPDATED);
        }

        /** Returns the width of this image in pixels. */
        public int getWidth()
        {
            return width;
        }

        /** Returns the height of this image in pixels. */
        public int getHeight()
        {
            return height;
        }

        /** Returns the size of this image in bytes. */
        public double getSizeInBytes()
        {
            double size = ((double)getWidth() * getHeight() * getStackSize());
            int type = getType();
            switch (type)
            {
                case ImagePlus.GRAY16: size *= 2.0; break;
                case ImagePlus.GRAY32: size *= 4.0; break;
                case ImagePlus.COLOR_RGB: size *= 4.0; break;
            }
            return size;
        }

        public int getStackSize()
        {
            if (stack == null || oneSliceStack)
                return 1;
            else
            {
                int slices = stack.size();
                if (slices <= 0) slices = 1;
                return slices;
            }
        }

        /** If this is a stack, returns the actual number of images in the stack, else returns 1. */
        public int getImageStackSize()
        {
            if (stack == null)
                return 1;
            else
            {
                int slices = stack.size();
                if (slices == 0) slices = 1;
                return slices;
            }
        }

        /** Sets the 3rd, 4th and 5th dimensions, where
        <code>nChannels</code>*<code>nSlices</code>*<code>nFrames</code>
        must be equal to the stack size. */
        public void setDimensions(int nChannels, int nSlices, int nFrames)
        {
            //IJ.log("setDimensions: "+nChannels+" "+nSlices+" "+nFrames+" "+getImageStackSize());
            if (nChannels * nSlices * nFrames != getImageStackSize() && ip != null)
            {
                //throw new IllegalArgumentException("channels*slices*frames!=stackSize");
                nChannels = 1;
                nSlices = getImageStackSize();
                nFrames = 1;
                if (isDisplayedHyperStack())
                {
                    setOpenAsHyperStack(false);
                    new StackWindow(this);
                    setSlice(1);
                }
            }
            bool updateWin = isDisplayedHyperStack() && (this.nChannels != nChannels || this.nSlices != nSlices || this.nFrames != nFrames);
            bool newSingleImage = win != null && (win is StackWindow) && nChannels == 1 && nSlices == 1 && nFrames == 1;
            if (newSingleImage) updateWin = true;
            this.nChannels = nChannels;
            this.nSlices = nSlices;
            this.nFrames = nFrames;
            if (updateWin)
            {
                if (nSlices != getImageStackSize())
                    setOpenAsHyperStack(true);
                ip = null;
                img = null;
                setPositionWithoutUpdate(getChannel(), getSlice(), getFrame());
                if (isComposite()) ((CompositeImage)this).reset();
                new StackWindow(this);
            }
            dimensionsSet = true;
        }

        /** Returns the dimensions of this image (width, height, nChannels,
        nSlices, nFrames) as a 5 element int array. */
        public int[] getDimensions()
        {
            return getDimensions(true);
        }

        public int[] getDimensions(bool varify)
        {
            if (varify)
                verifyDimensions();
            int[] d = new int[5];
            d[0] = width;
            d[1] = height;
            d[2] = nChannels;
            d[3] = nSlices;
            d[4] = nFrames;
            return d;
        }

        void verifyDimensions()
        {
            int stackSize = getImageStackSize();
            if (nSlices == 1)
            {
                if (nChannels > 1 && nFrames == 1)
                    nChannels = stackSize;
                else if (nFrames > 1 && nChannels == 1)
                    nFrames = stackSize;
            }
            if (nChannels * nSlices * nFrames != stackSize)
            {
                nSlices = stackSize;
                nChannels = 1;
                nFrames = 1;
            }
        }

        /** Returns the current image type (ImagePlus.GRAY8, ImagePlus.GRAY16,
            ImagePlus.GRAY32, ImagePlus.COLOR_256 or ImagePlus.COLOR_RGB).
            @see #getBitDepth
        */
        public int getType()
        {
            return imageType;
        }

        /** Returns the bit depth, 8, 16, 24 (RGB) or 32, or 0 if the bit depth
        is unknown. RGB images actually use 32 bits per pixel. */
        public int getBitDepth()
        {
            ImageProcessor ip2 = ip;
            if (ip2 == null)
            {
                int bitDepth = 0;
                switch (imageType)
                {
                    case GRAY8: bitDepth = typeSet ? 8 : 0; break;
                    case COLOR_256: bitDepth = 8; break;
                    case GRAY16: bitDepth = 16; break;
                    case GRAY32: bitDepth = 32; break;
                    case COLOR_RGB: bitDepth = 24; break;
                }
                return bitDepth;
            }
            if (ip2 is ByteProcessor)
                return 8;
            else if (ip2 is ShortProcessor)
                return 16;

            else if (ip2 is ColorProcessor)
                return 24;

            else if (ip2 is FloatProcessor)
                return 32;
            return 0;
        }

        /** Returns the number of bytes per pixel. */
        public int getBytesPerPixel()
        {
            switch (imageType)
            {
                case GRAY16: return 2;
                case GRAY32: case COLOR_RGB: return 4;
                default: return 1;
            }
        }

        protected void setType(int type)
        {
            if ((type < 0) || (type > COLOR_RGB))
                return;
            int previousType = imageType;
            imageType = type;
            if (imageType != previousType)
            {
                if (win != null)
                    Menus.updateMenus();
                getLocalCalibration().setImage(this);
            }
            typeSet = true;
        }

        public void setTypeToColor256()
        {
            if (imageType == ImagePlus.GRAY8)
            {
                ImageProcessor ip2 = getProcessor();
                if (ip2 != null && ip2.getMinThreshold() == ImageProcessor.NO_THRESHOLD && ip2.isColorLut() && !ip2.isPseudoColorLut())
                {
                    imageType = COLOR_256;
                    typeSet = true;
                }
            }
        }


        /** Returns the string value from the "Info" property string
         * associated with 'key', or null if the key is not found.
         * Works with DICOM tags and Bio-Formats metadata.
         * @see #getNumericProperty
         * @see #getInfoProperty
         * @see #getProp
         * @see #setProp
        */
        public string getStringProperty(string key)
        {
            if (key == null)
                return null;
            //todo:
            // if (isDicomTag(key))
            //     return DicomTools.getTag(this, key);
            if (getStackSize() > 1)
            {
                ImageStack stack2 = getStack();
                string label = stack2.getSliceLabel(getCurrentSlice());
                if (label != null && label.IndexOf('\n') > 0)
                {
                    String value = getStringProperty(key, label);
                    if (value != null)
                        return value;
                }
            }
            object obj = getProperty("Info");
            if (obj == null || !(obj is string))
			return null;
            string info = (String)obj;
            return getStringProperty(key, info);
        }

        private bool isDicomTag(string key)
        {
            if (key.Length != 9 || key[4] != ',')
                return false;
            key = key.ToLower();
            for (int i = 0; i < 9; i++)
            {
                char c = i != 4 ? key[i] : '0';
                if (!(char.IsDigit(c) || (c == 'a' || c == 'b' || c == 'c' || c == 'd' || c == 'e' || c == 'f')))
                    return false;
            }
            return true;
        }

        /** Returns the numeric value from the "Info" property string
         * associated with 'key', or NaN if the key is not found or the
         * value associated with the key is not numeric. Works with
         * DICOM tags and Bio-Formats metadata.
         * @see #getStringProperty
         * @see #getInfoProperty
        */
        public double getNumericProperty(string key)
        {
            return Tools.parseDouble(getStringProperty(key));
        }

        private string getStringProperty(string key, string info)
        {
            int index1 = -1;
            index1 = findKey(info, key + ": "); // standard 'key: value' pair?
            if (index1 < 0) // Bio-Formats metadata?
                index1 = findKey(info, key + " = ");
            if (index1 < 0) // '=' with no spaces
                index1 = findKey(info, key + "=");
            if (index1 < 0) // otherwise not found
                return null;
            if (index1 == info.Length)
                return ""; //empty value at the end
            int index2 = info.IndexOf("\n", index1);
            if (index2 == -1)
                index2 = info.Length;
            string value = info.Substring(index1, index2 - index1);
            return value;
        }

        /** Find a key in a String (words merely ending with 'key' don't qualify).
        * @return index of first character after the key, or -1 if not found
        */
        private int findKey(string s, string key)
        {
            int i = s.IndexOf(key);
            if (i < 0)
                return -1; //key not found
            while (i > 0 && Char.IsLetterOrDigit(s[i - 1]))
                i = s.IndexOf(key, i + key.Length);
            if (i >= 0)
                return i + key.Length;
            else
                return -1;
        }

        /** Adds a key-value pair to this image's string properties.
         * The key-value pair is removed if 'value' is null. The 
         * properties persist if the image is saved in TIFF format.
         * Add a "HideInfo" property (e.g. set("HideInfo","true")) to
         * prevent the properties from being displayed by the
         * Image/Show Info command.
        */
        public void setProp(string key, string value)
        {
            if (key == null)
                return;
            if (imageProperties == null)
                imageProperties = new Dictionary<string, object>();
            if (value == null || value.Length == 0)
                imageProperties.Remove(key);
            else
            {
                imageProperties[key] = value;
                if (key.Equals("CompositeProjection"))
                    Channels.updateChannels();
            }
        }

        /** Saves a persistent numeric propery. The property is
         *  removed if 'value' is NaN.
         * @see #getNumericProp
        */
        public void setProp(string key, double value)
        {
            string svalue = "" + value;
            if (svalue.EndsWith(".0"))
                svalue = svalue.Substring(0, svalue.Length - 2);
            setProp(key, double.IsNaN(value) ? null : svalue);
        }

        /** Returns as a string the image property associated with the
         *  specified key or null if the property is not found.
         * @see #setProp
         * @see #getNumericProp
         * @see #getStringProperty
        */
        public string getProp(string key)
        {
            if (imageProperties == null)
                return getStringProperty(key);
            else
            {
                string value = (string)imageProperties[key];
                if (value == null)
                    value = getStringProperty(key);
                return value;
            }
        }

        /** Returns the numeric property associated with the specified key
         * or NaN if the property is not found.
         * @see #setProp(String,double)
         * @see #getProp
        */
        public double getNumericProp(String key)
        {
            if (imageProperties == null)
                return Double.NaN;
            else
                return Tools.parseDouble(getProp(key), Double.NaN);
        }

        /** Used for saving string properties in TIFF header. */
        public string[] getPropertiesAsArray()
        {
            if (imageProperties == null || imageProperties.Count == 0)
                return null;
            string[] props = new string[imageProperties.Count * 2];
            int index = 0;
            foreach (var key in imageProperties.Keys)
            {
                string value = imageProperties[key].ToString();
                props[index++] = key;
                props[index++] = value;
            }
            return props;
        }

        /** Returns information displayed by Image/Show Info command. */
        public string getPropsInfo()
        {
            if (imageProperties == null || imageProperties.Count == 0)
                return "0";
            string info2 = "";
            foreach (var key in imageProperties.Keys)
            {
                if (info2.Length > 50)
                {
                    info2 += "...";
                    break;
                }
                else
                    info2 += " " + key;
            }

            if (info2.Length > 1)
                info2 = " (" + info2.Substring(1) + ")";
            return imageProperties.Count + info2;
        }

        /** Creates a set of image properties from an array of strings.
         * @see #getPropertiesAsArray
         * @see #getProp(String)
         * @see #setProp(String,String)
        */
        public void setProperties(string[] props)
        {
            imageProperties = null;
            if (props == null)
                return;
            //IJ.log("setProperties: "+props.length+" "+getTitle());
            for (int i = 0; i < props.Length; i += 2)
            {
                string key = props[i];
                string value = props[i + 1];
                //IJ.log("   "+key+" "+value.length());
                setProp(key, value);
            }
        }

        /** Returns the "Info" property string, or null if it is not found.
         * @see #getProp
         * @see #setProp
        */
        public string getInfoProperty()
        {
            string info = null;
            object obj = getProperty("Info");
            if (obj != null && (obj is string)) {
                info = (String)obj;
                if (info.Length == 0)
                    info = null;
            }
            return info;
        }

        /** Returns the property associated with 'key', or null if it is not found.
         * @see #getProp
         * @see #setProp
         * @see #getStringProperty
         * @see #getNumericProperty
         * @see #getInfoProperty
        */
        public object getProperty(string key)
        {
            if (properties == null || !properties.ContainsKey(key))
                return null;
            else
                return properties[key];
        }

        /** Adds a key-value pair to this image's properties. The key
         * is removed from the properties table if value is null.
         * @see #getProp
         * @see #setProp
        */
        public void setProperty(string key, object value)
        {
            if (properties == null)
                properties = new Dictionary<string, object>();
            if (value == null)
                properties.Remove(key);
            else
            {
                if (properties.ContainsKey(key))
                {
                    properties[key] = value;
                }
                else
                {
                    properties.Add(key, value);
                }
            }
        }

        /** Returns 'true' if this is a hyperstack currently being displayed in a StackWindow. */
        public bool isDisplayedHyperStack()
        {
            return win != null && win is StackWindow && ((StackWindow)win).isHyperStack();
        }

        /** Returns the number of channels. */
        public int getNChannels()
        {
            verifyDimensions();
            return nChannels;
        }

        /** Returns the image depth (number of z-slices). */
        public int getNSlices()
        {
            verifyDimensions();
            return nSlices;
        }

        /** Returns the number of frames (time-points). */
        public int getNFrames()
        {
            verifyDimensions();
            return nFrames;
        }

        /** Returns 'true' if this image has more
         * than three dimensions.
        */
        public bool isHyperStack()
        {
            return getNDimensions() > 3;
        }

        /** Returns the number of dimensions (2, 3, 4 or 5). */
        public int getNDimensions()
        {
            int dimensions = 2;
            int[] dim = getDimensions(true);
            if (dim[2] > 1) dimensions++;
            if (dim[3] > 1) dimensions++;
            if (dim[4] > 1) dimensions++;
            return dimensions;
        }


        /** Returns an empty image stack that has the same
        width, height and color table as this image. */
        public ImageStack createEmptyStack()
        {
            ColorModel cm;
            if (ip != null)
                cm = ip.getColorModel();
            else
                cm = createLut().getColorModel();
            return new ImageStack(width, height, cm);
        }

        /** Returns the image stack. The stack may have only
            one slice. After adding or removing slices, call
            <code>setStack()</code> to update the image and
            the window that is displaying it.
            @see #setStack
        */
        public ImageStack getStack()
        {
            ImageStack s;
            if (stack == null)
            {
                s = createEmptyStack();
                ImageProcessor ip2 = getProcessor();
                if (ip2 == null)
                    return s;
                string label = getProp("Slice_Label");
                if (label == null)
                {
                    string info = (string)getProperty("Info");
                    label = info != null ? getTitle() + "\n" + info : null; // DICOM metadata
                }
                s.addSlice(label, ip2);
                s.update(ip2);
                this.stack = s;
                ip = ip2;
                oneSliceStack = true;
                setCurrentSlice(1);
            }
            else
            {
                s = stack;
                if (ip != null)
                {
                    Calibration cal = getCalibration();
                    if (cal.calibrated())
                        ip.setCalibrationTable(cal.getCTable());
                    else
                        ip.setCalibrationTable(null);
                }
                s.update(ip);
            }
            if (roi != null)
                s.setRoi(roi.getBounds());
            else
                s.setRoi(Rectangle.Empty);
            return s;
        }

        /** Returns the base image stack. */
        public ImageStack getImageStack()
        {
            if (stack == null)
                return getStack();
            else
            {
                stack.update(ip);
                return stack;
            }
        }

        /** Returns the current stack index (one-based) or 1 if this is a single image. */
        public int getCurrentSlice()
        {
            if (currentSlice < 1) setCurrentSlice(1);
            if (currentSlice > getStackSize())
                setCurrentSlice(getStackSize());
            return currentSlice;
        }

        void setCurrentSlice(int slice)
        {
            currentSlice = slice;
            int stackSize = getStackSize();
            if (nChannels == stackSize) updatePosition(currentSlice, 1, 1);
            if (nSlices == stackSize) updatePosition(1, currentSlice, 1);
            if (nFrames == stackSize) updatePosition(1, 1, currentSlice);
        }

        public int getChannel()
        {
            return position[0];
        }

        public int getSlice()
        {
            return position[1];
        }

        public int getFrame()
        {
            return position[2];
        }

        public void killStack()
        {
            //todo:
            // setStackNull();
            // trimProcessor();
        }

        /** Sets the current hyperstack position and updates the display,
            where 'channel', 'slice' and 'frame' are one-based indexes. */
        public void setPosition(int channel, int slice, int frame)
        {
            //IJ.log("setPosition: "+channel+"  "+slice+"  "+frame+"  "+noUpdateMode);
            verifyDimensions();
            if (channel < 0) channel = 0;
            if (slice < 0) slice = 0;
            if (frame < 0) frame = 0;
            if (channel == 0) channel = getC();
            if (slice == 0) slice = getZ();
            if (frame == 0) frame = getT();
            if (channel > nChannels) channel = nChannels;
            if (slice > nSlices) slice = nSlices;
            if (frame > nFrames) frame = nFrames;
            if (isDisplayedHyperStack())
                ((StackWindow)win).setPosition(channel, slice, frame);
            else
            {
                bool channelChanged = channel != getChannel();
                setSlice((frame - 1) * nChannels * nSlices + (slice - 1) * nChannels + channel);
                updatePosition(channel, slice, frame);
                if (channelChanged && isComposite() && !noUpdateMode)
                    updateImage();
            }
        }

        /** Set the current hyperstack position based on the stack index 'n' (one-based). */
        public void setPosition(int n)
        {
            int[] pos = convertIndexToPosition(n);
            setPosition(pos[0], pos[1], pos[2]);
        }

        /** Converts the stack index 'n' (one-based) into a hyperstack position (channel, slice, frame). */
        public int[] convertIndexToPosition(int n)
        {
            if (n < 1 || n > getStackSize())
                throw new ArgumentException("n out of range: " + n);
            int[] position = new int[3];
            int[] dim = getDimensions();
            position[0] = ((n - 1) % dim[2]) + 1;
            position[1] = (((n - 1) / dim[2]) % dim[3]) + 1;
            position[2] = (((n - 1) / (dim[2] * dim[3])) % dim[4]) + 1;
            return position;
        }

        /** Displays the specified stack image, where {@literal 1<=n<=stackSize}.
         * Does nothing if this image is not a stack.
         * @see #setPosition
         * @see #setC
         * @see #setZ
         * @see #setT
         */
        public void setSlice(int n)
        {
            if (stack == null || (n == currentSlice && ip != null))
            {
                if (!noUpdateMode)
                    updateAndRepaintWindow();
                return;
            }
            if (n >= 1 && n <= stack.size())
            {
                Roi roi = getRoi();
                if (roi != null)
                    roi.endPaste();
                if (isProcessor())
                {
                    if (currentSlice == 0) currentSlice = 1;
                    stack.setPixels(ip.getPixels(), currentSlice);
                }
                setCurrentSlice(n);
                object pixels = null;
                Overlay overlay2 = null;
                if (stack.isVirtual() && !((stack is FileInfoVirtualStack)|| (stack is AVI_Reader))) {
                    ImageProcessor ip2 = stack.getProcessor(currentSlice);
                    overlay2 = ip2 != null ? ip2.getOverlay() : null;
                    if (overlay2 != null)
                        setOverlay(overlay2);
                    if (stack is VirtualStack) {
                        Dictionary<string, object> props = ((VirtualStack)stack).getProperties();
                        if (props != null)
                            setProperty("FHT", props["FHT"]);
                    }
                    if (ip2 != null) pixels = ip2.getPixels();
                } 
                else
                {
                    pixels = stack.getPixels(currentSlice);
                }
                    
                if (ip != null && pixels != null)
                {
                    try
                    {
                        ip.setPixels(pixels);
                        ip.setSnapshotPixels(null);
                    }
                    catch (Exception e) { }
                }
                else
                {
                    ImageProcessor ip2 = stack.getProcessor(n);
                    if (ip2 != null) ip = ip2;
                }
                if (compositeImage && getCompositeMode() == IJ.COMPOSITE && ip != null)
                {
                    int channel = getC();
                    if (channel > 0 && channel <= getNChannels())
                        ip.setLut(((CompositeImage)this).getChannelLut(channel));
                }
                if (win != null && win is StackWindow)
				    ((StackWindow)win).updateSliceSelector();
                if (Prefs.autoContrast && nChannels == 1 && imageType != COLOR_RGB)
                {
                    //todo:
                    // (new ContrastEnhancer()).stretchHistogram(ip, 0.35, ip.getStats());
                    // ContrastAdjuster.update();
                    //IJ.showStatus(n+": min="+ip.getMin()+", max="+ip.getMax());
                }

                if (imageType == COLOR_RGB)
                {
                    //todo:
                    // ContrastAdjuster.update();
                }
                if (!noUpdateMode)
                    updateAndRepaintWindow();
                else
                    img = null;
            }
        }

        /** Sets the current hyperstack position without updating the display,
        where 'channel', 'slice' and 'frame' are one-based indexes. */
        public void setSliceWithoutUpdate(int n)
        {
            noUpdateMode = true;
            setSlice(n);
            noUpdateMode = false;
        }

        public void setPositionWithoutUpdate(int channel, int slice, int frame)
        {
            noUpdateMode = true;
            setPosition(channel, slice, frame);
            noUpdateMode = false;
        }

        /** Sets the hyperstack channel position (one based). */
        public void setC(int channel)
        {
            setPosition(channel, getZ(), getT());
        }

        /** Sets the hyperstack slice position (one based). */
        public void setZ(int slice)
        {
            setPosition(getC(), slice, getT());
        }

        /** Sets the hyperstack frame position (one based). */
        public void setT(int frame)
        {
            setPosition(getC(), getZ(), frame);
        }

        /** Returns the current hyperstack channel position. */
        public int getC()
        {
            return position[0];
        }

        /** Returns the current hyperstack slice position. */
        public int getZ()
        {
            return position[1];
        }

        /** Returns the current hyperstack frame position. */
        public int getT()
        {
            return position[2];
        }

        /** Returns that stack index (one-based) corresponding to the specified position. */
        public int getStackIndex(int channel, int slice, int frame)
        {
            if (channel < 1) channel = 1;
            if (channel > nChannels) channel = nChannels;
            if (slice < 1) slice = 1;
            if (slice > nSlices) slice = nSlices;
            if (frame < 1) frame = 1;
            if (frame > nFrames) frame = nFrames;
            return (frame - 1) * nChannels * nSlices + (slice - 1) * nChannels + channel;
        }

        /** Returns the ImageCanvas being used to
        display this image, or null. */
        public ImageCanvas getCanvas()
        {
            return win != null ? win.getCanvas() : flatteningCanvas;
        }

        /** Returns this image's Properties. May return null. */
        public Dictionary<string, object> getProperties()
        {
            return properties;
        }

        /** Creates a LookUpTable object that corresponds to this image. */
        public LookUpTable createLut()
        {
            ImageProcessor ip2 = getProcessor();
            if (ip2 != null)
                return new LookUpTable(ip2.getColorModel());
            else
                return new LookUpTable(LookUpTable.createGrayscaleColorModel(false));
        }

        /** Returns true is this image uses an inverting LUT that
        displays zero as white and 255 as black. */
        public bool isInvertedLut()
        {
            return ip != null && ip.isInvertedLut();
        }

        #region ROI

        /** Returns the current selection, or null if there is no selection. */
        public Roi getRoi()
        {
            return roi;
        }

        /** Assigns the specified ROI to this image and displays it. Any existing
    ROI is deleted if <code>roi</code> is null or its width or height is zero. */
        public void setRoi(Roi newRoi)
        {
            setRoi(newRoi, true);
        }

        /** Assigns 'newRoi'  to this image and displays it if 'updateDisplay' is true. */
        public void setRoi(Roi newRoi, bool updateDisplay)
        {
            if (newRoi == null)
            {
                deleteRoi();
                return;
            }
            //todo:
            // if (Recorder.record)
            // {
            //     Recorder recorder = Recorder.getInstance();
            //     if (recorder != null) recorder.imageUpdated(this);
            // }
            Rectangle bounds = newRoi.getBounds();
            if (newRoi.isVisible())
            {
                if ((newRoi is Arrow) && newRoi.getState() == Roi.CONSTRUCTING && bounds.Width == 0 && bounds.Height == 0) {
                    deleteRoi();
                    roi = newRoi;
                    return;
                }
                if (newRoi == null)
                {
                    deleteRoi();
                    return;
                }
                ImagePlus imp = newRoi.getImage();
                if (imp != null && imp.getID() != getID())
                    newRoi = (Roi)newRoi.clone();
                newRoi.setImage(null);
            }
            if (bounds.Width == 0 && bounds.Height == 0 && !(newRoi.getType() == Roi.POINT || newRoi.getType() == Roi.LINE))
            {
                deleteRoi();
                return;
            }
            roi = newRoi;
            if (ip != null)
            {
                ip.setMask(null);
                if (roi.isArea())
                    ip.setRoi(bounds);
                else
                    ip.resetRoi();
            }
            roi.setImage(this);
            if ((roi is PointRoi) && ((PointRoi)roi).addToOverlay()) {
                IJ.run(this, "Add Selection...", "");
                roi = null;
                return;
            }
            if (updateDisplay)
                draw();
            if (roi != null)
                roi.notifyListeners(RoiListener.RoiEvents.CREATED);
        }

        /** Creates a rectangular selection. */
        public void setRoi(int x, int y, int width, int height)
        {
            setRoi(new Rectangle(x, y, width, height));
        }

        /** Creates a rectangular selection. */
        public void setRoi(Rectangle r)
        {
            setRoi(new Roi(r.X, r.Y, r.Width, r.Height));
        }

        /** Starts the process of creating a new selection, where sx and sy are the
        starting screen coordinates. The selection type is determined by which tool in
        the tool bar is active. The user interactively sets the selection size and shape. */
        public void createNewRoi(int sx, int sy)
        {
            Roi previousRoi = roi;
            deleteRoi();   //also saves the roi as <code>Roi.previousRoi</code> if non-null
            Roi prevRoi = Roi.getPreviousRoi();
            if (prevRoi != null)
                prevRoi.setImage(previousRoi == null ? null : this); //with 'this' it will be recalled in case of ESC
            switch (ToolBar.getToolId())
            {
                case ToolBar.RECTANGLE:
                    if (ToolBar.getRectToolType() == ToolBar.ROTATED_RECT_ROI)
                        roi = new RotatedRectRoi(sx, sy, this);
                    else
                        roi = new Roi(sx, sy, this, ToolBar.getRoundRectArcSize());
                    break;
                case ToolBar.OVAL:
                    if (ToolBar.getOvalToolType() == ToolBar.ELLIPSE_ROI)
                        roi = new EllipseRoi(sx, sy, this);
                    else
                        roi = new OvalRoi(sx, sy, this);
                    break;
                case ToolBar.POLYGON:
                case ToolBar.POLYLINE:
                case ToolBar.ANGLE:
                    roi = new PolygonRoi(sx, sy, this);
                    break;
                case ToolBar.FREEROI:
                case ToolBar.FREELINE:
                    roi = new FreehandRoi(sx, sy, this);
                    break;
                case ToolBar.LINE:
                    if ("arrow".Equals(ToolBar.getToolName()))
                        roi = new Arrow(sx, sy, this);
                    else
                        roi = new Line(sx, sy, this);
                    break;
                case ToolBar.TEXT:
                    roi = new TextRoi(sx, sy, this);
                    ((TextRoi)roi).setPreviousTextRoi(previousRoi);
                    break;
                case ToolBar.POINT:
                    roi = new PointRoi(sx, sy, this);
                    if (Prefs.pointAddToOverlay)
                    {
                        int measurements = Analyzer.getMeasurements();
                        if (!(Prefs.pointAutoMeasure && (measurements & Measurements.ADD_TO_OVERLAY) != 0))
                            IJ.run(this, "Add Selection...", "");
                        Overlay overlay2 = getOverlay();
                        if (overlay2 != null)
                            overlay2.drawLabels(!Prefs.noPointLabels);
                        Prefs.pointAddToManager = false;
                    }
                    if (Prefs.pointAutoMeasure || (Prefs.pointAutoNextSlice && !Prefs.pointAddToManager))
                        IJ.run(this, "Measure", "");
                    if (Prefs.pointAddToManager)
                    {
                        IJ.run(this, "Add to Manager ", "");
                        ImageCanvas ic = getCanvas();
                        if (ic != null)
                        {
                            RoiManager rm = RoiManager.getInstance();
                            if (rm != null)
                            {
                                // if (Prefs.noPointLabels)
                                //     rm.runCommand("show all without labels");
                                // else
                                //     rm.runCommand("show all with labels");
                            }
                        }
                    }
                    if (Prefs.pointAutoNextSlice && getStackSize() > 1)
                    {
                        bool order = Prefs.reverseNextPreviousOrder;
                        Prefs.reverseNextPreviousOrder = true;
                        IJ.run(this, "Next Slice [>]", "");
                        Prefs.reverseNextPreviousOrder = order;
                        deleteRoi();
                    }
                    break;
            }

            if (roi != null)
            {
                // roi.notifyListeners(RoiListener.CREATED);
            }
        }

        /** Deletes the current region of interest. Makes a copy of the ROI
        so it can be recovered by Edit/Selection/Restore Selection. */
        public void deleteRoi()
        {
            if (roi == null)
                return;
            saveRoi();
            if (!(IJ.altKeyDown() || IJ.shiftKeyDown()))
            {
                RoiManager rm = RoiManager.getRawInstance();
                if (rm != null)
                    rm.deselect(roi);
            }
            if (roi != null)
                roi.notifyListeners(RoiListener.RoiEvents.DELETED);
            roi = null;
            if (ip != null)
                ip.resetRoi();
            draw();
        }

        /** Removes the spatial scaling of this image. */
        public void removeScale()
        {
            Calibration cal = getCalibration();
            cal.pixelWidth = 1.0;
            cal.pixelHeight = 1.0;
            cal.pixelDepth = 1.0;
            cal.setUnit("pixel");
            ImageWindow win = getWindow();
            if (win!=null)
                win.Invalidate();
        }

        public bool okToDeleteRoi()
        {
            //todo:
            // if (roi != null && (roi is PointRoi) && getWindow() != null && ((PointRoi)roi).promptBeforeDeleting()) {
            //     int npoints = ((PolygonRoi)roi).getNCoordinates();
            //     int counters = ((PointRoi)roi).getNCounters();
            //     string msg = "Delete this multi-point selection (" + npoints + " points, " + counters + " counter" + (counters > 1 ? "s" : "") + ")?";
            //     GenericDialog gd = new GenericDialog("Delete Points?");
            //     gd.addMessage(msg + "\nRestore using Edit>Selection>Restore Selection.");
            //     gd.addHelp(PointToolOptions.help);
            //     gd.setOKLabel("Keep");
            //     gd.setCancelLabel("Delete");
            //     gd.showDialog();
            //     if (gd.wasOKed())
            //         return false;
            // }
            return true;
        }

        /** Deletes the current region of interest. */
        public void killRoi()
        {
            deleteRoi();
        }

        /** Deletes the current region of interest. */
        public void resetRoi()
        {
            deleteRoi();
        }

        public void saveRoi()
        {
            Roi roi2 = roi;
            if (roi2 != null)
            {
                roi2.endPaste();
                Rectangle r = roi2.getBounds();
                if ((r.Width > 0 || r.Height > 0))
                {
                    Roi.setPreviousRoi(roi2);
                    if (IJ.debugMode) IJ.log("saveRoi: " + roi2);
                }
                if ((roi2 is PointRoi) && ((PointRoi)roi2).promptBeforeDeleting()) {
                    PointRoi.savedPoints = (PointRoi)roi2.clone();
                    if (IJ.debugMode) IJ.log("saveRoi: saving multi-point selection");
                }
            }
        }

        public void restoreRoi()
        {
            if (ToolBar.getToolId()==ToolBar.POINT && PointRoi.savedPoints!=null)
            {
                roi = (Roi)PointRoi.savedPoints.clone();
                draw();
                roi.notifyListeners(RoiListener.RoiEvents.MODIFIED);
                return;
            }
            Roi previousRoi = Roi.getPreviousRoi();
            if (previousRoi!=null)
            {
                Roi pRoi = previousRoi;
                Rectangle r = pRoi.getBounds();
                if (r.Width<=width||r.Height<=height||(r.X<width&&r.Y<height)||isSmaller(pRoi))
                { // will it (mostly) fit in this image?
                    roi = (Roi)pRoi.clone();
                    roi.setImage(this);
                    if (r.X>=width || r.Y>=height || (r.X+r.Width)<0 || (r.Y+r.Height)<0) // does it need to be moved?
                        roi.setLocation((width-r.Width)/2, (height-r.Height)/2);
                    else if (r.Width==width && r.Height==height) // is it the same size as the image
                        roi.setLocation(0, 0);
                    draw();
                    roi.notifyListeners(RoiListener.RoiEvents.MODIFIED);
                }
            }
        }

        bool isSmaller(Roi r)
        {
            ImageProcessor mask = r.getMask();
            if (mask==null) return false;
            mask.setThreshold(255, 255, ImageProcessor.NO_LUT_UPDATE);
            ImageStatistics stats = ImageStatistics.getStatistics(mask, MEAN+LIMIT, null);
            return stats.area<=width*height;
        }
        #endregion


        #region statistics
        /** Returns an ImageStatistics object generated using the standard
            measurement options (AREA, MEAN, STD_DEV, MODE, MIN_MAX, RECT).
            @see ij.measure.Measurements
        */
        public ByteProcessor createRoiMask()
        {
            Roi roi2 = getRoi();
            Overlay overlay2 = getOverlay();
            if (roi2 == null && overlay2 == null)
                throw new ArgumentException("ROI or overlay required");
            ByteProcessor mask = new ByteProcessor(getWidth(), getHeight());
            mask.setColor(255);
            if (roi2 != null)
            {
                mask.fill(roi2);
            }
            else if (overlay2 != null)
            {
                if (overlay2.size() == 1 && overlay2.get(0) is ImageRoi iRoi)
                {
                    ImageProcessor ip2 = iRoi.getProcessor();
                    if (ip2 != null && ip2.getWidth() == mask.getWidth() && ip2.getHeight() == mask.getHeight())
                    {
                        for (int i = 0; i < ip2.getPixelCount(); i++)
                        {
                            if (ip2.get(i) != 0)
                                mask.set(i, 255);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < overlay2.size(); i++)
                        mask.fill(overlay2.get(i));
                }
            }
            mask.setThreshold(255, 255, ImageProcessor.NO_LUT_UPDATE);
            return mask;
        }

        public ByteProcessor createThresholdMask()
        {
            ByteProcessor mask = Plugin.Thresholder.createMask(this);
            mask.setThreshold(255, 255, ImageProcessor.NO_LUT_UPDATE);
            return mask;
        }

        public ImageStatistics getStatistics()
        {
            return getStatistics(AREA + MEAN + STD_DEV + MODE + MIN_MAX + RECT);
        }

        public ImageStatistics getAllStatistics()
        {
            return getStatistics(ALL_STATS + LIMIT);
        }

        /** Returns an ImageStatistics object generated using the
            specified measurement options.
            @see ij.measure.Measurements
        */
        public ImageStatistics getStatistics(int mOptions)
        {
            return getStatistics(mOptions, 256, 0.0, 0.0);
        }

        /** Returns an ImageStatistics object generated using the
        specified measurement options and histogram bin count.  */
        public ImageStatistics getStatistics(int mOptions, int nBins)
        {
            return getStatistics(mOptions, nBins, 0.0, 0.0);
        }

        /** Returns an ImageStatistics object generated using the
        specified measurement options, histogram bin count
        and histogram range. */
        public ImageStatistics getStatistics(int mOptions, int nBins, double histMin, double histMax)
        {
            ImageProcessor ip2 = ip;
            int bitDepth = getBitDepth();
            if (nBins != 256 && (bitDepth == 8 || bitDepth == 24))
                ip2 = ip.convertToShort(false);
            Roi roi2 = roi;
            if (roi2 == null)
                ip2.resetRoi();
            else if (roi2.isArea())
                ip2.setRoi(roi2);
            else if ((roi2 is PointRoi) && roi2.size() == 1) {
                //todo:
                // needed to be consistent with ImageProcessor.getStatistics()
                // FloatPolygon p = roi2.getFloatPolygon();
                // ip2.setRoi((int)p.xpoints[0], (int)p.ypoints[0], 1, 1);
            }
            ip2.setHistogramSize(nBins);
            Calibration cal = getCalibration();
            if (getType() == GRAY16 && !(histMin == 0.0 && histMax == 0.0))
            {
                histMin = cal.getRawValue(histMin);
                histMax = cal.getRawValue(histMax);
            }
            ip2.setHistogramRange(histMin, histMax);
            ImageStatistics stats = ImageStatistics.getStatistics(ip2, mOptions, cal);
            ip2.setHistogramSize(256);
            ip2.setHistogramRange(0.0, 0.0);
            return stats;
        }
        #endregion

        /** Returns a FileInfo object containing information, including the
            pixel array, needed to save this image. Use getOriginalFileInfo()
            to get a copy of the FileInfo object used to open the image.
            @see ij.io.FileInfo
            @see #getOriginalFileInfo
            @see #setFileInfo
        */
        public IO.FileInfo getFileInfo()
        {
            IO.FileInfo fi = new IO.FileInfo();
            fi.width = width;
            fi.height = height;
            fi.nImages = getStackSize();
            if (compositeImage)
                fi.nImages = getImageStackSize();
            fi.whiteIsZero = isInvertedLut();
            fi.intelByteOrder = false;
            if (fi.nImages==1 && ip!=null)
                fi.pixels = ip.getPixels();
            else if (stack!=null)
                fi.pixels = stack.getImageArray();
            Calibration cal = getCalibration();
            if (cal.scaled())
            {
                fi.pixelWidth = cal.pixelWidth;
                fi.pixelHeight = cal.pixelHeight;
                fi.unit = cal.getUnit();
            }
            if (fi.nImages>1)
                fi.pixelDepth = cal.pixelDepth;
            fi.frameInterval = cal.frameInterval;
            if (cal.calibrated())
            {
                fi.calibrationFunction = cal.getFunction();
                fi.coefficients = cal.getCoefficients();
                fi.valueUnit = cal.getValueUnit();
            }
            else if (!Calibration.DEFAULT_VALUE_UNIT.Equals(cal.getValueUnit()))
                fi.valueUnit = cal.getValueUnit();

            switch (imageType)
            {
                case GRAY8:
                case COLOR_256:
                    LookUpTable lut = createLut();
                    bool customLut = !lut.isGrayscale() || (ip!=null&&!ip.isDefaultLut());
                    if (imageType==COLOR_256 || customLut)
                        fi.fileType = IO.FileInfo.COLOR8;
                    else
                        fi.fileType = IO.FileInfo.GRAY8;
                    addLut(lut, fi);
                    break;
                case GRAY16:
                    if (compositeImage && fi.nImages==3)
                    {
                        if ("Red".Equals(getStack().getSliceLabel(1)))
                            fi.fileType = IO.FileInfo.RGB48;
                        else
                            fi.fileType = IO.FileInfo.GRAY16_UNSIGNED;
                    }
                    else
                        fi.fileType = IO.FileInfo.GRAY16_UNSIGNED;
                    if (!compositeImage)
                    {
                        lut = createLut();
                        if (!lut.isGrayscale() || (ip!=null&&!ip.isDefaultLut()))
                            addLut(lut, fi);
                    }
                    break;
                case GRAY32:
                    fi.fileType = IO.FileInfo.GRAY32_FLOAT;
                    if (!compositeImage)
                    {
                        lut = createLut();
                        if (!lut.isGrayscale() || (ip!=null&&!ip.isDefaultLut()))
                            addLut(lut, fi);
                    }
                    break;
                case COLOR_RGB:
                    fi.fileType = IO.FileInfo.RGB;
                    break;
                default:
                    break;
            }
            return fi;
        }

        private void addLut(LookUpTable lut, IO.FileInfo fi)
        {
            fi.lutSize = lut.getMapSize();
            fi.reds = lut.getReds();
            fi.greens = lut.getGreens();
            fi.blues = lut.getBlues();
        }

        /** Returns the FileInfo object that was used to open this image.
            Returns null for images created using the File/New command.
            @see ij.io.FileInfo
            @see #getFileInfo
        */
        public IO.FileInfo getOriginalFileInfo()
        {
            if (fileInfo == null & url != null)
            {
                fileInfo = new IO.FileInfo();
                fileInfo.width = width;
                fileInfo.height = height;
                fileInfo.url = url;
                fileInfo.directory = null;
            }
            return fileInfo;
        }

        /** Sets the ImageProcessor, Roi, AWT Image and stack image
            arrays to null. Does nothing if the image is locked. */
        public void flush()
        {
            notifyListeners(CLOSED);
            if (locked || ignoreFlush) return;
            ip = null;
            if (roi!=null) roi.setImage(null);
            roi = null;
            if (stack!=null && stack.viewers(-1)<=0)
            {
                Object[] arrays = stack.getImageArray();
                if (arrays!=null)
                {
                    for (int i = 0; i<arrays.Length; i++)
                        arrays[i] = null;
                }
                //todo:
                // if (isComposite())
                //     ((CompositeImage)this).setChannelsUpdated(); //flush
            }
            setStackNull();
            img = null;
            win = null;
            if (roi!=null) roi.setImage(null);
            roi = null;
            properties = null;
            //calibration = null;
            overlay = null;
            flatteningCanvas = null;
        }

        public void setIgnoreFlush(bool ignoreFlush)
        {
            this.ignoreFlush = ignoreFlush;
        }

        /** Returns a copy of this image or stack.
        * @see #crop
        * @see ij.plugin.Duplicator#run
        */
        public void revert()
        {
            if (getStackSize() > 1 && getStack().isVirtual())
            {
                int thisSlice = currentSlice;
                currentSlice = 0;
                setSlice(thisSlice);
                return;
            }
            IO.FileInfo fi = getOriginalFileInfo();
            bool isFileInfo = fi != null && fi.fileFormat != IO.FileInfo.UNKNOWN;
            if (!isFileInfo && url == null)
                return;
            if (fi != null && fi.directory == null && url == null)
                return;
            if (ij != null && changes && isFileInfo && !Macros.Interpreter.isBatchMode() && !IJ.isMacro() && !IJ.altKeyDown())
            {
                if (!IJ.showMessageWithCancel("Revert?", "Revert to saved version of\n\"" + getTitle() + "\"?"))
                    return;
            }
            Roi saveRoi = null;
            if (roi != null)
            {
                roi.endPaste();
                saveRoi = (Roi)roi.clone();
            }
            trimProcessor();
            new IO.FileOpener(fi).revertToSaved(this);
            if (Prefs.useInvertingLut && getBitDepth() == 8 && ip != null && !ip.isInvertedLut() && !ip.isColorLut())
                invertLookupTable();
            if (getProperty("FHT") != null)
            {
                properties?.Remove("FHT");
                if (getTitle().StartsWith("FFT of "))
                    setTitle(getTitle().Substring(7));
            }
            Plugin.Frame.ContrastAdjuster.update();
            if (saveRoi != null) setRoi(saveRoi);
            repaintWindow();
            IJ.ShowStatus("");
            changes = false;
            notifyListeners(UPDATED);
        }

        public ImagePlus duplicate()
        {
            Roi roi = getRoi();
            deleteRoi();
            ImagePlus imp2 = (new Duplicator()).run(this);
            setRoi(roi);
            return imp2;
        }

        /** Returns a copy this image or stack slice, cropped if there is an ROI.
         * @see #duplicate
         * @see ij.plugin.Duplicator#crop
        */
        public ImagePlus crop()
        {
            return (new Duplicator()).crop(this);
        }


        /** Returns a cropped copy this image or stack, where 'options'
         * can be "stack", "slice", "whole-slice" or a range (e.g., "20-30").
         * @see #duplicate
         * @see #crop
         * @see ij.plugin.Duplicator#crop
        */
        public ImagePlus crop(string options)
        {
            int stackSize = getStackSize();
            if (options==null || options.Contains("stack"))
                return (new Duplicator()).run(this);
            else if (options.Contains("whole"))
            {
                Roi saveRoi = getRoi();
                if (saveRoi!=null)
                    this.roi = null;
                ImagePlus imp2 = crop();
                if (saveRoi!=null)
                    this.roi = saveRoi;
                return imp2;
            }
            else if (options.Contains("slice") || stackSize==1)
                return crop();
            else
            {
                string[] range = Tools.split(options, " -");
                if (range.Length!=2)
                    return crop();
                double s1 = Tools.parseDouble(range[0]);
                double s2 = Tools.parseDouble(range[1]);
                if (double.IsNaN(s1) || double.IsNaN(s2))
                    return crop();
                if (s1<1) s1 = 1;
                if (s2>stackSize) s2 = stackSize;
                if (s1>s2) { s1=1; s2=stackSize; }
                return new Duplicator().run(this, (int)s1, (int)s2);
            }
        }

        /** Returns an array of cropped images based on the provided
         * list of rois. 'options' applies with stacks and can be "stack",
        * "slice" or a range (e.g., "20-30").
         * @see #crop(ij.gui.Roi[])
        */
        public ImagePlus[] crop(Roi[] rois, string options)
        {
            int nRois = rois.Length;
            ImagePlus[] cropImps = new ImagePlus[nRois];
            for (int i = 0; i<nRois; i++)
            {
                Roi cropRoi = rois[i];
                String name = cropRoi.getName();
                if (options.Contains("slice") && this.getStackSize()>1)
                {
                    int position = cropRoi.getPosition();
                    this.setSlice(position); // no effect if roi position is undefined (=0), ok
                }
                this.setRoi(cropRoi);
                ImagePlus cropped = this.crop(options);
                if (cropRoi.getType()!=Roi.RECTANGLE)
                {
                    Roi cropRoi2 = (Roi)cropRoi.clone();
                    cropRoi2.setLocation(0, 0);
                    cropped.setRoi(cropRoi2);
                }
                String name2 = IJ.pad(i+1, 3)+"_"+this.getTitle();
                cropped.setTitle(name!=null ? name : name2);
                cropped.setOverlay(null);
                cropImps[i] = cropped;
            }
            return cropImps;
        }

        /** Multi-roi cropping with default "slice" option. */
        public ImagePlus[] crop(Roi[] rois)
        {
            return this.crop(rois, "slice");
        }

        /** Saves the contents of the ROIs in this overlay as separate images,
         * where 'directory' is the directory path and 'format' is "tif", "png" or "jpg".
        * Set 'format' to "show" and the images will be displayed in a stack
        * and not saved.
        */
        public void cropAndSave(Roi[] rois, String directory, String format)
        {
            //todo:
            // ImagePlus[] images = crop(rois);
            // if (format==null) format = "";
            // if (format.Contains("show"))
            // {
            //     ImageStack stack = ImageStack.create(images);
            //     new ImagePlus("CROPPED_"+getTitle(), stack).show();
            //     return;
            // }
            // String fileFormat = "tif";
            // if (format.Contains("png")) fileFormat = "png";
            // if (format.Contains("jpg")) fileFormat = "jpg";
            // for (int i = 0; i<images.Length; i++)
            // {
            //     Rectangle bounds = rois[i].getBounds();
            //     String title = IJ.pad(bounds.x, 4)+"-"+IJ.pad(bounds.y, 4);
            //     String path = directory + title + "." + fileFormat;
            //     IJ.saveAs(images[i], fileFormat, path);
            // }
        }

        /** Returns a new ImagePlus with this image's attributes
        (e.g. spatial scale), but no image. */
        public ImagePlus createImagePlus()
        {
            ImagePlus imp2 = new ImagePlus();
            imp2.setType(getType());
            imp2.setCalibration(getCalibration());
            string info = (string)getProperty("Info");
            if (info != null)
                imp2.setProperty("Info", info);
            imp2.setProperties(getPropertiesAsArray());
            IO.FileInfo fi = getOriginalFileInfo();
            if (fi != null)
            {
                fi = (IO.FileInfo)fi.clone();
                fi.directory = null;
                fi.url = null;
                imp2.setFileInfo(fi);
            }
            return imp2;
        }

        /** This method has been replaced by IJ.createHyperStack(). */
        public ImagePlus createHyperStack(String title, int channels, int slices, int frames, int bitDepth)
        {
            int size = channels*slices*frames;
            ImageStack stack2 = new ImageStack(width, height, size); // create empty stack
            ImageProcessor ip2 = null;
            switch (bitDepth)
            {
                case 8: ip2 = new ByteProcessor(width, height); break;
                case 16: ip2 = new ShortProcessor(width, height); break;
                case 24: ip2 = new ColorProcessor(width, height); break;
                case 32: ip2 = new FloatProcessor(width, height); break;
                default: throw new ArgumentException("Invalid bit depth");
            }
            stack2.setPixels(ip2.getPixels(), 1); // can't create ImagePlus will null 1st image
            ImagePlus imp2 = new ImagePlus(title, stack2);
            stack2.setPixels(null, 1);
            imp2.setDimensions(channels, slices, frames);
            imp2.setCalibration(getCalibration());
            imp2.setOpenAsHyperStack(true);
            return imp2;
        }

        /** Copies the calibration of the specified image to this image. */
        public void copyScale(ImagePlus imp)
        {
            if (imp!=null && globalCalibration==null)
                setCalibration(imp.getCalibration());
        }

        /** Used internally. */
        public void copyAttributes(ImagePlus imp)
        {
            if (IJ.debugMode) IJ.log("copyAttributes: "+imp.getID()+"  "+this.getID()+" "+imp+"   "+this);
            if (imp==null || imp.getWindow()!=null)
                throw new ArgumentException("Source image is null or displayed");
            ID = imp.getID();
            setTitle(imp.getTitle());
            setCalibration(imp.getCalibration());
            IO.FileInfo fi = imp.getOriginalFileInfo();
            if (fi!=null)
                setFileInfo(fi);
            object info = imp.getProperty("Info");
            if (info!=null)
                setProperty("Info", imp.getProperty("Info"));
            setProperties(imp.getPropertiesAsArray());
            object plot = imp.getProperty(Plot.PROPERTY_KEY);
            if (plot != null)
                setProperty(Plot.PROPERTY_KEY, plot);
        }

        /** Calls System.currentTimeMillis() to save the current
        time so it can be retrieved later using getStartTime()
        to calculate the elapsed time of an operation. */
        public void startTiming()
        {
            startTime = DateTime.Now.Ticks;
        }

        /** Returns the time in milliseconds when
        startTiming() was last called. */
        public long getStartTime()
        {
            return startTime;
        }

        /** Returns this image's calibration. */
        public Calibration getCalibration()
        {
            //IJ.log("getCalibration: "+globalCalibration+" "+calibration);
            if (globalCalibration != null && !ignoreGlobalCalibration)
            {
                Calibration gc = globalCalibration.copy();
                gc.setImage(this);
                return gc;
            }
            else
            {
                if (calibration == null)
                    calibration = new Calibration(this);
                return calibration;
            }
        }

        /** Sets this image's calibration. */
        public void setCalibration(Calibration cal)
        {
            if (cal == null)
                calibration = null;
            else
            {
                calibration = cal.copy();
                calibration.setImage(this);
            }
        }

        /** Sets the system-wide calibration. */
        public void setGlobalCalibration(Calibration global)
        {
            //IJ.log("setGlobalCalibration: "+calibration);
            if (global == null)
                globalCalibration = null;
            else
                globalCalibration = global.copy();
        }

        /** Returns the system-wide calibration, or null. */
        public Calibration getGlobalCalibration()
        {
            return globalCalibration;
        }

        /** This is a version of getGlobalCalibration() that can be called from a static context. */
        public static Calibration getStaticGlobalCalibration()
        {
            return globalCalibration;
        }

        /** Returns this image's local calibration, ignoring
        the "Global" calibration flag. */
        public Calibration getLocalCalibration()
        {
            if (calibration == null)
                calibration = new Calibration(this);
            return calibration;
        }

        public void setIgnoreGlobalCalibration(bool ignoreGlobalCalibration)
        {
            this.ignoreGlobalCalibration = ignoreGlobalCalibration;
        }

        /** Displays the cursor coordinates and pixel value in the status bar.
         * Called by ImageCanvas when the mouse moves.
        */
        public void mouseMoved(int x, int y)
        {
            Roi roi2 = getRoi();
            //todo:
            // if (ij != null && !IJ.statusBarProtected() && (roi2 == null || roi2.getState() == Roi.NORMAL))
            //     ij.showStatus(getLocationAsString(x, y) + getValueAsString(x, y));
        }

        /** Redisplays the (x,y) coordinates and pixel value (which may
         * have changed) in the status bar. Called by the Next Slice and
         * Previous Slice commands to update the z-coordinate and pixel value.
        */
        public void updateStatusbarValue()
        {
            // ImageCanvas ic = getCanvas();
            // Point loc = ic!=null ? ic.getCursorLoc() : null;
            // if (loc!=null)
            //     mouseMoved(loc.x, loc.y);
        }

        String getFFTLocation(int x, int y, Calibration cal)
        {
            double center = width/2.0;
            double r = Math.Sqrt((x-center)*(x-center) + (y-center)*(y-center));
            double theta = Math.Atan2(y-center, x-center);
            theta = theta*180.0/Math.PI;
            if (theta<0) theta=360.0+theta;
            String s = "r=";
            if (r<1.0)
                return s+"Infinity/c (0)"; //origin ('DC offset'), no angle
            else if (cal.scaled())
                s += IJ.d2s((width/r)*cal.pixelWidth, 2) + " " + cal.getUnit() + "/c (" + IJ.d2s(r, 0) + ")";
            else
                s += IJ.d2s(width/r, 2) + " p/c (" + IJ.d2s(r, 0) + ")";
            s += ", theta= " + IJ.d2s(theta, 2) + IJ.degreeSymbol;
            return s;
        }

        /** Converts the current cursor location to a string. */
        public String getLocationAsString(int x, int y)
        {
            Calibration cal = getCalibration();
            if (getProperty("FHT")!=null)
                return getFFTLocation(x, height-y, cal);
            String xx = "", yy = "";
            if (cal.scaled())
            {
                xx = " ("+x+")";
                yy = " ("+y+")";
            }
            String s = " x="+d2s(cal.getX(x)) + xx + ", y=" + d2s(cal.getY(y, height)) + yy;
            if (getStackSize()>1)
            {
                Roi roi2 = getRoi();
                if (roi2==null || roi2.getState()==Roi.NORMAL)
                {
                    int z = isDisplayedHyperStack() ? getSlice()-1 : getCurrentSlice()-1;
                    String zz = cal.scaled()&&cal.getZ(z)!=z ? " ("+z+")" : "";
                    s += ", z="+d2s(cal.getZ(z))+zz;
                }
            }
            return s;
        }

        private String d2s(double n)
        {
            return n==(int)n ? ((int)n).ToString() : IJ.d2s(n);
        }

        public int[] getPixel(int x, int y)
        {
            int[] pvalue = new int[4];
            int type = getType();
            switch (type)
            {
                case GRAY8:
                case COLOR_256:
                    int index = 0;
                    if (ip != null)
                        index = ip.getPixel(x, y);
                    else if (img is Bitmap bmp8 && x >= 0 && y >= 0 && x < bmp8.Width && y < bmp8.Height)
                        index = bmp8.GetPixel(x, y).R;
                    if (type != COLOR_256)
                    {
                        pvalue[0] = index;
                        return pvalue;
                    }
                    pvalue[3] = index;
                    if (ip != null)
                    {
                        ColorModel cm = ip.getColorModel();
                        int rgb = cm != null ? cm.getRGB(index) : index;
                        pvalue[0] = (rgb >> 16) & 0xff;
                        pvalue[1] = (rgb >> 8) & 0xff;
                        pvalue[2] = rgb & 0xff;
                    }
                    break;
                case COLOR_RGB:
                    if (ip != null && ip.getNChannels() == 1)
                    {
                        pvalue[0] = ip.getPixel(x, y);
                        return pvalue;
                    }
                    int c = 0;
                    if (type == COLOR_RGB && ip != null)
                        c = ip.getPixel(x, y);
                    else if (img is Bitmap bmp32 && x >= 0 && y >= 0 && x < bmp32.Width && y < bmp32.Height)
                        c = bmp32.GetPixel(x, y).ToArgb();
                    pvalue[0] = (c & 0xff0000) >> 16;
                    pvalue[1] = (c & 0xff00) >> 8;
                    pvalue[2] = c & 0xff;
                    break;
                case GRAY16:
                case GRAY32:
                    if (ip != null)
                        pvalue[0] = ip.getPixel(x, y);
                    break;
            }
            return pvalue;
        }

        private string getValueAsString(int x, int y)
        {
            if (win != null && win is PlotWindow)
                return "";
            Calibration cal = getCalibration();
            int[] v = getPixel(x, y);
            int type = getType();
            switch (type)
            {
                case GRAY8:
                case GRAY16:
                case COLOR_256:
                    if (type == COLOR_256)
                    {
                        if (cal.getCValue(v[3]) == v[3]) // not calibrated
                            return ", index=" + v[3] + ", value=" + v[0] + "," + v[1] + "," + v[2];
                        else
                            v[0] = v[3];
                    }
                    double cValue = cal.getCValue(v[0]);
                    if (cValue == v[0])
                        return ", value=" + v[0];
                    else
                        return ", value=" + IJ.d2s(cValue) + " (" + v[0] + ")";
                case GRAY32:
                    double value = BitConverter.Int32BitsToSingle(v[0]);
                    string s = (int)value == value ? IJ.d2s(value, 0) + ".0" : IJ.d2s(value, 4, 7);
                    return ", value=" + s;
                case COLOR_RGB:
                    if (ip != null && ip.getNChannels() == 1)
                        return ", value=" + v[0];
                    else
                    {
                        string hex = Colors.colorToString(Color.FromArgb(v[0], v[1], v[2]));
                        return ", value=" + IJ.pad(v[0], 3) + "," + IJ.pad(v[1], 3) + "," + IJ.pad(v[2], 3) + " (" + hex + ")";
                    }
                default:
                    return "";
            }
        }
        /** Copies the contents of the current selection to the internal
            clipboard and then clears the selection. */
        public void cut()
        {
            copy(true);
        }

        /** Copies the contents of the current selection, or the entire
            image if there is no selection, to the internal clipboard. */
        public void copy()
        {
            copy(false);
        }

        /** Copies the contents of the current selection to the internal clipboard.
        Copies the entire image if there is no selection. Also clears
        the selection if <code>cut</code> is true. */
        public void copy(bool cut)
        {
            Roi roi = getRoi();
            if (roi != null && !roi.isArea())
                roi = null;
            if (cut && roi == null && !IJ.isMacro())
            {
                IJ.error("Edit>Cut", "This command requires an area selection");
                return;
            }
            bool batchMode = Interpreter.isBatchMode();
            string msg = (cut) ? "Cut" : "Copy";
            if (!batchMode) IJ.ShowStatus(msg + "ing...");
            ImageProcessor ip = getProcessor();
            ImageProcessor ip2;
            ip2 = ip.crop();
            clipboard = new ImagePlus("Clipboard", ip2);
            if (roi != null)
                clipboard.setRoi((Roi)roi.clone());
            if (cut)
            {
                ip.snapshot();
                ip.setColor(ToolBar.getBackgroundColor());
                ip.fill();
                if (roi != null && roi.getType() != Roi.RECTANGLE)
                {
                    getMask();
                    ip.reset(ip.getMask());
                }
                setColor(ToolBar.getForegroundColor());
                Undo.setup(Undo.FILTER, this);
                updateAndDraw();
            }
            int bytesPerPixel = 1;
            switch (clipboard.getType())
            {
                case ImagePlus.GRAY16:
                    bytesPerPixel = 2;
                    break;
                case ImagePlus.GRAY32:
                case ImagePlus.COLOR_RGB:
                    bytesPerPixel = 4;
                    break;
            }
            if (!batchMode)
            {
                msg = (cut) ? "Cut" : "Copy";
                IJ.ShowStatus(msg + ": " + (clipboard.getWidth() * clipboard.getHeight() * bytesPerPixel) / 1024 + "k");
            }
        }

        /** Inserts the contents of the internal clipboard into this image. If there
        is a selection the same size as the image on the clipboard, the image is inserted
        into that selection, otherwise the selection is inserted into the center of the image.*/
        public void paste()
        {
            if (clipboard==null)
                return;
            int cType = clipboard.getType();
            int iType = getType();
            int w = clipboard.getWidth();
            int h = clipboard.getHeight();
            Roi cRoi = clipboard.getRoi();
            Rectangle r = Rectangle.Empty;
            Rectangle cr = Rectangle.Empty;
            Roi roi = getRoi();
            if (roi!=null)
                r = roi.getBounds();
            if (cRoi!=null)
                cr = cRoi.getBounds();
            if (cr==null)
                cr = new Rectangle(0, 0, w, h);
            if (r==null || (cr.Width!=r.Width || cr.Height!=r.Height))
            {
                // Create a new roi centered on visible part of image, or centered on image if clipboard is >= image
                ImageCanvas ic = win!=null ? ic = win.getCanvas() : null;
                Rectangle srcRect = ic!=null ? ic.getSrcRect() : new Rectangle(0, 0, width, height);
                int xCenter = w>=width ? width/2 : srcRect.X + srcRect.Width/2;
                int yCenter = h>=height ? height/2 : srcRect.Y + srcRect.Height/2;
                if (cRoi!=null && cRoi.getType()!=Roi.RECTANGLE)
                {
                    cRoi.setImage(this);
                    cRoi.setLocation(xCenter-w/2, yCenter-h/2);
                    setRoi(cRoi);
                }
                else
                    setRoi(xCenter-w/2, yCenter-h/2, w, h);
                roi = getRoi();
            }
            if (IJ.isMacro())
            {
                //non-interactive paste
                int pasteMode = Roi.getCurrentPasteMode();
                bool nonRect = roi.getType()!=Roi.RECTANGLE;
                ImageProcessor ip = getProcessor();
                if (nonRect) ip.snapshot();
                r = roi.getBounds();
                int xoffset = cr.X<0 ? -cr.X : 0;
                int yoffset = cr.Y<0 ? -cr.Y : 0;
                ip.copyBits(clipboard.getProcessor(), r.X+xoffset, r.Y+yoffset, pasteMode);
                if (nonRect)
                {
                    ImageProcessor mask = roi.getMask();
                    ip.setMask(mask);
                    ip.setRoi(roi.getBounds());
                    ip.reset(ip.getMask());
                }
                updateAndDraw();
            }
            else if (roi!=null)
            {
                roi.startPaste(clipboard);
                Undo.setup(Undo.PASTE, this);
            }
            changes = true;
        }

        /** Inserts the contents of the internal clipboard at the
        specified location, without updating the display. */
        public void paste(int x, int y)
        {
            paste(x, y, null);
        }

        /** Copies the contents of the internal clipboard to the
         * specified location using the specified transfer mode
         * ("Copy", "Blend", "Average", "Difference", "Transparent",
         * "Transparent2", "AND", "OR", "XOR", "Add", "Subtract",
         * "Multiply", or "Divide"). The display is not updating.
        */
        public void paste(int x, int y, String mode)
        {
            if (clipboard==null)
                return;
            Roi roi = clipboard.getRoi();
            bool nonRect = roi!=null && roi.getType()!=Roi.RECTANGLE;
            if (nonRect)
                ip.snapshot();
            if (mode==null)
                ip.insert(clipboard.getProcessor(), x, y);
            else
            {
                int pasteMode = IJ.stringToPasteMode(mode);
                ip.copyBits(clipboard.getProcessor(), x, y, pasteMode);
            }
            if (nonRect)
            {
                ImageProcessor mask = roi.getMask();
                ip.setRoi(x, y, mask.getWidth(), mask.getHeight());
                ip.setMask(mask);
                ip.reset(ip.getMask());
            }
        }

        /** Returns the internal clipboard or null if the internal clipboard is empty. */
        public static ImagePlus getClipboard()
        {
            return clipboard;
        }

        /** Clears the internal clipboard. */
        public static void resetClipboard()
        {
            clipboard = null;
        }

        /** Copies the contents of the current selection, or the entire
            image if there is no selection, to the system clipboard. */
        public void copyToSystem()
        {
            //todo:
            // Clipboard.copyToSystem(this);
        }

        protected void notifyListeners(int id)
        {
            if (temporary)
                return;
            ImagePlus imp = this;
            Task.Run(() =>
            {
                for (int i = 0; i<listeners.Count; i++)
                {
                    ImageListener listener = (ImageListener)listeners[i];
                    switch (id)
                    {
                        case OPENED:
                            listener.imageOpened(imp);
                            break;
                        case CLOSED:
                            listener.imageClosed(imp);
                            break;
                        case UPDATED:
                            listener.imageUpdated(imp);
                            break;
                        case SAVED:
                            listener.imageSaved(imp);
                            break;
                    }
                }
            });
        }

        public static void addImageListener(ImageListener listener)
        {
            listeners.Add(listener);
        }
        
        public static void removeImageListener(ImageListener listener)
        {
            listeners.Remove(listener);
        }

        public static List<ImageListener> getListeners()
        {
            return listeners;
        }

        /** For debug purposes, writes all registered (and possibly,
            forgotten) ImageListeners to the log window */
        public static void logImageListeners()
        {
            // if (listeners.size() == 0)
            //     IJ.log("No ImageListeners");
            // else
            // {
            //     for (Object li : listeners)
            //     {
            //         IJ.log("imageListener: "+li);
            //         if (li is Form)
            //         IJ.log("   ("+(((Form)li).isShowing() ? "showing" : "invisible")+")");
            //     }
            // }
        }

        public void setOpenAsHyperStack(bool openAsHyperStack)
        {
            this.openAsHyperStack = openAsHyperStack;
        }

        public bool getOpenAsHyperStack()
        {
            return openAsHyperStack;
        }

        /** Returns true if this is a CompositeImage. */
        public bool isComposite()
        {
            return compositeImage && nChannels >= 1 && imageType != COLOR_RGB && (this is CompositeImage);
        }

        /** Returns the display mode (IJ.COMPOSITE, IJ.COLOR
        or IJ.GRAYSCALE) if this is a CompositeImage, otherwise returns -1. */
        public int getCompositeMode()
        {
            if (isComposite())
                return ((CompositeImage)this).getMode();
            else
                return -1;
        }


        /** Sets the display range of the current channel. With non-composite
         * images it is identical to ip.setMinAndMax(min, max).
         * Call updateAndDraw() to update the display.
        */
        public virtual void setDisplayRange(double min, double max)
        {
            if (ip != null)
                ip.setMinAndMax(min, max);
        }

        public virtual double getDisplayRangeMin()
        {
            return ip.getMin();
        }

        public virtual double getDisplayRangeMax()
        {
            return ip.getMax();
        }

        /**	Sets the display range of specified channels in an RGB image, where 4=red,
        2=green, 1=blue, 6=red+green, etc. With non-RGB images, this method is
        identical to setDisplayRange(min, max).  This method is used by the
        Image/Adjust/Color Balance tool . */
        public void setDisplayRange(double min, double max, int channels)
        {
            if (ip is ColorProcessor)
                ((ColorProcessor)ip).setMinAndMax(min, max, channels);

            else
                ip.setMinAndMax(min, max);
        }

        public virtual void resetDisplayRange()
        {
            if (defaultMin != 0.0 || defaultMax != 0.0)
                setDisplayRange(defaultMin, defaultMax);
            else if (imageType == GRAY16 && default16bitDisplayRange >= 8 && default16bitDisplayRange <= 16 && !(getCalibration().isSigned16Bit()))
                ip.setMinAndMax(0, Math.Pow(2, default16bitDisplayRange) - 1);
            else
                ip.resetMinAndMax();
        }

        public void setDefaultDisplayRange(double min, double max)
        {
            this.defaultMin = min;
            this.defaultMax = max;
        }

        public void setAutoThreshold(string method)
        {
            IJ.setAutoThreshold(this, method);
        }

        public void hide()
        {
            if (win != null)
            {
                WindowManager.removeWindow(win);
                win.Close();
                win = null;
            }
        }

        public void resetStack()
        {
            if (stack != null && stack.size() > 0)
                setProcessor(null, stack.getProcessor(1));
        }

        /** Returns 'true' if this image is thresholded. */
        public bool isThreshold()
        {
            return ip != null && ip.getMinThreshold() != ImageProcessor.NO_THRESHOLD;
        }

        /** Set the default 16-bit display range, where 'bitDepth' must be 0 (auto-scaling),
        8 (0-255), 10 (0-1023), 12 (0-4095, 14 (0-16383), 15 (0-32767) or 16 (0-65535). */
        public static void setDefault16bitRange(int bitDepth)
        {
            if (!(bitDepth == 8 || bitDepth == 10 || bitDepth == 12 || bitDepth == 14 || bitDepth == 15 || bitDepth == 16))
                bitDepth = 0;
            default16bitDisplayRange = bitDepth;
        }

        /** Returns the default 16-bit display range, 0 (auto-scaling), 8, 10, 12, 14, 15 or 16. */
        public static int getDefault16bitRange()
        {
            return default16bitDisplayRange;
        }

        public void updatePosition(int c, int z, int t)
        {
            position[0] = c;
            position[1] = z;
            position[2] = t;
        }

        /** Returns a "flattened" version of this image, or stack slice, in RGB format. */
        public ImagePlus flatten()
        {
            if (IJ.debugMode) IJ.log("flatten");
            ImagePlus impCopy = this;
            if (getStackSize() > 1)
                impCopy = crop("whole-slice");
            ImagePlus imp2 = impCopy.createImagePlus();
            imp2.setOverlay(impCopy.getOverlay());
            imp2.setTitle(flattenTitle);
            using ImageCanvas ic2 = new ImageCanvas(imp2);
            imp2.flatteningCanvas = ic2;
            try
            {
                imp2.setRoi(getRoi());
                Overlay overlay2 = getOverlay();
                if (overlay2 != null && imp2.getRoi() != null && !(imp2.getRoi() is PointRoi))
                {
                    imp2.deleteRoi();
                    if (getWindow() != null) IJ.wait(100);
                }
                setPointScale(imp2.getRoi(), overlay2);
                ImageCanvas ic = getCanvas();
                if (ic != null)
                    ic2.setShowAllList(ic.getShowAllList());
                int w = Math.Max(1, width);
                int h = Math.Max(1, height);
                using Bitmap bi = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using Graphics g = Graphics.FromImage(bi);
                g.SmoothingMode = antialiasRendering
                    ? System.Drawing.Drawing2D.SmoothingMode.AntiAlias
                    : System.Drawing.Drawing2D.SmoothingMode.None;
                g.TextRenderingHint = antialiasRendering
                    ? System.Drawing.Text.TextRenderingHint.AntiAliasGridFit
                    : System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                Image baseImg = impCopy.getImage();
                if (baseImg != null)
                    g.DrawImage(baseImg, 0, 0, w, h);
                ic2.renderToGraphics(g);
                ImagePlus imp3 = new ImagePlus("Flat_" + getTitle(), new ColorProcessor(bi));
                imp3.copyScale(this);
                imp3.setProperty("Info", getProperty("Info"));
                imp3.setProperties(getPropertiesAsArray());
                return imp3;
            }
            finally
            {
                imp2.flatteningCanvas = null;
            }
        }

        /** Flattens all slices of this stack or HyperStack.<br>
         * @throws UnsupportedOperationException if this image<br>
         * does not have an overlay and the RoiManager overlay is null.<br>
         * Non-RGB stacks are converted to RGB.<br>
         * Copied from OverlayCommands and modified by Marcel Boeglin
         * on 2014.01.08 to work with HyperStacks.
         */
        public void flattenStack()
        {
            if (IJ.debugMode) IJ.log("flattenStack");
            bool composite = isComposite();
            //todo:
            // if (getBitDepth()!=24)
            //     new ImageConverter(this).convertToRGB();
            Overlay overlay1 = getOverlay();
            Overlay roiManagerOverlay = null;
            bool roiManagerShowAllMode = !Prefs.showAllSliceOnly;
            ImageCanvas ic = getCanvas();
            if (ic!=null)
                roiManagerOverlay = ic.getShowAllList();
            setOverlay(null);
            if (roiManagerOverlay!=null)
            {
                RoiManager rm = RoiManager.getInstance();
                if (rm!=null)
                    rm.runCommand("show none");
            }
            Overlay overlay2 = overlay1!=null ? overlay1 : roiManagerOverlay;
            if (composite && overlay2==null)
                return;
            if (overlay2==null || overlay2.size()==0)
                throw new InvalidOperationException("A non-empty overlay is required");
            ImageStack stack2 = getStack();
            bool showAll = overlay1!=null ? false : roiManagerShowAllMode;
            if (isHyperStack())
            {
                int Z = getNSlices();
                for (int z = 1; z<=Z; z++)
                {
                    for (int t = 1; t<=getNFrames(); t++)
                    {
                        int s = z + (t-1)*Z;
                        flattenImage(stack2, s, overlay2.duplicate(), showAll, z, t);
                    }
                }
            }
            else
            {
                for (int s = 1; s<=stack2.getSize(); s++)
                {
                    flattenImage(stack2, s, overlay2.duplicate(), showAll);
                }
            }
            setStack(stack2);
        }

        /** Flattens Overlay 'overlay' on slice 'slice' of ImageStack 'stack'.
         * Copied from OverlayCommands by Marcel Boeglin 2014.01.08.
         */
        private void flattenImage(ImageStack stack, int slice, Overlay overlay, bool showAll)
        {
            ImageProcessor ips = stack.getProcessor(slice);
            ImagePlus imp1 = new ImagePlus("temp", ips);
            int w = imp1.getWidth();
            int h = imp1.getHeight();
            for (int i = 0; i<overlay.size(); i++)
            {
                Roi r = overlay.get(i);
                int roiPosition = r.getPosition();
                //IJ.log(slice+" "+i+" "+roiPosition+" "+showAll+" "+overlay.size());
                if (!(roiPosition==0 || roiPosition==slice || showAll))
                    r.setLocation(w, h);
            }
            imp1.setOverlay(overlay);
            ImagePlus imp2 = imp1.flatten();
            stack.setPixels(imp2.getProcessor().getPixels(), slice);
        }

        /** Flattens Overlay 'overlay' on slice 'slice' corresponding to
         * coordinates 'z' and 't' in RGB-HyperStack 'stack'
         */
        private void flattenImage(ImageStack stack, int slice, Overlay overlay, bool showAll, int z, int t)
        {
            ImageProcessor ips = stack.getProcessor(slice);
            ImagePlus imp1 = new ImagePlus("temp", ips);
            int w = imp1.getWidth();
            int h = imp1.getHeight();
            for (int i = 0; i<overlay.size(); i++)
            {
                Roi r = overlay.get(i);
                int cPos = r.getCPosition();// 0 or 1 (RGB-HyperStack)
                int zPos = r.getZPosition();
                int tPos = r.getTPosition();
                if (!((cPos==1 || cPos==0) && (zPos==z || zPos==0) && (tPos==t || tPos==0) || showAll))
                    r.setLocation(w, h);
            }
            imp1.setOverlay(overlay);
            ImagePlus imp2 = imp1.flatten();
            stack.setPixels(imp2.getProcessor().getPixels(), slice);
        }

        public bool tempOverlay()
        {
            Overlay o = getOverlay();
            if (o==null || o.size()!=1)
                return false;
            if ("Pixel Inspector".Equals(o.get(0).getName()))
                return true;
            else
                return false;
        }

        private void setPointScale(Roi roi2, Overlay overlay2)
        {
            ImageCanvas ic = getCanvas();
            if (ic==null)
                return;
            double scale = 1.0/ic.getMagnification();
            if (scale==1.0)
                return;
            if (roi2!=null && (roi2 is PointRoi))
                roi2.setFlattenScale(scale);
            if (overlay2!=null)
            {
                for (int i = 0; i<overlay2.size(); i++)
                {
                    roi2 = overlay2.get(i);
                    if (roi2!=null && (roi2 is PointRoi))
                        roi2.setFlattenScale(scale);
                }
            }
        }

        /** Assigns a LUT (lookup table) to this image.
         * @see ij.io.Opener#openLut
        */
        public void setLut(LUT lut)
        {
            ImageProcessor ip2 = getProcessor();
            if (ip2 != null && lut != null)
            {
                ip2.setLut(lut);
                setProcessor(ip2);
            }
        }

        /** Installs a list of ROIs that will be drawn on this image as a non-destructive overlay.
         * @see ij.gui.Roi#setStrokeColor
         * @see ij.gui.Roi#setStrokeWidth
         * @see ij.gui.Roi#setFillColor
         * @see ij.gui.Roi#setLocation
         * @see ij.gui.Roi#setNonScalable
         */
        public void setOverlay(Overlay overlay)
        {
            this.overlay = overlay;
            setHideOverlay(false);
            ImageCanvas ic = getCanvas();
            if (ic != null)
                ic.repaintOverlay();
        }

        /** Creates an Overlay from the specified Shape, Color
         * and BasicStroke, and assigns it to this image.
         * @see #setOverlay(ij.gui.Overlay)
         * @see ij.gui.Roi#setStrokeColor
         * @see ij.gui.Roi#setStrokeWidth
         */
        public void setOverlay(Shape shape, Color color, BasicStroke stroke)
        {
            if (shape==null)
            { setOverlay(null); return; }
            Roi roi = new ShapeRoi(shape);
            roi.setStrokeColor(color);
            roi.setStroke(stroke);
            setOverlay(new Overlay(roi));
        }

        /** Creates an Overlay from the specified ROI, and assigns it to this image.
         * @see #setOverlay(ij.gui.Overlay)
         */
        public void setOverlay(Roi roi, Color strokeColor, int strokeWidth, Color fillColor)
        {
            roi.setStrokeColor(strokeColor);
            roi.setStrokeWidth(strokeWidth);
            roi.setFillColor(fillColor);
            setOverlay(new Overlay(roi));
        }

        /** Returns the current overly, or null if this image does not have an overlay. */
        public Overlay getOverlay()
        {
            return overlay;
        }

        public void setHideOverlay(bool hide)
        {
            hideOverlay = hide;
            ImageCanvas ic = getCanvas();
            if (ic != null && ic.getOverlay() != null)
                ic.Refresh();
        }

        public bool getHideOverlay()
        {
            return hideOverlay;
        }

        public bool toggleOverlay()
        {
            if (getOverlay() != null)
            {
                setHideOverlay(!hideOverlay);
            }
            else
            {
                Plugin.Frame.RoiManager rm = Plugin.Frame.RoiManager.getInstance();
                if (rm != null)
                {
                    setHideOverlay(!hideOverlay);
                    if (hideOverlay)
                        rm.runCommand("show none");
                    else if (rm.getCount() > 0)
                        rm.runCommand("show all with labels");
                }
            }
            return hideOverlay;
        }

        public ImagePlus resize(int dstWidth, int dstHeight, string options)
        {
            return resize(dstWidth, dstHeight, 1, options);
        }

        public ImagePlus resize(int dstWidth, int dstHeight, int dstDepth, string options)
        {
            return Plugin.Scaler.resize(this, dstWidth, dstHeight, dstDepth, options);
        }

        /** Enable/disable use of antialiasing by the flatten() method. */
        public void setAntialiasRendering(bool antialiasRendering)
        {
            this.antialiasRendering = antialiasRendering;
        }

        /** Returns a shallow copy of this ImagePlus. */
        public object clone()
        {
            //todo:
            return this.MemberwiseClone();
            // try
            // {
            //     ImagePlus copy = (ImagePlus)base.clone();
            //     copy.win = null;
            //     return copy;
            // }
            // catch (CloneNotSupportedException e)
            // {
            //     return null;
            // }
        }

        /** Plots a 256 bin histogram of this image and returns the PlotWindow. */
        public PlotWindow plotHistogram()
        {
            return plotHistogram(256);
        }

        /** Plots a histogram of this image using the specified
        number of bins and returns the PlotWindow. */
        public PlotWindow plotHistogram(int bins)
        {
            ImageStatistics stats = getStatistics(AREA+MEAN+MODE+MIN_MAX, bins);
            Plot plot = new Plot("Hist_"+getTitle(), "Value", "Frequency");
            plot.setColor("black", "#999999");
            plot.setFont(new Font("SansSerif", 14, FontStyle.Regular));
            double[] y = stats.histogram();
            int n = y.Length;
            double[] x = new double[n];
            int bits = getBitDepth();
            bool eightBit = bits==8 || bits==24;
            double min = !eightBit ? stats.min : 0;
            for (int i = 0; i<n; i++)
                x[i] = min+i*stats.binSize;
            plot.add("bar", x, y);
            if (bins!=256)
                plot.addLegend(bins+" bins", "auto");
            if (eightBit)
                plot.setLimits(0, 256, 0, Double.NaN);
            return plot.show();
        }

        public string toString()
        {
            return "img[\""+getTitle()+"\" ("+getID()+"), "+getBitDepth()+"-bit, "+width+"x"+height+"x"+getNChannels()+"x"+getNSlices()+"x"+getNFrames()+"]";
        }

        public void setIJMenuBar(bool b)
        {
            SetIJMenuBar = b;
        }

        public bool setIJMenuBar()
        {
            return SetIJMenuBar && Prefs.setIJMenuBar;
        }

        /** Returns 'true' if this ImagePlus contains an ImageStack.
         * @see #getStackSize
         * @see #getNChannels
         * @see #getNSlices
         * @see #getNFrames
         * @see #getNDimensions
        */
        public bool hasImageStack()
        {
            return stack!=null;
        }

        /**
        * @deprecated
        * Replaced by ImagePlus.hasImageStack()
        */
        public bool isStack()
        {
            return stack!=null;
        }

        public void setPlot(Plot plot)
        {
            this.plot = plot;
        }

        public Plot getPlot()
        {
            return plot;
        }

        public Dictionary<string,object> getImageProperties()
        {
            if (imageProperties==null)
                imageProperties = new Dictionary<string, object>();
            return imageProperties;
        }

        public bool isRGB()
        {
            return ip!=null && ip.getNChannels()==3;
        }

        public void setBorderColor(Color borderColor)
        {
            this.borderColor = borderColor;
        }

        public bool windowActivated()
        {
            return this.activated;
        }
    }
}
