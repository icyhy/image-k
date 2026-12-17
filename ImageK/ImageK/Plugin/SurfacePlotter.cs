using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Plugin
{
    public class SurfacePlotter : PlugIn
    {
        private const int fontSize = 14;
        private static int plotWidth = 350;
        private static int polygonMultiplier = 100;
        private static bool oneToOne;
        private static bool firstTime = true;

        private static bool showWireframe = false;
        private static bool showGrayscale = true;
        private static bool showAxis = true;
        private static bool whiteBackground = false;
        private static bool blackFill = false;
        private static bool smooth = true;

        private ImagePlus img;
        private bool invertedLut;
        private readonly double angleInDegrees = 35;
        private readonly double angle2InDegrees = 15.0;
        private readonly double yinc2;
        private double p1x, p1y;
        private double p2x, p2y;
        private double p3x, p3y;
        private LookUpTable lut;

        public SurfacePlotter()
        {
            double angle2 = (angle2InDegrees / 360.0) * 2.0 * Math.PI;
            yinc2 = Math.Sin(angle2);
        }

        public void run(string arg)
        {
            img = WindowManager.getCurrentImage();
            if (img == null)
            {
                IJ.noImage();
                return;
            }
            if (img.getType() == ImagePlus.COLOR_RGB)
            {
                IJ.error("Surface Plotter", "Grayscale or pseudo-color image required");
                return;
            }
            invertedLut = img.getProcessor().isInvertedLut();
            if (firstTime)
            {
                if (invertedLut)
                    whiteBackground = true;
                firstTime = false;
            }
            if (!showDialog())
                return;

            int stackFlags = IJ.setupDialog(img, 0);
            if (stackFlags == BasePlugInFilter.DONE)
                return;

            long startMs = Environment.TickCount64;
            lut = img.createLut();

            if (stackFlags == BasePlugInFilter.DOES_STACKS && img.getStack().getSize() > 1)
            {
                ImageStack stackSource = img.getStack();
                ImageProcessor ip = stackSource.getProcessor(1);
                ImageProcessor plot = makeSurfacePlot(ip);
                ImageStack stack = new ImageStack(plot.getWidth(), plot.getHeight());
                stack.setColorModel(plot.getColorModel());
                for (int i = 1; i <= stackSource.getSize(); i++)
                    stack.addSlice(null, plot.duplicate().getPixels());
                stack.setPixels(plot.getPixels(), 1);
                ImagePlus plots = new ImagePlus("Surface Plot", stack);
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                    plots.Show();
                else
                    WindowManager.setTempCurrentImage(plots);

                for (int i = 2; i <= stackSource.getSize(); i++)
                {
                    IJ.ShowStatus("Drawing slice " + i + "... (" + (100 * (i - 1) / stackSource.getSize()) + "% done)");
                    ip = stackSource.getProcessor(i);
                    plot = makeSurfacePlot(ip);
                    ImageWindow win = plots.getWindow();
                    if (win != null && win.isClosed()) break;
                    stack.setPixels(plot.getPixels(), i);
                    plots.setSlice(i);
                }
            }
            else
            {
                ImageProcessor plot = makeSurfacePlot(img.getProcessor());
                ImagePlus outImp = new ImagePlus("Surface Plot", plot);
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                    outImp.Show();
                else
                    WindowManager.setTempCurrentImage(outImp);
            }

            long difference = Environment.TickCount64 - startMs;
            IJ.register(typeof(SurfacePlotter));
            IJ.ShowStatus("Done in " + difference + " msec.");
        }

        private bool showDialog()
        {
            GenericDialog gd = new GenericDialog("Surface Plotter");
            gd.addNumericField("Polygon Multiplier (10-200%):", polygonMultiplier, 0);
            gd.addCheckbox("Draw_Wireframe", showWireframe);
            gd.addCheckbox("Shade", showGrayscale);
            gd.addCheckbox("Draw_Axis", showAxis);
            gd.addCheckbox("Source Background is Lighter", whiteBackground);
            gd.addCheckbox("Fill Plot Background with Black", blackFill);
            gd.addCheckbox("One Polygon Per Line", oneToOne);
            gd.addCheckbox("Smooth", smooth);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            polygonMultiplier = (int)gd.getNextNumber();
            showWireframe = gd.getNextBoolean();
            showGrayscale = gd.getNextBoolean();
            showAxis = gd.getNextBoolean();
            whiteBackground = gd.getNextBoolean();
            blackFill = gd.getNextBoolean();
            oneToOne = gd.getNextBoolean();
            smooth = gd.getNextBoolean();
            if (showWireframe && !showGrayscale)
                blackFill = false;
            if (polygonMultiplier > 400) polygonMultiplier = 400;
            if (polygonMultiplier < 10) polygonMultiplier = 10;
            return true;
        }

        public ImageProcessor makeSurfacePlot(ImagePlus sourceImp, ImageProcessor ip)
        {
            img = sourceImp;
            invertedLut = sourceImp.getProcessor().isInvertedLut();
            lut = sourceImp.createLut();
            return makeSurfacePlot(ip);
        }

        public ImageProcessor makeSurfacePlot(ImageProcessor ip)
        {
            ip = ip.duplicate();
            Rectangle roi = img.getProcessor().getRoi();
            ip.setRoi(roi);
            if (!(ip is ByteProcessor))
            {
                ip.setMinAndMax(img.getProcessor().getMin(), img.getProcessor().getMax());
                ip = ip.convertToByte(true);
                ip.setRoi(roi);
            }
            double angle = (angleInDegrees / 360.0) * 2.0 * Math.PI;
            int polygons = (int)(plotWidth * (polygonMultiplier / 100.0) / 4.0);
            if (oneToOne)
                polygons = roi.Height;
            if (polygons < 1)
                polygons = 1;
            double xinc = 0.8 * plotWidth * Math.Sin(angle) / polygons;
            double yinc = 0.8 * plotWidth * Math.Cos(angle) / polygons;
            IJ.showProgress(0.01);
            ip.setInterpolate(!oneToOne);
            ip = ip.resize(plotWidth, polygons);
            int width = ip.getWidth();
            int height = ip.getHeight();

            if (invertedLut) ip.invert();
            if (whiteBackground) ip.invert();
            if (smooth) ip.smooth();

            double xstart = 10.0;
            if (xinc < 0.0)
                xstart += Math.Abs(xinc) * polygons;
            ByteProcessor ipProfile = new ByteProcessor(width, (int)(256 + width * yinc2));
            ipProfile.setValue(255);
            ipProfile.fill();
            double ystart = yinc2 * width;
            int ybase = (int)(ystart + 0.5);
            int windowWidth = (int)(plotWidth + polygons * Math.Abs(xinc) + 20.0);
            int windowHeight = (int)(ipProfile.getHeight() + polygons * yinc + 10.0);

            if (showAxis)
            {
                xstart += 50 + 20;
                ystart += 10;
                windowWidth += 60 + 20;
                windowHeight += 20;
                p1x = xstart;
                p1y = ystart + 255;
                p2x = xstart + xinc * height;
                p2y = p1y + yinc * height;
                p3x = p2x + width - 1;
                p3y = p2y - yinc2 * width;
            }

            if (showGrayscale)
            {
                int[] column = new int[255];
                for (int row = 0; row < 255; row++)
                    column[row] = whiteBackground ? row : (255 - row);
                int baseOffset = ipProfile.getHeight() - 255;
                for (int col = 0; col < width; col++)
                    ipProfile.putColumn(col, baseOffset - (int)(yinc2 * col + 0.5), column, 255);
            }
            else
            {
                ipProfile.setValue(254);
                ipProfile.fill();
            }

            ipProfile.snapshot();

            ImageProcessor ip2 = new ByteProcessor(windowWidth, windowHeight);
            if (showGrayscale)
            {
                ip2.setColorModel(ip.getColorModel());
                if (invertedLut)
                    ip2.invertLut();
                fixLut(ip2);
            }
            ip2.setValue(blackFill ? 0 : 255);
            ip2.fill();

            for (int row = 0; row < height; row++)
            {
                double[] profile = ip.getLine(0, row, width - 1, row);
                clearAboveProfile(ipProfile, profile, width, yinc2);
                int ixstart = (int)(xstart + 0.5);
                int iystart = (int)(ystart + 0.5);

                ip2.copyBits(ipProfile, ixstart, iystart - ybase, Blitter.COPY_TRANSPARENT);
                ipProfile.reset();

                if (showWireframe)
                {
                    ip2.setValue(0);
                    double ydelta = 0.0;
                    ip2.moveTo(ixstart, (int)(ystart + 255.5 - profile[0]));
                    for (int i = 1; i < width; i++)
                    {
                        ydelta += yinc2;
                        ip2.lineTo(ixstart + i, (int)(ystart + 255.5 - (profile[i] + ydelta)));
                    }
                    ip2.drawLine(ixstart, iystart + 255, ixstart + width - 1, (int)(ystart + 255.5 - ydelta));
                    ip2.drawLine(ixstart, iystart + 255 - (int)(profile[0] + 0.5), ixstart, iystart + 255);
                    ip2.drawLine(ixstart + width - 1, (int)(ystart + 255.5 - ydelta), ixstart + width - 1, (int)(ystart + 255.5 - (profile[width - 1] + ydelta)));
                }

                xstart += xinc;
                ystart += yinc;
                if ((row % 10) == 0) IJ.showProgress((double)row / height);
            }

            IJ.showProgress(1.0);

            if (invertedLut)
            {
                ip.invert();
                ip.invertLut();
            }
            if (whiteBackground)
                ip.invert();

            if (showAxis)
            {
                if (!lut.isGrayscale() && showGrayscale)
                    ip2 = ip2.convertToRGB();
                drawAndLabelAxis(ip, ip2, roi);
            }

            if (img.getStackSize() == 1)
                ip2 = trimPlot(ip2, ybase);

            return ip2;
        }

        private void drawAndLabelAxis(ImageProcessor ip, ImageProcessor ip2, Rectangle roi)
        {
            ip2.setFont(new Font("SansSerif", fontSize, FontStyle.Regular));
            ip2.setColor(blackFill ? Color.White : Color.Black);
            ip2.setAntialiasedText(true);
            Calibration cal = img.getCalibration();

            string s = cal.getValueUnit();
            if (s.Equals("Gray Value"))
                s = "";
            drawAxis(ip2, (int)p1x, (int)p1y - 255, (int)p1x, (int)p1y, s, 10, -1, 0, 1);

            double min, max;
            if (img.getBitDepth() == 8)
            {
                min = 0;
                max = 255;
            }
            else
            {
                min = img.getProcessor().getMin();
                max = img.getProcessor().getMax();
            }
            if (cal.calibrated())
            {
                min = cal.getCValue((int)min);
                max = cal.getCValue((int)max);
            }
            ip2.setAntialiasedText(true);
            s = (Math.Round(max * 10.0) / 10.0).ToString();
            int w = (int)Math.Ceiling(ip.getFontMetrics().StringWidth(s));
            int h = ip.getFontMetrics().getHeight();
            ip2.drawString(s, (int)p1x - 18 - w, (int)p1y - 255 + h / 2);
            s = (Math.Round(min * 10.0) / 10.0).ToString();
            w = (int)Math.Ceiling(ip.getFontMetrics().StringWidth(s));
            ip2.drawString(s, (int)p1x - 18 - w, (int)p1y + h / 2);

            bool unitsMatch = cal.getXUnit().Equals(cal.getYUnit());
            string xunits = unitsMatch ? cal.getUnits() : cal.getYUnit();
            s = (Math.Round(roi.Height * cal.pixelHeight * 10.0) / 10.0) + " " + xunits;
            drawAxis(ip2, (int)p1x, (int)p1y, (int)p2x, (int)p2y, s, 10, -1, 1, 1);

            string yunits = unitsMatch ? cal.getUnits() : cal.getXUnit();
            s = (Math.Round(roi.Width * cal.pixelWidth * 10.0) / 10.0) + " " + yunits;
            drawAxis(ip2, (int)p2x, (int)p2y, (int)p3x, (int)p3y, s, 10, 1, -1, 1);
        }

        private void drawAxis(ImageProcessor ip, int x1, int y1, int x2, int y2, string label, int offset, int offsetXDirection, int offsetYDirection, int labelSide)
        {
            ip.setColor(blackFill ? Color.White : Color.Black);

            double m;
            if (x2 == x1)
                m = y2 >= y1 ? -1e9 : 1e9;
            else
                m = -(double)(y2 - y1) / (double)(x2 - x1);

            if (m == 0)
                m = 0.0001;
            double mTangent = -1.0 / m;
            double theta = Math.Atan(mTangent);

            int dy = -offsetXDirection * (int)(7 * Math.Sin(theta));
            int dx = -offsetXDirection * (int)(7 * Math.Cos(theta));

            x1 += offsetXDirection * (int)(offset * Math.Cos(theta));
            x2 += offsetXDirection * (int)(offset * Math.Cos(theta));

            y1 += offsetYDirection * (int)(offset * Math.Sin(theta));
            y2 += offsetYDirection * (int)(offset * Math.Sin(theta));

            ip.drawLine(x1, y1, x2, y2);
            ip.drawLine(x1, y1, x1 + dx, y1 - dy);
            ip.drawLine(x2, y2, x2 + dx, y2 - dy);
            ImageProcessor ipText = drawString(ip, label, (int)(Math.Atan(m) / 2.0 / Math.PI * 360.0));
            if (blackFill)
                ipText.invert();

            Blitter b = ip is ByteProcessor bp
                ? new ByteBlitter(bp)
                : new ColorBlitter((ColorProcessor)ip);
            Color c = blackFill ? Color.Black : Color.White;
            b.setTransparentColor(c);
            int xloc = (x1 + x2) / 2 - ipText.getWidth() / 2 + offsetXDirection * labelSide * (int)(15 * Math.Cos(theta));
            int yloc = (y1 + y2) / 2 - ipText.getHeight() / 2 + offsetYDirection * labelSide * (int)(15 * Math.Sin(theta));
            b.copyBits(ipText, xloc, yloc, Blitter.COPY_TRANSPARENT);
        }

        private static ImageProcessor drawString(ImageProcessor ip, string s, int a)
        {
            if (string.IsNullOrEmpty(s))
            {
                var empty = new ByteProcessor(1, 1);
                empty.setColor(Color.White);
                empty.fill();
                return empty;
            }
            int w = Math.Max(1, (int)Math.Ceiling(ip.getFontMetrics().StringWidth(s)));
            int h = Math.Max(1, ip.getFontMetrics().getHeight());

            double halfW = w / 2.0;
            double halfH = h / 2.0;
            double r = Math.Sqrt(halfW * halfW + halfH * halfH);
            if (r <= 0.0)
                r = 1.0;
            double aR = (a / 360.0) * 2.0 * Math.PI;
            double aBaseR = Math.Acos(Math.Clamp(halfW / r, -1.0, 1.0));

            int ipW = (int)Math.Abs(r * Math.Cos(aBaseR + aR));
            int ipH = (int)Math.Abs(r * Math.Sin(aBaseR + aR));

            if ((int)Math.Abs(r * Math.Cos(-aBaseR + aR)) > ipW)
                ipW = (int)Math.Abs(r * Math.Cos(-aBaseR + aR));
            if ((int)Math.Abs(r * Math.Sin(-aBaseR + aR)) > ipH)
                ipH = (int)Math.Abs(r * Math.Sin(-aBaseR + aR));

            ipW = Math.Max(1, ipW * 2);
            ipH = Math.Max(1, ipH * 2);

            int tW = Math.Max(w, ipW);
            ImageProcessor ipText = new ByteProcessor(tW, ipH);
            ipText.setFont(new Font("SansSerif", fontSize, FontStyle.Regular));
            ipText.setColor(Color.White);
            ipText.fill();
            ipText.setColor(Color.Black);
            ipText.setAntialiasedText(true);
            ipText.drawString(s, tW / 2 - w / 2, ipH / 2 + h / 2);
            ipText.setInterpolate(true);
            ipText.rotate(-a);
            ipText.setRoi(tW / 2 - ipW / 2, 0, ipW, ipH);
            ipText = ipText.crop();
            return ipText;
        }

        private static void clearAboveProfile(ImageProcessor ipProfile, double[] profile, int width, double yinc2)
        {
            byte[] pixels = (byte[])ipProfile.getPixels();
            double ydelta = 0.0;
            int height = ipProfile.getHeight();
            for (int x = 0; x < width; x++)
            {
                ydelta += yinc2;
                int top = height - (int)(profile[x] + ydelta);
                if (top > height) top = height;
                for (int y = 0, index = x; y < top; y++, index += width)
                    pixels[index] = 255;
            }
        }

        private static ImageProcessor trimPlot(ImageProcessor plot, int maxTrim)
        {
            int background = plot.getPixel(0, 0);
            int width = plot.getWidth();
            int height = plot.getHeight();
            int trim = maxTrim - 5;
            for (int y = 0; y < (maxTrim - 5); y++)
            {
                bool found = false;
                for (int x = 0; x < width; x++)
                {
                    if (plot.getPixel(x, y) != background)
                    {
                        trim = y - 5;
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }
            if (trim > 10 && trim < height)
            {
                plot.setRoi(0, trim, width, height - trim);
                plot = plot.crop();
            }
            return plot;
        }

        private void fixLut(ImageProcessor ip)
        {
            if (!lut.isGrayscale() && lut.getMapSize() == 256)
            {
                for (int y = 0; y < ip.getHeight(); y++)
                {
                    for (int x = 0; x < ip.getWidth(); x++)
                    {
                        if (ip.getPixelValue(x, y) == 0)
                            ip.putPixelValue(x, y, 1);
                        else if (ip.getPixelValue(x, y) == 255)
                            ip.putPixelValue(x, y, 254);
                    }
                }

                byte[] rLUT = lut.getReds();
                byte[] gLUT = lut.getGreens();
                byte[] bLUT = lut.getBlues();

                rLUT[0] = 0;
                gLUT[0] = 0;
                bLUT[0] = 0;
                rLUT[255] = 255;
                gLUT[255] = 255;
                bLUT[255] = 255;

                ip.setColorModel(new IndexColorModel(8, 256, rLUT, gLUT, bLUT));
            }
        }
    }
}
