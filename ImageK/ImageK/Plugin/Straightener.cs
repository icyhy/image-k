using System;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Selection/Straighten command. */
    public class Straightener : PlugIn
    {
        private static bool processStack;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            Roi roi = imp.getRoi();
            bool rotatedRectangle = roi != null && (roi is RotatedRectRoi);
            if (roi == null || !(roi.isLine() || rotatedRectangle))
            {
                IJ.error("Straightener", "Line, or rotated rectangle, selection required");
                return;
            }
            if (rotatedRectangle)
            {
                IJ.run(imp, "Duplicate...", " ");
                return;
            }
            if (!imp.Lock())
                return;
            int width = (int)Math.Round(roi.getStrokeWidth());
            bool isMacro = IJ.isMacro() && Macro.GetOptions() != null;
            int stackSize = imp.getStackSize();
            if (stackSize == 1)
                processStack = false;
            if (imp.isComposite())
                processStack = true;
            string newTitle = WindowManager.getUniqueName(imp.getTitle());
            if (width <= 1 || isMacro || stackSize > 1)
            {
                if (width <= 1) width = 20;
                GenericDialog gd = new GenericDialog("Straightener");
                gd.addStringField("Title:", newTitle, 15);
                gd.addNumericField("Line Width:", width, 0, 3, "pixels");
                if (stackSize > 1)
                    gd.addCheckbox("Process Entire Stack", processStack);
                gd.showDialog();
                if (gd.wasCanceled())
                {
                    imp.Unlock();
                    return;
                }
                newTitle = gd.getNextString();
                width = (int)gd.getNextNumber();
                roi.setStrokeWidth(width);
                if (stackSize > 1)
                    processStack = gd.getNextBoolean();
            }
            roi = (Roi)imp.getRoi().clone();
            int type = roi.getType();
            if (type == Roi.FREELINE)
                IJ.run(imp, "Fit Spline", "");
            ImageProcessor ip2 = null;
            ImagePlus imp2 = null;
            if (processStack)
            {
                ImageStack stack2 = straightenStack(imp, roi, width);
                imp2 = new ImagePlus(newTitle, stack2);
                if (imp.isComposite())
                {
                    Process.ImageConverter.setDoScaling(false);
                    if (imp.getBitDepth() == 8)
                        new StackConverter(imp2).convertToGray8();
                    else if (imp.getBitDepth() == 16)
                        new StackConverter(imp2).convertToGray16();
                    Process.ImageConverter.setDoScaling(true);
                }
            }
            else
            {
                ip2 = straighten(imp, roi, width);
                if (ip2 != null)
                    imp2 = new ImagePlus(newTitle, ip2);
            }
            imp.Unlock();
            if (imp2 == null)
                return;
            Calibration cal = imp.getCalibration();
            if (cal.pixelWidth == cal.pixelHeight)
                imp2.setCalibration(cal);
            if (imp.isComposite())
            {
                LUT[] luts = imp.getLuts();
                CompositeImage cImp = new CompositeImage(imp2);
                cImp.setLuts(luts);
                cImp.setMode(imp.getDisplayMode());
                cImp.Show();
            }
            else
            {
                imp2.Show();
            }
        }

        public ImageProcessor straighten(ImagePlus imp, Roi roi, int width)
        {
            ImageProcessor ip2;
            if (imp.getBitDepth() == 24 && roi.getType() != Roi.LINE)
                ip2 = straightenRGB(imp, width);
            else if (imp.isComposite() && ((CompositeImage)imp).getMode() == IJ.COMPOSITE)
            {
                if (roi.getType() == Roi.LINE)
                    ip2 = rotateCompositeLine(imp, width);
                else
                    ip2 = straightenComposite(imp, width);
            }
            else if (roi.getType() == Roi.LINE)
                ip2 = rotateLine(imp, width);
            else
                ip2 = straightenLine(imp, width);
            return ip2;
        }

        public ImageStack straightenStack(ImagePlus imp, Roi roi, int width)
        {
            int current = imp.getCurrentSlice();
            int n = imp.getStackSize();
            ImageStack stack2 = null;
            for (int i = 1; i <= n; i++)
            {
                IJ.showProgress(i, n);
                imp.setSlice(i);
                ImageProcessor ip2 = straighten(imp, roi, width);
                if (stack2 == null)
                    stack2 = new ImageStack(ip2.getWidth(), ip2.getHeight());
                stack2.addSlice(null, ip2);
            }
            imp.setSlice(current);
            return stack2;
        }

        public ImageProcessor straightenLine(ImagePlus imp, int width)
        {
            return straightenLine(imp, null, width);
        }

        public ImageProcessor straightenLine(ImagePlus imp, Line line, int width)
        {
            Roi tempRoi = imp.getRoi();
            if (line != null)
            {
                tempRoi = line;
                width = (int)line.getStrokeWidth();
            }
            if (tempRoi == null)
                return null;
            if (tempRoi is Line ln)
            {
                FloatPolygon fp = ln.getFloatPoints();
                tempRoi = new PolygonRoi(fp.xpoints, fp.ypoints, 2, Roi.POLYLINE);
            }
            else if (!(tempRoi is PolygonRoi))
                return null;

            PolygonRoi roi = (PolygonRoi)tempRoi;
            if (roi == null)
                return null;
            if (roi.getState() == Roi.CONSTRUCTING)
                roi.exitConstructingMode();
            if (roi.isSplineFit())
                roi.removeSplineFit();
            int type = roi.getType();
            roi.fitSplineForStraightening();
            if (roi.getNCoordinates() < 2)
                return null;
            FloatPolygon p = roi.getFloatPolygon();
            int n = p.npoints;
            ImageProcessor ip = imp.getProcessor();
            ImageProcessor ip2 = new FloatProcessor(n, width);
            double x1, y1;
            double x2 = p.xpoints[0] - (p.xpoints[1] - p.xpoints[0]);
            double y2 = p.ypoints[0] - (p.ypoints[1] - p.ypoints[0]);
            if (width <= 1)
                ip2.putPixelValue(0, 0, ip.getInterpolatedValue(x2, y2));
            for (int i = 0; i < n; i++)
            {
                if (!processStack && (i % 10) == 0)
                    IJ.showProgress(i, n);
                x1 = x2;
                y1 = y2;
                x2 = p.xpoints[i];
                y2 = p.ypoints[i];
                if (width == 1)
                {
                    ip2.putPixelValue(i, 0, ip.getInterpolatedValue(x2, y2));
                    continue;
                }
                double dx = x2 - x1;
                double dy = y1 - y2;
                double length = (float)Math.Sqrt(dx * dx + dy * dy);
                dx /= length;
                dy /= length;
                double x = x2 - dy * (width - 1) / 2.0;
                double y = y2 - dx * (width - 1) / 2.0;
                int j = 0;
                int n2 = width;
                do
                {
                    ip2.putPixelValue(i, j++, ip.getInterpolatedValue(x, y));
                    x += dy;
                    y += dx;
                } while (--n2 > 0);
            }
            if (!processStack)
                IJ.showProgress(n, n);
            if (type == Roi.FREELINE)
                roi.removeSplineFit();
            else
                imp.draw();
            if (imp.getBitDepth() != 24)
            {
                ip2.setColorModel(ip.getColorModel());
                ip2.resetMinAndMax();
            }
            return ip2;
        }

        public ImageProcessor rotateLine(ImagePlus imp, int width)
        {
            Roi roi = imp.getRoi();
            if (roi == null || roi.getType() != Roi.LINE)
                throw new ArgumentException("Straight line selection expected");
            ImageProcessor ip2 = imp.getBitDepth() == 24 ? straightenRGB(imp, width) : straightenLine(imp, width);
            return ip2;
        }

        private ImageProcessor straightenRGB(ImagePlus imp, int width)
        {
            int w = imp.getWidth(), h = imp.getHeight();
            int size = w * h;
            byte[] r = new byte[size];
            byte[] g = new byte[size];
            byte[] b = new byte[size];
            ColorProcessor cp = (ColorProcessor)imp.getProcessor();
            cp.getRGB(r, g, b);
            Roi roi = imp.getRoi();
            if (roi == null)
                return null;
            ImagePlus imp2 = new ImagePlus("red", new ByteProcessor(w, h, r, null));
            imp2.setRoi((Roi)roi.clone());
            ImageProcessor red = straightenLine(imp2, width);
            if (red == null) return null;
            imp2 = new ImagePlus("green", new ByteProcessor(w, h, g, null));
            imp2.setRoi((Roi)roi.clone());
            ImageProcessor green = straightenLine(imp2, width);
            if (green == null) return null;
            imp2 = new ImagePlus("blue", new ByteProcessor(w, h, b, null));
            imp2.setRoi((Roi)roi.clone());
            ImageProcessor blue = straightenLine(imp2, width);
            if (blue == null) return null;
            ColorProcessor cp2 = new ColorProcessor(red.getWidth(), red.getHeight());
            red = red.convertToByte(false);
            green = green.convertToByte(false);
            blue = blue.convertToByte(false);
            cp2.setRGB((byte[])red.getPixels(), (byte[])green.getPixels(), (byte[])blue.getPixels());
            imp.setRoi(imp2.getRoi());
            return cp2;
        }

        private ImageProcessor straightenComposite(ImagePlus imp, int width)
        {
            System.Drawing.Image img = imp.getImage();
            ImagePlus imp2 = new ImagePlus("temp", new ColorProcessor(img));
            imp2.setRoi(imp.getRoi());
            ImageProcessor ip2 = straightenRGB(imp2, width);
            imp.setRoi(imp2.getRoi());
            return ip2;
        }

        private ImageProcessor rotateCompositeLine(ImagePlus imp, int width)
        {
            System.Drawing.Image img = imp.getImage();
            ImagePlus imp2 = new ImagePlus("temp", new ColorProcessor(img));
            imp2.setRoi(imp.getRoi());
            ImageProcessor ip2 = rotateLine(imp2, width);
            return ip2;
        }
    }
}
