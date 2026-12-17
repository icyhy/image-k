using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /**
     * This plugin projects dynamically orthogonal XZ and YZ views of a stack.
     * The output images are calibrated, which allows measurements to be performed more easily.
     *
     * Many thanks to Jerome Mutterer for the code contributions and testing.
     * Thanks to Wayne Rasband for the code that properly handles the image magnification.
     *
     * @author Dimiter Prodanov
     */
    public class Orthogonal_Views : PlugIn, ImageListener, CommandListener
    {
        private ImageWindow win;
        private ImagePlus imp;
        private bool rgb;
        private ImageStack imageStack;
        private bool hyperstack;
        private int currentChannel, currentFrame, currentMode;
        private ImageCanvas canvas;
        private static bool sticky = true;
        private static int xzID, yzID;
        private static Orthogonal_Views instance;
        private ImagePlus xz_image, yz_image;
        /** ImageProcessors for the xz and yz images */
        private ImageProcessor fp1, fp2;
        private double ax, ay, az;
        private bool rotateYZ = Prefs.rotateYZ;
        private bool flipXZ = Prefs.flipXZ;

        private int xyX, xyY;
        private Calibration cal, cal_xz, cal_yz;
        private double magnification = 1.0;
        private Color color = Roi.getColor();
        private double min, max;
        private bool syncZoom = true;
        private Point crossLoc;
        private bool firstTime = true;
        private static int previousID, previousX, previousY;
        private Rectangle startingSrcRect;
        private volatile bool done;
        private volatile bool initialized;
        private bool sliceSet;
        private Thread thread;
        private readonly object syncLock = new object();
        private bool updatePending;
        private bool mouseDragging;
        private ImageCanvas activeDragCanvas;
        internal const string CROSS = "|OV|";

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            bool isStack = imp.getStackSize() > 1;
            hyperstack = imp.isHyperStack();
            if ((hyperstack || imp.isComposite()) && imp.getNSlices() <= 1)
                isStack = false;
            if (instance != null)
            {
                if (imp == instance.imp)
                {
                    instance.dispose();
                    return;
                }
                else if (isStack)
                {
                    instance.dispose();
                    if (IJ.isMacro()) IJ.wait(1000);
                }
                else
                {
                    ImageWindow winExisting = instance.imp != null ? instance.imp.getWindow() : null;
                    if (winExisting != null) winExisting.Activate();
                    return;
                }
            }
            if (!isStack)
            {
                IJ.error("Orthogonal Views", "This command requires a stack, or a hyperstack with Z>1.");
                return;
            }
            rotateYZ = Prefs.rotateYZ;
            flipXZ = Prefs.flipXZ;
            yz_image = WindowManager.getImage(yzID);
            rgb = imp.getBitDepth() == 24 || hyperstack;
            int yzBitDepth = hyperstack ? 24 : imp.getBitDepth();
            if (yz_image == null || yz_image.getHeight() != imp.getHeight() || yz_image.getBitDepth() != yzBitDepth)
                yz_image = imp.createImagePlus();
            xz_image = WindowManager.getImage(xzID);
            if (xz_image == null || xz_image.getWidth() != imp.getWidth() || xz_image.getBitDepth() != yzBitDepth)
                xz_image = imp.createImagePlus();
            instance = this;
            int mode = imp.getCompositeMode();
            ImageProcessor ip = mode == IJ.COMPOSITE ? new ColorProcessor(imp.getImage()) : imp.getProcessor();
            min = ip.getMin();
            max = ip.getMax();
            cal = imp.getCalibration();
            cal_xz = cal.copy();
            cal_yz = cal.copy();
            double calx = cal.pixelWidth != 0.0 ? cal.pixelWidth : 1.0;
            double caly = cal.pixelHeight;
            double calz = cal.pixelDepth;
            ax = 1.0;
            ay = caly / calx;
            az = calz / calx;
            if (az > 100)
            {
                IJ.error("Z spacing (" + (int)az + ") is too large.");
                instance = null;
                return;
            }
            win = imp.getWindow();
            canvas = win != null ? win.getCanvas() : null;
            addListeners(canvas);
            if (canvas != null)
                magnification = canvas.getMagnification();
            imp.deleteRoi();
            Rectangle r = canvas != null
                ? canvas.getSrcRect()
                : new Rectangle(0, 0, imp.getWidth(), imp.getHeight());
            if (imp.getID() == previousID)
                crossLoc = new Point(previousX, previousY);
            else
                crossLoc = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            imageStack = getStack();
            calibrate();
            if (createProcessors(imageStack))
            {
                if (ip.isColorLut() || ip.isInvertedLut())
                {
                    ColorModel cm = ip.getColorModel();
                    fp1.setColorModel(cm);
                    fp2.setColorModel(cm);
                }
                if (win != null && canvas != null)
                {
                    thread = new Thread(runLoop);
                    thread.IsBackground = true;
                    thread.Name = "Orthogonal Views";
                    thread.Start();
                    IJ.wait(100);
                    update();
                }
                else
                {
                    exec();
                }
            }
            else
            {
                dispose();
            }
        }

        private ImageStack getStack()
        {
            if (imp.isHyperStack())
            {
                int slices = imp.getNSlices();
                int c = imp.getChannel();
                int z = imp.getSlice();
                int t = imp.getFrame();
                int mode = imp.getCompositeMode();
                rgb = mode == IJ.COMPOSITE;
                ColorModel cm = rgb ? null : imp.getProcessor().getColorModel();
                if (cm != null && fp1 != null && fp1.getBitDepth() != 24)
                {
                    fp1.setColorModel(cm);
                    fp2.setColorModel(cm);
                }
                ImageStack stack = imp.getStack();
                ImageStack stack2 = new ImageStack(imp.getWidth(), imp.getHeight());
                for (int i = 1; i <= slices; i++)
                {
                    if (rgb)
                    {
                        imp.setPositionWithoutUpdate(c, i, t);
                        stack2.addSlice(null, new ColorProcessor(imp.getImage()));
                    }
                    else
                    {
                        int index = imp.getStackIndex(c, i, t);
                        stack2.addSlice(null, stack.getProcessor(index));
                    }
                }
                if (rgb)
                    imp.setPosition(c, z, t);
                currentChannel = c;
                currentFrame = t;
                currentMode = mode;
                return stack2;
            }
            else
            {
                return imp.getStack();
            }
        }

        private void addListeners(ImageCanvas c)
        {
            if (c != null)
                attachCanvasListeners(c);
            if (win != null)
                attachWindowListeners(win);
            ImagePlus.addImageListener(this);
            Executer.addCommandListener(this);
        }

        private void attachCanvasListeners(ImageCanvas c)
        {
            c.MouseDown += onMousePressed;
            c.MouseMove += onMouseDraggedOrMoved;
            c.MouseUp += onMouseReleased;
            c.KeyDown += onKeyPressed;
        }

        private void detachCanvasListeners(ImageCanvas c)
        {
            c.MouseDown -= onMousePressed;
            c.MouseMove -= onMouseDraggedOrMoved;
            c.MouseUp -= onMouseReleased;
            c.KeyDown -= onKeyPressed;
        }

        private void attachWindowListeners(ImageWindow w)
        {
            w.FormClosing += onWindowClosing;
            w.MouseWheel += onMouseWheelMoved;
            w.Activated += onWindowActivated;
            w.GotFocus += onFocusGained;
            w.LostFocus += onFocusLost;
        }

        private void detachWindowListeners(ImageWindow w)
        {
            w.FormClosing -= onWindowClosing;
            w.MouseWheel -= onMouseWheelMoved;
            w.Activated -= onWindowActivated;
            w.GotFocus -= onFocusGained;
            w.LostFocus -= onFocusLost;
        }

        private void calibrate()
        {
            string xunit = cal.getXUnit();
            string yunit = cal.getYUnit();
            string zunit = cal.getZUnit();
            double o_depth = cal.pixelDepth;
            double o_height = cal.pixelHeight;
            double o_width = cal.pixelWidth;
            double zScale = az != 0.0 ? az : 1.0;
            cal_yz.setXUnit(zunit);
            cal_yz.setYUnit(yunit);
            cal_yz.setZUnit(xunit);
            if (rotateYZ)
            {
                cal_yz.pixelHeight = o_depth / zScale;
                cal_yz.pixelWidth = o_height;
                cal_yz.setXUnit(yunit);
                cal_yz.setYUnit(zunit);
            }
            else
            {
                cal_yz.pixelWidth = o_depth / zScale;
                cal_yz.pixelHeight = o_height;
            }
            if (flipXZ)
                cal_yz.setInvertY(true);
            yz_image.setCalibration(cal_yz);
            yz_image.setIJMenuBar(false);

            cal_xz.setXUnit(xunit);
            cal_xz.setYUnit(zunit);
            cal_xz.setZUnit(yunit);
            cal_xz.pixelWidth = o_width;
            cal_xz.pixelHeight = o_depth / zScale;
            if (flipXZ)
                cal_xz.setInvertY(true);
            xz_image.setCalibration(cal_xz);
            xz_image.setIJMenuBar(false);
        }

        private void updateMagnification(int x, int y)
        {
            if (win == null || win.getCanvas() == null)
                return;
            double mag = win.getCanvas().getMagnification();
            int z = imp.getSlice() - 1;
            ImageWindow xz_win = xz_image.getWindow();
            if (xz_win == null) return;
            ImageCanvas xz_ic = xz_win.getCanvas();
            if (xz_ic == null) return;
            double xz_mag = xz_ic.getMagnification();
            double arat = az / ax;
            int zcoord = (int)(arat * z);
            if (flipXZ) zcoord = (int)(arat * (imp.getNSlices() - z));
            while (xz_mag < mag)
            {
                xz_ic.zoomIn(xz_ic.screenX(x), xz_ic.screenY(zcoord));
                double next = xz_ic.getMagnification();
                if (next == xz_mag) break;
                xz_mag = next;
            }
            while (xz_mag > mag)
            {
                xz_ic.zoomOut(xz_ic.screenX(x), xz_ic.screenY(zcoord));
                double next = xz_ic.getMagnification();
                if (next == xz_mag) break;
                xz_mag = next;
            }
            ImageWindow yz_win = yz_image.getWindow();
            if (yz_win == null) return;
            ImageCanvas yz_ic = yz_win.getCanvas();
            if (yz_ic == null) return;
            double yz_mag = yz_ic.getMagnification();
            zcoord = (int)(arat * z);
            while (yz_mag < mag)
            {
                yz_ic.zoomIn(yz_ic.screenX(zcoord), yz_ic.screenY(y));
                double next = yz_ic.getMagnification();
                if (next == yz_mag) break;
                yz_mag = next;
            }
            while (yz_mag > mag)
            {
                yz_ic.zoomOut(yz_ic.screenX(zcoord), yz_ic.screenY(y));
                double next = yz_ic.getMagnification();
                if (next == yz_mag) break;
                yz_mag = next;
            }
        }

        internal void updateViews(Point p, ImageStack isStack)
        {
            if (fp1 == null) return;
            updateXZView(p, isStack);

            int width2 = fp1.getWidth();
            int height2 = (int)Math.Round(fp1.getHeight() * az);
            if (height2 < 1) height2 = 1;
            if (width2 != fp1.getWidth() || height2 != fp1.getHeight())
            {
                fp1.setInterpolate(true);
                ImageProcessor sfp1 = fp1.resize(width2, height2);
                if (!rgb) sfp1.setMinAndMax(min, max);
                xz_image.setProcessor("XZ " + p.Y, sfp1);
            }
            else
            {
                if (!rgb) fp1.setMinAndMax(min, max);
                xz_image.setProcessor("XZ " + p.Y, fp1);
            }

            if (rotateYZ)
                updateYZView(p, isStack);
            else
                updateZYView(p, isStack);

            width2 = (int)Math.Round(fp2.getWidth() * az);
            if (width2 < 1) width2 = 1;
            height2 = fp2.getHeight();
            string title = "YZ ";
            if (rotateYZ)
            {
                width2 = fp2.getWidth();
                height2 = (int)Math.Round(fp2.getHeight() * az);
                if (height2 < 1) height2 = 1;
                title = "ZY ";
            }
            if (width2 != fp2.getWidth() || height2 != fp2.getHeight())
            {
                fp2.setInterpolate(true);
                ImageProcessor sfp2 = fp2.resize(width2, height2);
                if (!rgb) sfp2.setMinAndMax(min, max);
                yz_image.setProcessor(title + p.X, sfp2);
            }
            else
            {
                if (!rgb) fp2.setMinAndMax(min, max);
                yz_image.setProcessor(title + p.X, fp2);
            }

            calibrate();
            if (IJ.GetInstance() != null || Interpreter.isBatchMode())
            {
                if (yz_image.getWindow() == null)
                {
                    yz_image.Show();
                    ImageCanvas ic = yz_image.getCanvas();
                    if (ic != null)
                    {
                        attachCanvasListeners(ic);
                        ic.setCustomRoi(true);
                    }
                    ImageWindow yw = yz_image.getWindow();
                    if (yw != null)
                        yw.MouseWheel += onMouseWheelMoved;
                }
                else
                {
                    ImageCanvas ic = yz_image.getWindow().getCanvas();
                    if (ic != null) ic.setCustomRoi(true);
                }
                if (xz_image.getWindow() == null)
                {
                    xz_image.Show();
                    ImageCanvas ic = xz_image.getCanvas();
                    if (ic != null)
                    {
                        attachCanvasListeners(ic);
                        ic.setCustomRoi(true);
                    }
                    ImageWindow xw = xz_image.getWindow();
                    if (xw != null)
                        xw.MouseWheel += onMouseWheelMoved;
                }
                else
                {
                    ImageCanvas ic = xz_image.getWindow().getCanvas();
                    if (ic != null) ic.setCustomRoi(true);
                }
            }
            yzID = yz_image.getID();
            xzID = xz_image.getID();
        }

        internal void arrangeWindows(bool stickyFlag)
        {
            ImageWindow xyWin = imp.getWindow();
            if (xyWin == null) return;
            Point loc = xyWin.Location;
            if ((xyX != loc.X) || (xyY != loc.Y))
            {
                xyX = loc.X;
                xyY = loc.Y;
                ImageWindow yzWin = yz_image.getWindow();
                long startTicks = DateTime.UtcNow.Ticks;
                while (yzWin == null && TimeSpan.FromTicks(DateTime.UtcNow.Ticks - startTicks).TotalMilliseconds <= 2500.0)
                {
                    IJ.wait(50);
                    yzWin = yz_image.getWindow();
                }
                if (yzWin != null)
                    yzWin.Location = new Point(xyX + xyWin.Width, xyY);
                ImageWindow xzWin = xz_image.getWindow();
                startTicks = DateTime.UtcNow.Ticks;
                while (xzWin == null && TimeSpan.FromTicks(DateTime.UtcNow.Ticks - startTicks).TotalMilliseconds <= 2500.0)
                {
                    IJ.wait(50);
                    xzWin = xz_image.getWindow();
                }
                if (xzWin != null)
                    xzWin.Location = new Point(xyX, xyY + xyWin.Height);
                if (firstTime)
                {
                    xyWin.Activate();
                    if (!sliceSet && imp.getSlice() == 1)
                    {
                        if (hyperstack)
                            imp.setPosition(imp.getChannel(), imp.getNSlices() / 2, imp.getFrame());
                        else
                            imp.setSlice(imp.getNSlices() / 2);
                    }
                    firstTime = false;
                }
            }
        }

        /**
         * @param isStack - used to get the dimensions of the new ImageProcessors
         */
        internal bool createProcessors(ImageStack isStack)
        {
            ImageProcessor ip = isStack.getProcessor(1);
            int width = isStack.getWidth();
            int height = isStack.getHeight();
            int ds = isStack.getSize();
            double arat = 1.0;
            double brat = 1.0;
            int za = (int)(ds * arat);
            int zb = (int)(ds * brat);

            if (ip is FloatProcessor)
            {
                fp1 = new FloatProcessor(width, za);
                fp2 = rotateYZ ? new FloatProcessor(height, zb) : new FloatProcessor(zb, height);
                return true;
            }
            if (ip is ByteProcessor)
            {
                fp1 = new ByteProcessor(width, za);
                fp2 = rotateYZ ? new ByteProcessor(height, zb) : new ByteProcessor(zb, height);
                return true;
            }
            if (ip is ShortProcessor)
            {
                fp1 = new ShortProcessor(width, za);
                fp2 = rotateYZ ? new ShortProcessor(height, zb) : new ShortProcessor(zb, height);
                return true;
            }
            if (ip is ColorProcessor)
            {
                fp1 = new ColorProcessor(width, za);
                fp2 = rotateYZ ? new ColorProcessor(height, zb) : new ColorProcessor(zb, height);
                return true;
            }
            return false;
        }

        internal void updateXZView(Point p, ImageStack isStack)
        {
            int width = isStack.getWidth();
            int size = isStack.getSize();
            ImageProcessor ip = isStack.getProcessor(1);
            int y = p.Y;

            if (ip is ShortProcessor)
            {
                short[] newpix = new short[width * size];
                for (int i = 0; i < size; i++)
                {
                    short[] pixels = (short[])isStack.getPixels(i + 1);
                    if (flipXZ)
                        Array.Copy(pixels, width * y, newpix, width * (size - i - 1), width);
                    else
                        Array.Copy(pixels, width * y, newpix, width * i, width);
                }
                fp1.setPixels(newpix);
                return;
            }

            if (ip is ByteProcessor)
            {
                byte[] newpix = new byte[width * size];
                for (int i = 0; i < size; i++)
                {
                    byte[] pixels = (byte[])isStack.getPixels(i + 1);
                    if (flipXZ)
                        Array.Copy(pixels, width * y, newpix, width * (size - i - 1), width);
                    else
                        Array.Copy(pixels, width * y, newpix, width * i, width);
                }
                fp1.setPixels(newpix);
                return;
            }

            if (ip is FloatProcessor)
            {
                float[] newpix = new float[width * size];
                for (int i = 0; i < size; i++)
                {
                    float[] pixels = (float[])isStack.getPixels(i + 1);
                    if (flipXZ)
                        Array.Copy(pixels, width * y, newpix, width * (size - i - 1), width);
                    else
                        Array.Copy(pixels, width * y, newpix, width * i, width);
                }
                fp1.setPixels(newpix);
                return;
            }

            if (ip is ColorProcessor)
            {
                int[] newpix = new int[width * size];
                for (int i = 0; i < size; i++)
                {
                    int[] pixels = (int[])isStack.getPixels(i + 1);
                    if (flipXZ)
                        Array.Copy(pixels, width * y, newpix, width * (size - i - 1), width);
                    else
                        Array.Copy(pixels, width * y, newpix, width * i, width);
                }
                fp1.setPixels(newpix);
                return;
            }
        }

        internal void updateYZView(Point p, ImageStack isStack)
        {
            int width = isStack.getWidth();
            int height = isStack.getHeight();
            int ds = isStack.getSize();
            ImageProcessor ip = isStack.getProcessor(1);
            int x = p.X;

            if (ip is FloatProcessor)
            {
                float[] newpix = new float[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    float[] pixels = (float[])isStack.getPixels(i + 1);
                    for (int j = 0; j < height; j++)
                        newpix[(ds - i - 1) * height + j] = pixels[x + j * width];
                }
                fp2.setPixels(newpix);
            }
            else if (ip is ByteProcessor)
            {
                byte[] newpix = new byte[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    byte[] pixels = (byte[])isStack.getPixels(i + 1);
                    for (int j = 0; j < height; j++)
                        newpix[(ds - i - 1) * height + j] = pixels[x + j * width];
                }
                fp2.setPixels(newpix);
            }
            else if (ip is ShortProcessor)
            {
                short[] newpix = new short[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    short[] pixels = (short[])isStack.getPixels(i + 1);
                    for (int j = 0; j < height; j++)
                        newpix[(ds - i - 1) * height + j] = pixels[x + j * width];
                }
                fp2.setPixels(newpix);
            }
            else if (ip is ColorProcessor)
            {
                int[] newpix = new int[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    int[] pixels = (int[])isStack.getPixels(i + 1);
                    for (int j = 0; j < height; j++)
                        newpix[(ds - i - 1) * height + j] = pixels[x + j * width];
                }
                fp2.setPixels(newpix);
            }
            if (!flipXZ)
                fp2.flipVertical();
        }

        internal void updateZYView(Point p, ImageStack isStack)
        {
            int width = isStack.getWidth();
            int height = isStack.getHeight();
            int ds = isStack.getSize();
            ImageProcessor ip = isStack.getProcessor(1);
            int x = p.X;

            if (ip is FloatProcessor)
            {
                float[] newpix = new float[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    float[] pixels = (float[])isStack.getPixels(i + 1);
                    for (int y = 0; y < height; y++)
                        newpix[i + y * ds] = pixels[x + y * width];
                }
                fp2.setPixels(newpix);
            }
            else if (ip is ByteProcessor)
            {
                byte[] newpix = new byte[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    byte[] pixels = (byte[])isStack.getPixels(i + 1);
                    for (int y = 0; y < height; y++)
                        newpix[i + y * ds] = pixels[x + y * width];
                }
                fp2.setPixels(newpix);
            }
            else if (ip is ShortProcessor)
            {
                short[] newpix = new short[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    short[] pixels = (short[])isStack.getPixels(i + 1);
                    for (int y = 0; y < height; y++)
                        newpix[i + y * ds] = pixels[x + y * width];
                }
                fp2.setPixels(newpix);
            }
            else if (ip is ColorProcessor)
            {
                int[] newpix = new int[ds * height];
                for (int i = 0; i < ds; i++)
                {
                    int[] pixels = (int[])isStack.getPixels(i + 1);
                    for (int y = 0; y < height; y++)
                        newpix[i + y * ds] = pixels[x + y * width];
                }
                fp2.setPixels(newpix);
            }
        }

        /** draws the crosses on the images */
        internal void drawCross(ImagePlus imagePlus, Point p, GeneralPath path)
        {
            int width = imagePlus.getWidth();
            int height = imagePlus.getHeight();
            float x = p.X;
            float y = p.Y;
            path.moveTo(0f, y);
            path.lineTo(width, y);
            path.moveTo(x, 0f);
            path.lineTo(x, height);
        }

        internal void dispose()
        {
            lock (syncLock)
            {
                done = true;
                Monitor.PulseAll(syncLock);
            }
            if (imp != null)
            {
                Overlay overlay = imp.getOverlay();
                if (overlay != null)
                {
                    overlay.remove(CROSS);
                    ImageCanvas ic = imp.getCanvas();
                    if (ic != null)
                        ic.setCustomRoi(true);
                    if (overlay.size() == 0)
                        imp.setOverlay(null);
                    else
                        imp.draw();
                }
            }
            if (canvas != null)
            {
                detachCanvasListeners(canvas);
                canvas.setCustomRoi(false);
            }
            if (xz_image != null)
            {
                xz_image.setOverlay(null);
                ImageWindow win1 = xz_image.getWindow();
                if (win1 != null)
                {
                    win1.MouseWheel -= onMouseWheelMoved;
                    ImageCanvas ic = win1.getCanvas();
                    if (ic != null)
                    {
                        detachCanvasListeners(ic);
                        ic.setCustomRoi(false);
                    }
                }
                xz_image.changes = false;
                xz_image.close();
            }
            if (yz_image != null)
            {
                yz_image.setOverlay(null);
                ImageWindow win2 = yz_image.getWindow();
                if (win2 != null)
                {
                    win2.MouseWheel -= onMouseWheelMoved;
                    ImageCanvas ic = win2.getCanvas();
                    if (ic != null)
                    {
                        detachCanvasListeners(ic);
                        ic.setCustomRoi(false);
                    }
                }
                yz_image.changes = false;
                yz_image.close();
            }
            ImagePlus.removeImageListener(this);
            Executer.removeCommandListener(this);
            if (win != null)
            {
                detachWindowListeners(win);
                if (!win.IsDisposed)
                    win.FormBorderStyle = FormBorderStyle.Sizable;
            }
            instance = null;
            if (imp != null)
                previousID = imp.getID();
            previousX = crossLoc.X;
            previousY = crossLoc.Y;
            imageStack = null;
        }

        private void onMousePressed(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;
            ImageCanvas xyCanvas = imp != null ? imp.getCanvas() : null;
            if (xyCanvas != null)
                startingSrcRect = xyCanvas.getSrcRect();
            mouseDragging = true;
            activeDragCanvas = sender as ImageCanvas;
            handleMouseDrag(sender);
        }

        private void onMouseDraggedOrMoved(object? sender, MouseEventArgs e)
        {
            if (!mouseDragging || (Control.MouseButtons & MouseButtons.Left) == 0)
                return;
            handleMouseDrag(sender ?? activeDragCanvas);
        }

        private void handleMouseDrag(object? source)
        {
            if (IJ.spaceBarDown() || source == null) // scrolling?
                return;
            if (source.Equals(canvas))
            {
                crossLoc = canvas.getCursorLoc();
            }
            else if (xz_image != null && source.Equals(xz_image.getCanvas()))
            {
                Point cLoc = xz_image.getCanvas().getCursorLoc();
                crossLoc = new Point(cLoc.X, crossLoc.Y);
                int pos = cLoc.Y;
                int z = (int)Math.Round(pos / az);
                int slice = flipXZ ? imp.getNSlices() - z : z + 1;
                if (hyperstack)
                    imp.setPosition(imp.getChannel(), slice, imp.getFrame());
                else
                    imp.setSlice(slice);
            }
            else if (yz_image != null && source.Equals(yz_image.getCanvas()))
            {
                Point cLoc = yz_image.getCanvas().getCursorLoc();
                int pos;
                if (rotateYZ)
                {
                    crossLoc = new Point(crossLoc.X, cLoc.X);
                    pos = cLoc.Y;
                }
                else
                {
                    crossLoc = new Point(crossLoc.X, cLoc.Y);
                    pos = cLoc.X;
                }
                int z = (int)Math.Round(pos / az);
                int slice = flipXZ ? imp.getNSlices() - z : z + 1;
                if (hyperstack)
                    imp.setPosition(imp.getChannel(), slice, imp.getFrame());
                else
                    imp.setSlice(slice);
            }
            update();
        }

        private void onMouseReleased(object? sender, MouseEventArgs e)
        {
            mouseDragging = false;
            activeDragCanvas = null;
            ImageCanvas ic = imp != null ? imp.getCanvas() : null;
            if (ic == null) return;
            Rectangle srcRect = ic.getSrcRect();
            if (srcRect.X != startingSrcRect.X || srcRect.Y != startingSrcRect.Y)
            {
                // user has scrolled xy image
                int dy = srcRect.Y - startingSrcRect.Y;
                ImageCanvas yzic = yz_image != null ? yz_image.getCanvas() : null;
                if (yzic != null)
                {
                    Rectangle yzSrcRect = yzic.getSrcRect();
                    if (rotateYZ)
                    {
                        yzSrcRect.X += dy;
                        if (yzSrcRect.X < 0)
                            yzSrcRect.X = 0;
                        if (yzSrcRect.X > yz_image.getWidth() - yzSrcRect.Width)
                            yzSrcRect.X = Math.Max(0, yz_image.getWidth() - yzSrcRect.Width);
                    }
                    else
                    {
                        yzSrcRect.Y += dy;
                        if (yzSrcRect.Y < 0)
                            yzSrcRect.Y = 0;
                        if (yzSrcRect.Y > yz_image.getHeight() - yzSrcRect.Height)
                            yzSrcRect.Y = Math.Max(0, yz_image.getHeight() - yzSrcRect.Height);
                    }
                    yzic.setSourceRect(yzSrcRect);
                    yzic.Invalidate();
                }
                int dx = srcRect.X - startingSrcRect.X;
                ImageCanvas xzic = xz_image != null ? xz_image.getCanvas() : null;
                if (xzic != null)
                {
                    Rectangle xzSrcRect = xzic.getSrcRect();
                    xzSrcRect.X += dx;
                    if (xzSrcRect.X < 0)
                        xzSrcRect.X = 0;
                    if (xzSrcRect.X > xz_image.getWidth() - xzSrcRect.Width)
                        xzSrcRect.X = Math.Max(0, xz_image.getWidth() - xzSrcRect.Width);
                    xzic.setSourceRect(xzSrcRect);
                    xzic.Invalidate();
                }
            }
        }

        /** Refresh the output windows. */
        public void update()
        {
            if (thread == null || !thread.IsAlive)
            {
                if (!done)
                    exec();
                return;
            }
            lock (syncLock)
            {
                updatePending = true;
                Monitor.PulseAll(syncLock);
            }
        }

        private void exec()
        {
            if (imp == null)
                return;
            int width = imp.getWidth();
            int height = imp.getHeight();
            if (hyperstack)
            {
                int mode = IJ.COMPOSITE;
                if (imp.isComposite())
                {
                    mode = ((CompositeImage)imp).getMode();
                    if (mode != currentMode)
                        imageStack = null;
                }
                if (imageStack != null)
                {
                    int c = imp.getChannel();
                    int t = imp.getFrame();
                    if ((mode != IJ.COMPOSITE && c != currentChannel) || t != currentFrame)
                        imageStack = null;
                }
            }
            ImageStack isStack = imageStack;
            if (isStack == null)
                isStack = imageStack = getStack();
            double arat = az / ax;
            double brat = az / ay;
            Point p = crossLoc;
            if (p.Y >= height) p.Y = height - 1;
            if (p.X >= width) p.X = width - 1;
            if (p.X < 0) p.X = 0;
            if (p.Y < 0) p.Y = 0;
            crossLoc = p;
            updateViews(p, isStack);
            GeneralPath path = new GeneralPath();
            drawCross(imp, p, path);
            if (!done)
            {
                if (imp.getOverlay() == null)
                    imp.setOverlay(new Overlay());
                setOverlay(imp, path);
            }
            if (canvas != null)
                canvas.setCustomRoi(true);
            updateCrosses(p.X, p.Y, arat, brat);
            if (syncZoom && canvas != null)
                updateMagnification(p.X, p.Y);
            if (win != null)
                arrangeWindows(sticky);
            initialized = true;
        }

        private void setOverlay(ImagePlus targetImp, GeneralPath path)
        {
            Overlay overlay = targetImp.getOverlay();
            if (overlay == null)
                overlay = new Overlay();
            Roi roi = new ShapeRoi(path);
            roi.setStrokeColor(color);
            roi.setStroke(new BasicStroke(1));
            overlay.remove(CROSS);
            overlay.add(roi, CROSS);
            targetImp.setOverlay(overlay);
        }

        private void updateCrosses(int x, int y, double arat, double brat)
        {
            Point p;
            int z = imp.getNSlices();
            int zlice = imp.getSlice() - 1;
            int zcoord = (int)Math.Round(arat * zlice);
            if (flipXZ)
                zcoord = (int)Math.Round(arat * (z - zlice));
            p = new Point(x, zcoord);
            GeneralPath path = new GeneralPath();
            drawCross(xz_image, p, path);
            if (!done)
                setOverlay(xz_image, path);
            if (rotateYZ)
            {
                if (flipXZ)
                    zcoord = (int)Math.Round(brat * (z - zlice));
                else
                    zcoord = (int)Math.Round(brat * zlice);
                p = new Point(y, zcoord);
            }
            else
            {
                zcoord = (int)Math.Round(arat * zlice);
                p = new Point(zcoord, y);
            }
            path = new GeneralPath();
            drawCross(yz_image, p, path);
            if (!done)
                setOverlay(yz_image, path);
            IJ.ShowStatus(imp.getLocationAsString(crossLoc.X, crossLoc.Y));
        }

        private void onKeyPressed(object? sender, KeyEventArgs e)
        {
            Keys key = e.KeyCode;
            if (key == Keys.Escape)
            {
                IJ.beep();
                dispose();
            }
            else if (IJ.shiftKeyDown())
            {
                int width = imp.getWidth(), height = imp.getHeight();
                Point p = crossLoc;
                switch (key)
                {
                    case Keys.Left: p.X--; if (p.X < 0) p.X = 0; break;
                    case Keys.Right: p.X++; if (p.X >= width) p.X = width - 1; break;
                    case Keys.Up: p.Y--; if (p.Y < 0) p.Y = 0; break;
                    case Keys.Down: p.Y++; if (p.Y >= height) p.Y = height - 1; break;
                    default: return;
                }
                crossLoc = p;
                update();
            }
        }

        public void imageClosed(ImagePlus targetImp)
        {
            if (!done && (targetImp == this.imp || targetImp == xz_image || targetImp == yz_image))
                dispose();
        }

        public void imageOpened(ImagePlus targetImp)
        {
        }

        public void imageUpdated(ImagePlus targetImp)
        {
            if (targetImp == this.imp)
            {
                ImageProcessor ip = targetImp.getProcessor();
                min = ip.getMin();
                max = ip.getMax();
                update();
            }
        }

        public string commandExecuting(string command)
        {
            if (command.Equals("In") || command.Equals("Out"))
            {
                ImagePlus cimp = WindowManager.getCurrentImage();
                if (cimp == null) return command;
                if (cimp == imp)
                {
                    ImageCanvas ic = imp.getCanvas();
                    if (ic == null) return null;
                    int x = ic.screenX(crossLoc.X);
                    int y = ic.screenY(crossLoc.Y);
                    if (command.Equals("In"))
                    {
                        ic.zoomIn(x, y);
                        if (ic.getMagnification() <= 1.0) imp.repaintWindow();
                    }
                    else
                    {
                        ic.zoomOut(x, y);
                        if (ic.getMagnification() < 1.0) imp.repaintWindow();
                    }
                    xyX = crossLoc.X;
                    xyY = crossLoc.Y;
                    update();
                    return null;
                }
                else if (cimp == xz_image || cimp == yz_image)
                {
                    syncZoom = false;
                    return command;
                }
                else
                    return command;
            }
            else if (command.Equals("Flip Vertically") && xz_image != null)
            {
                if (xz_image == WindowManager.getCurrentImage())
                {
                    flipXZ = !flipXZ;
                    update();
                    return null;
                }
                else
                    return command;
            }
            else
                return command;
        }

        private void onWindowActivated(object? sender, EventArgs e)
        {
            arrangeWindows(sticky);
        }

        private void onWindowClosing(object? sender, FormClosingEventArgs e)
        {
            if (!done)
                dispose();
        }

        private void onMouseWheelMoved(object? sender, MouseEventArgs e)
        {
            int rot = e.Delta < 0 ? 1 : (e.Delta > 0 ? -1 : 0);
            if (xz_image != null && sender == xz_image.getWindow())
                crossLoc = new Point(crossLoc.X, crossLoc.Y + rot);
            else if (yz_image != null && sender == yz_image.getWindow())
                crossLoc = new Point(crossLoc.X + rot, crossLoc.Y);
            update();
        }

        private void onFocusGained(object? sender, EventArgs e)
        {
            ImageCanvas ic = imp != null ? imp.getCanvas() : null;
            if (ic != null) ic.Focus();
            arrangeWindows(sticky);
        }

        private void onFocusLost(object? sender, EventArgs e)
        {
            arrangeWindows(sticky);
        }

        public static ImagePlus getImage()
        {
            return instance != null ? instance.imp : null;
        }

        public static int getImageID()
        {
            ImagePlus img = getImage();
            return img != null ? img.getID() : 0;
        }

        /** Returns the IDs of the XY, YZ and XZ images as an int array. */
        public static int[] getImageIDs()
        {
            int[] ids = new int[3];
            Orthogonal_Views instance2 = getInstance();
            if (instance2 == null)
                return ids;
            ids[0] = instance2.imp.getID();
            ids[1] = instance2.yz_image.getID();
            ids[2] = instance2.xz_image.getID();
            return ids;
        }

        public static void stop()
        {
            if (instance != null)
                instance.dispose();
        }

        public static void start()
        {
            if (instance == null)
                IJ.run("Orthogonal Views");
        }

        public static void start(ImagePlus targetImp)
        {
            if (instance != null)
                stop();
            if (targetImp != null)
            {
                ImagePlus prev = WindowManager.getTempCurrentImage();
                WindowManager.setTempCurrentImage(targetImp);
                try
                {
                    new Orthogonal_Views().run("");
                }
                finally
                {
                    WindowManager.setTempCurrentImage(prev);
                }
            }
            else
            {
                start();
            }
        }

        public static bool isOrthoViewsImage(ImagePlus targetImp)
        {
            lock (typeof(Orthogonal_Views))
            {
                if (targetImp == null || instance == null)
                    return false;
                return targetImp == instance.imp || targetImp == instance.xz_image || targetImp == instance.yz_image;
            }
        }

        public static Orthogonal_Views getInstance()
        {
            return instance;
        }

        public int[] getCrossLoc()
        {
            int[] loc = new int[3];
            loc[0] = crossLoc.X;
            loc[1] = crossLoc.Y;
            loc[2] = imp.getSlice() - 1;
            return loc;
        }

        public void setCrossLoc(int x, int y, int z)
        {
            crossLoc = new Point(x, y);
            int slice = z + 1;
            if (slice != imp.getSlice())
            {
                if (hyperstack)
                    imp.setPosition(imp.getChannel(), slice, imp.getFrame());
                else
                    imp.setSlice(slice);
                sliceSet = true;
            }
            if (thread != null && thread.IsAlive)
            {
                while (!initialized && !done)
                    IJ.wait(10);
            }
            update();
        }

        public ImagePlus getXZImage()
        {
            return xz_image;
        }

        public ImagePlus getYZImage()
        {
            return yz_image;
        }

        private void runLoop()
        {
            while (!done)
            {
                lock (syncLock)
                {
                    while (!updatePending && !done)
                        Monitor.Wait(syncLock);
                    updatePending = false;
                }
                if (!done)
                    exec();
            }
        }
    }
}
