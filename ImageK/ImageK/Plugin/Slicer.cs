using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements the Image/Stacks/Reslice command. */
    public class Slicer : PlugIn
    {
        private static readonly string[] starts = { "Top", "Left", "Bottom", "Right" };
        private static string startAtS = starts[0];
        private static bool rotateS;
        private static bool flipS;
        private static int sliceCountS = 1;

        private string startAt = starts[0];
        private bool rotate;
        private bool flip;
        private int sliceCount = 1;
        private bool nointerpolate = Prefs.avoidResliceInterpolation;
        private double inputZSpacing = 1.0;
        private double outputZSpacing = 1.0;
        private int outputSlices = 1;
        private bool noRoi;
        private bool rgb, notFloat;
        private ImagePlus imp;
        private double gx1, gy1, gx2, gy2, gLength;

        private int n;
        private double[] x;
        private double[] y;
        private int xbase;
        private int ybase;
        private double length;
        private double[] segmentLengths;
        private double[] dx;
        private double[] dy;

        public void run(string arg)
        {
            imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            int stackSize = imp.getStackSize();
            Roi roi = imp.getRoi();
            int roiType = roi != null ? roi.getType() : 0;
            if (stackSize < 2 && roi != null && roiType != Roi.RECTANGLE)
            {
                IJ.error("Reslice...", "Stack required");
                return;
            }
            if (roi != null && roiType != Roi.RECTANGLE && roiType != Roi.LINE && roiType != Roi.POLYLINE && roiType != Roi.FREELINE)
            {
                IJ.error("Reslice...", "Line or rectangular selection required");
                return;
            }
            if (!showDialog(imp))
                return;
            long startTime = Environment.TickCount64;
            rgb = imp.getType() == ImagePlus.COLOR_RGB;
            notFloat = !rgb && imp.getType() != ImagePlus.GRAY32;
            ImagePlus imp2 = imp.isHyperStack() ? resliceHyperstack(imp) : reslice(imp);
            if (imp2 == null)
                return;
            ImageProcessor ip = imp.getProcessor();
            if (!rgb)
                imp2.getProcessor().setMinAndMax(ip.getMin(), ip.getMax());
            imp2.Show();
            if (noRoi)
                imp.deleteRoi();
            else
                imp.draw();
            IJ.ShowStatus(IJ.d2s((Environment.TickCount64 - startTime) / 1000.0, 2) + " seconds");
        }

        public ImagePlus reslice(ImagePlus imp)
        {
            this.imp = imp;
            rgb = imp.getType() == ImagePlus.COLOR_RGB;
            notFloat = !rgb && imp.getType() != ImagePlus.GRAY32;
            ImagePlus imp2;
            Roi roi = imp.getRoi();
            int roiType = roi != null ? roi.getType() : 0;
            Calibration origCal = imp.getCalibration();
            inputZSpacing = Math.Abs(origCal.pixelDepth);
            if (inputZSpacing == 0.0) inputZSpacing = 1.0;
            bool globalCalibration = false;
            if (nointerpolate)
            {
                globalCalibration = imp.getGlobalCalibration() != null;
                imp.setGlobalCalibration(null);
                Calibration tmpCal = origCal.copy();
                tmpCal.pixelWidth = 1.0;
                tmpCal.pixelHeight = 1.0;
                tmpCal.pixelDepth = 1.0;
                imp.setCalibration(tmpCal);
                inputZSpacing = 1.0;
                if (roiType != Roi.LINE)
                    outputZSpacing = 1.0;
            }
            double zSpacing = inputZSpacing / imp.getCalibration().pixelWidth;
            if (roi == null || roiType == Roi.RECTANGLE || roiType == Roi.LINE)
            {
                imp2 = resliceRectOrLine(imp);
            }
            else
            {
                string status = imp.getStack().isVirtual() ? "" : null;
                IJ.ShowStatus("Reslice...");
                x = null;
                ImageProcessor ip2 = getSlice(imp, 0.0, 0.0, 0.0, 0.0, status);
                imp2 = new ImagePlus("Reslice of " + imp.getShortTitle(), ip2);
            }
            if (nointerpolate)
            {
                if (globalCalibration)
                    imp.setGlobalCalibration(origCal);
                imp.setCalibration(origCal);
            }
            bool horizontal = false;
            bool vertical = false;
            if (roi == null || roiType == Roi.RECTANGLE)
            {
                if (startAt.Equals(starts[0]) || startAt.Equals(starts[2]))
                    horizontal = true;
                else
                    vertical = true;
            }
            if (roi != null && roiType == Roi.LINE)
            {
                Line l = (Line)roi;
                horizontal = (l.y2 - l.y1) == 0;
                vertical = (l.x2 - l.x1) == 0;
            }
            if (imp2 == null) return null;
            imp2.setCalibration(imp.getCalibration());
            Calibration cal = imp2.getCalibration();
            if (horizontal)
            {
                cal.pixelWidth = origCal.pixelWidth;
                cal.pixelHeight = origCal.pixelDepth / zSpacing;
                cal.pixelDepth = origCal.pixelHeight * outputZSpacing;
            }
            else if (vertical)
            {
                cal.pixelWidth = origCal.pixelHeight;
                cal.pixelHeight = origCal.pixelDepth / zSpacing;
                cal.pixelDepth = origCal.pixelWidth * outputZSpacing;
            }
            else
            {
                if (origCal.pixelHeight == origCal.pixelWidth)
                {
                    cal.pixelWidth = origCal.pixelWidth;
                    cal.pixelHeight = origCal.pixelDepth / zSpacing;
                    cal.pixelDepth = origCal.pixelWidth * outputZSpacing;
                }
                else
                {
                    cal.pixelWidth = cal.pixelHeight = cal.pixelDepth = 1.0;
                    cal.setUnit("pixel");
                }
            }
            if (rotate)
            {
                double tmp = cal.pixelWidth;
                cal.pixelWidth = cal.pixelHeight;
                cal.pixelHeight = tmp;
            }
            return imp2;
        }

        ImagePlus resliceHyperstack(ImagePlus imp)
        {
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            if (slices == 1)
                return resliceTimeLapseHyperstack(imp);
            int c1 = imp.getChannel();
            int z1 = imp.getSlice();
            int t1 = imp.getFrame();
            int width = imp.getWidth();
            int height = imp.getHeight();
            ImagePlus imp2 = null;
            ImageStack stack2 = null;
            Roi roi = imp.getRoi();
            for (int t = 1; t <= frames; t++)
            {
                for (int c = 1; c <= channels; c++)
                {
                    ImageStack tmp1Stack = new ImageStack(width, height);
                    for (int z = 1; z <= slices; z++)
                    {
                        imp.setPositionWithoutUpdate(c, z, t);
                        tmp1Stack.addSlice(null, imp.getProcessor());
                    }
                    ImagePlus tmp1 = new ImagePlus("tmp", tmp1Stack);
                    tmp1.setCalibration(imp.getCalibration());
                    tmp1.setRoi(roi);
                    ImagePlus tmp2 = reslice(tmp1);
                    int slices2 = tmp2.getStackSize();
                    if (imp2 == null)
                    {
                        imp2 = tmp2.createHyperStack("Reslice of " + imp.getTitle(), channels, slices2, frames, tmp2.getBitDepth());
                        stack2 = imp2.getStack();
                    }
                    ImageStack tmp2Stack = tmp2.getStack();
                    for (int z = 1; z <= slices2; z++)
                    {
                        int n2 = imp2.getStackIndex(c, z, t);
                        stack2.setPixels(tmp2Stack.getPixels(z), n2);
                    }
                }
            }
            imp.setPosition(c1, z1, t1);
            return imp2;
        }

        ImagePlus resliceTimeLapseHyperstack(ImagePlus imp)
        {
            int channels = imp.getNChannels();
            int frames = imp.getNFrames();
            int c1 = imp.getChannel();
            int t1 = imp.getFrame();
            int width = imp.getWidth();
            int height = imp.getHeight();
            ImagePlus imp2 = null;
            ImageStack stack2 = null;
            Roi roi = imp.getRoi();
            int z = 1;
            for (int c = 1; c <= channels; c++)
            {
                ImageStack tmp1Stack = new ImageStack(width, height);
                for (int t = 1; t <= frames; t++)
                {
                    imp.setPositionWithoutUpdate(c, z, t);
                    tmp1Stack.addSlice(null, imp.getProcessor());
                }
                ImagePlus tmp1 = new ImagePlus("tmp", tmp1Stack);
                tmp1.setCalibration(imp.getCalibration());
                tmp1.setRoi(roi);
                ImagePlus tmp2 = reslice(tmp1);
                int frames2 = tmp2.getStackSize();
                if (imp2 == null)
                {
                    imp2 = tmp2.createHyperStack("Reslice of " + imp.getTitle(), channels, 1, frames2, tmp2.getBitDepth());
                    stack2 = imp2.getStack();
                }
                ImageStack tmp2Stack = tmp2.getStack();
                for (int t = 1; t <= frames2; t++)
                {
                    int n2 = imp2.getStackIndex(c, z, t);
                    stack2.setPixels(tmp2Stack.getPixels(t), n2);
                }
            }
            imp.setPosition(c1, 1, t1);
            return imp2;
        }

        bool showDialog(ImagePlus imp)
        {
            Calibration cal = imp.getCalibration();
            if (cal.pixelDepth < 0.0)
                cal.pixelDepth = -cal.pixelDepth;
            string units = cal.getUnits();
            if (cal.pixelWidth == 0.0)
                cal.pixelWidth = 1.0;
            inputZSpacing = cal.pixelDepth;
            double outputSpacing = cal.pixelDepth;
            Roi roi = imp.getRoi();
            bool line = roi != null && roi.getType() == Roi.LINE;
            if (line) saveLineInfo(roi);
            string macroOptions = Macro.GetOptions();
            bool macroRunning = macroOptions != null;
            if (macroRunning)
            {
                if (macroOptions.Contains("input="))
                    macroOptions = macroOptions.Replace("slice=", "slice_count=");
                macroOptions = macroOptions.Replace("slice=", "output=");
                Macro.setOptions(macroOptions);
                nointerpolate = false;
            }
            else
            {
                startAt = startAtS;
                rotate = rotateS;
                flip = flipS;
                sliceCount = sliceCountS;
            }
            GenericDialog gd = new GenericDialog("Reslice");
            gd.addNumericField("Output spacing (" + units + "):", outputSpacing, 3);
            if (line)
            {
                if (!IJ.isMacro()) outputSlices = sliceCount;
                gd.addNumericField("Slice_count:", outputSlices, 0);
            }
            else
            {
                gd.addChoice("Start at:", starts, startAt);
            }
            gd.addCheckbox("Flip vertically", flip);
            gd.addCheckbox("Rotate 90 degrees", rotate);
            gd.addCheckbox("Avoid interpolation", nointerpolate);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            outputZSpacing = gd.getNextNumber() / cal.pixelWidth;
            if (line)
            {
                outputSlices = (int)gd.getNextNumber();
                if (!IJ.isMacro()) sliceCount = outputSlices;
                imp.setRoi(roi);
            }
            else
            {
                startAt = gd.getNextChoice();
            }
            flip = gd.getNextBoolean();
            rotate = gd.getNextBoolean();
            nointerpolate = gd.getNextBoolean();
            if (!macroRunning)
            {
                Prefs.avoidResliceInterpolation = nointerpolate;
                startAtS = startAt;
                rotateS = rotate;
                flipS = flip;
                sliceCountS = sliceCount;
            }
            return true;
        }

        void saveLineInfo(Roi roi)
        {
            Line line = (Line)roi;
            gx1 = line.x1;
            gy1 = line.y1;
            gx2 = line.x2;
            gy2 = line.y2;
            gLength = line.getRawLength();
        }

        ImagePlus resliceRectOrLine(ImagePlus imp)
        {
            double x1 = 0.0, y1 = 0.0, x2 = 0.0, y2 = 0.0, xInc = 0.0, yInc = 0.0;
            noRoi = false;

            Roi roi = imp.getRoi();
            if (roi == null)
            {
                noRoi = true;
                imp.setRoi(0, 0, imp.getWidth(), imp.getHeight());
                roi = imp.getRoi();
            }
            if (roi.getType() == Roi.RECTANGLE)
            {
                Rectangle r = roi.getBounds();
                if (startAt.Equals(starts[0]))
                {
                    x1 = r.X; y1 = r.Y; x2 = r.X + r.Width; y2 = r.Y;
                    xInc = 0.0; yInc = outputZSpacing;
                    outputSlices = (int)(r.Height / outputZSpacing);
                }
                else if (startAt.Equals(starts[1]))
                {
                    x1 = r.X; y1 = r.Y; x2 = r.X; y2 = r.Y + r.Height;
                    xInc = outputZSpacing; yInc = 0.0;
                    outputSlices = (int)(r.Width / outputZSpacing);
                }
                else if (startAt.Equals(starts[2]))
                {
                    x1 = r.X; y1 = r.Y + r.Height - 1; x2 = r.X + r.Width; y2 = r.Y + r.Height - 1;
                    xInc = 0.0; yInc = -outputZSpacing;
                    outputSlices = (int)(r.Height / outputZSpacing);
                }
                else if (startAt.Equals(starts[3]))
                {
                    x1 = r.X + r.Width - 1; y1 = r.Y; x2 = r.X + r.Width - 1; y2 = r.Y + r.Height;
                    xInc = -outputZSpacing; yInc = 0.0;
                    outputSlices = (int)(r.Width / outputZSpacing);
                }
            }
            else if (roi.getType() == Roi.LINE)
            {
                Line line = (Line)roi;
                x1 = line.x1; y1 = line.y1; x2 = line.x2; y2 = line.y2;
                double ldx = x2 - x1;
                double ldy = y2 - y1;
                double nrm = Math.Sqrt(ldx * ldx + ldy * ldy) / outputZSpacing;
                xInc = -(ldy / nrm);
                yInc = ldx / nrm;
            }
            else
            {
                return null;
            }

            if (outputSlices <= 0)
            {
                IJ.error("Reslicer", "Output Z spacing (" + IJ.d2s(outputZSpacing, 0) + " pixels) is too large.");
                return null;
            }
            bool virtualStack = imp.getStack().isVirtual();
            string status = null;
            ImageStack stack2 = null;
            IJ.resetEscape();
            bool macro = IJ.isMacro();
            for (int i = 0; i < outputSlices; i++)
            {
                if (virtualStack)
                    status = outputSlices > 1 ? (i + 1) + "/" + outputSlices + ", " : "";
                ImageProcessor ip = getSlice(imp, x1, y1, x2, y2, status);
                if (macro && outputSlices > 1)
                    IJ.showProgress(i, outputSlices - 1);
                if (stack2 == null)
                {
                    stack2 = createOutputStack(imp, ip);
                    if (stack2 == null || stack2.getSize() < outputSlices) return null;
                }
                stack2.setPixels(ip.getPixels(), i + 1);
                x1 += xInc; x2 += xInc; y1 += yInc; y2 += yInc;
                if (IJ.escapePressed())
                {
                    IJ.beep();
                    IJ.showProgress(1.0);
                    return null;
                }
            }
            if (macro) IJ.showProgress(1.0);
            if (noRoi) imp.deleteRoi();
            return new ImagePlus("Reslice of " + imp.getShortTitle(), stack2);
        }

        ImageStack createOutputStack(ImagePlus imp, ImageProcessor ip)
        {
            int bitDepth = imp.getBitDepth();
            int w2 = ip.getWidth(), h2 = ip.getHeight(), d2 = outputSlices;
            int flags = NewImage.FILL_BLACK + NewImage.CHECK_AVAILABLE_MEMORY;
            ImagePlus imp2 = NewImage.createImage("temp", w2, h2, d2, bitDepth, flags);
            if (imp2 == null)
                return null;
            ImageStack stack2 = imp2.getStack();
            stack2.setColorModel(ip.getColorModel());
            return stack2;
        }

        ImageProcessor getSlice(ImagePlus imp, double x1, double y1, double x2, double y2, string status)
        {
            Roi roi = imp.getRoi();
            int roiType = roi != null ? roi.getType() : 0;
            ImageStack stack = imp.getStack();
            int stackSize = stack.size();
            ImageProcessor ip, ip2 = null;
            float[] line = null;
            bool ortho = ((int)x1 == x1 && (int)y1 == y1 && x1 == x2) || y1 == y2;
            for (int i = 0; i < stackSize; i++)
            {
                ip = stack.getProcessor(flip ? stackSize - i : i + 1);
                if (ip == null)
                {
                    imp.setSlice(flip ? stackSize - i : i + 1);
                    ip = imp.getProcessor();
                }
                if (roiType == Roi.POLYLINE || roiType == Roi.FREELINE)
                    line = getIrregularProfile(roi, ip);
                else if (ortho)
                    line = getOrthoLine(ip, (int)x1, (int)y1, (int)x2, (int)y2, line);
                else
                    line = getLine(ip, x1, y1, x2, y2, line);
                if (rotate)
                {
                    if (i == 0) ip2 = ip.createProcessor(stackSize, line.Length);
                    putColumn(ip2, i, 0, line, line.Length);
                }
                else
                {
                    if (i == 0) ip2 = ip.createProcessor(line.Length, stackSize);
                    putRow(ip2, 0, i, line, line.Length);
                }
                if (status != null) IJ.ShowStatus("Slicing: " + status + i + "/" + stackSize);
            }
            Calibration cal = imp.getCalibration();
            double zSpacing = inputZSpacing / cal.pixelWidth;
            if (zSpacing != 1.0 && !nointerpolate)
            {
                ip2.setInterpolate(true);
                if (rotate)
                    ip2 = ip2.resize(Math.Max(1, (int)(stackSize * zSpacing)), line.Length);
                else
                    ip2 = ip2.resize(line.Length, Math.Max(1, (int)(stackSize * zSpacing)));
            }
            return ip2;
        }

        public void putRow(ImageProcessor ip, int x, int y, float[] data, int length)
        {
            if (rgb)
            {
                for (int i = 0; i < length; i++)
                    ip.putPixel(x++, y, BitConverter.SingleToInt32Bits(data[i]));
            }
            else
            {
                for (int i = 0; i < length; i++)
                    ip.setf(x++, y, data[i]);
            }
        }

        public void putColumn(ImageProcessor ip, int x, int y, float[] data, int length)
        {
            if (rgb)
            {
                for (int i = 0; i < length; i++)
                    ip.putPixel(x, y++, BitConverter.SingleToInt32Bits(data[i]));
            }
            else
            {
                for (int i = 0; i < length; i++)
                    ip.setf(x, y++, data[i]);
            }
        }

        float[] getIrregularProfile(Roi roi, ImageProcessor ip)
        {
            if (x == null)
                doIrregularSetup(roi);
            float[] values = new float[Math.Max(1, (int)length)];
            double leftOver = 1.0;
            double distance = 0.0;
            for (int i = 0; i < n; i++)
            {
                double len = segmentLengths[i];
                if (len == 0.0) continue;
                double xinc = dx[i] / len;
                double yinc = dy[i] / len;
                double start = 1.0 - leftOver;
                double rx = xbase + x[i] + start * xinc;
                double ry = ybase + y[i] + start * yinc;
                double len2 = len - start;
                int n2 = (int)len2;
                for (int j = 0; j <= n2; j++)
                {
                    int index = (int)distance + j;
                    if (index < values.Length)
                    {
                        if (notFloat)
                            values[index] = (float)ip.getInterpolatedPixel(rx, ry);
                        else if (rgb)
                            values[index] = BitConverter.Int32BitsToSingle(ip.getPixelInterpolated(rx, ry) & 0xffffff);
                        else
                            values[index] = (float)ip.getInterpolatedValue(rx, ry);
                    }
                    rx += xinc;
                    ry += yinc;
                }
                distance += len;
                leftOver = len2 - n2;
            }
            return values;
        }

        void doIrregularSetup(Roi roi)
        {
            n = ((PolygonRoi)roi).getNCoordinates();
            int[] ix = ((PolygonRoi)roi).getXCoordinates();
            int[] iy = ((PolygonRoi)roi).getYCoordinates();
            x = new double[n];
            y = new double[n];
            for (int i = 0; i < n; i++)
            {
                x[i] = ix[i];
                y[i] = iy[i];
            }
            if (roi.getType() == Roi.FREELINE)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    x[i] = (x[i - 1] + x[i] + x[i + 1]) / 3.0 + 0.5;
                    y[i] = (y[i - 1] + y[i] + y[i + 1]) / 3.0 + 0.5;
                }
            }
            Rectangle r = roi.getBounds();
            xbase = r.X;
            ybase = r.Y;
            length = 0.0;
            segmentLengths = new double[n];
            dx = new double[n];
            dy = new double[n];
            for (int i = 0; i < n - 1; i++)
            {
                double xdelta = x[i + 1] - x[i];
                double ydelta = y[i + 1] - y[i];
                double segmentLength = Math.Sqrt(xdelta * xdelta + ydelta * ydelta);
                length += segmentLength;
                segmentLengths[i] = segmentLength;
                dx[i] = xdelta;
                dy[i] = ydelta;
            }
        }

        private float[] getLine(ImageProcessor ip, double x1, double y1, double x2, double y2, float[] data)
        {
            double ldx = x2 - x1;
            double ldy = y2 - y1;
            int count = Math.Max(1, (int)Math.Round(Math.Sqrt(ldx * ldx + ldy * ldy)));
            if (data == null || data.Length != count)
                data = new float[count];
            double xinc = ldx / count;
            double yinc = ldy / count;
            double rx = x1, ry = y1;
            for (int i = 0; i < count; i++)
            {
                if (notFloat)
                    data[i] = (float)ip.getInterpolatedPixel(rx, ry);
                else if (rgb)
                    data[i] = BitConverter.Int32BitsToSingle(ip.getPixelInterpolated(rx, ry) & 0xffffff);
                else
                    data[i] = (float)ip.getInterpolatedValue(rx, ry);
                rx += xinc;
                ry += yinc;
            }
            return data;
        }

        private float[] getOrthoLine(ImageProcessor ip, int x1, int y1, int x2, int y2, float[] data)
        {
            int w = ip.getWidth();
            int h = ip.getHeight();
            bool checkBounds = x1 < 0 || x1 >= w || y1 < 0 || y1 >= h || x2 < 0 || x2 > w || y2 < 0 || y2 > h;
            int ldx = x2 - x1;
            int ldy = y2 - y1;
            int count = Math.Max(1, Math.Max(Math.Abs(ldx), Math.Abs(ldy)));
            if (data == null || data.Length != count)
                data = new float[count];
            int xinc = ldx / count;
            int yinc = ldy / count;
            for (int i = 0; i < count; i++)
            {
                if (rgb)
                    data[i] = BitConverter.Int32BitsToSingle(((ColorProcessor)ip).getPixel(x1, y1) & 0xffffff);
                else if (checkBounds)
                    data[i] = x1 >= 0 && x1 < w && y1 >= 0 && y1 < h ? ip.getf(x1, y1) : 0f;
                else
                    data[i] = ip.getf(x1, y1);
                x1 += xinc;
                y1 += yinc;
            }
            return data;
        }
    }
}
