using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin generates gel profile plots that can be analyzed using the wand tool. */
    public class GelAnalyzer : PlugIn
    {
        private const string OPTIONS = "gel.options";
        private const string VSCALE = "gel.vscale";
        private const string HSCALE = "gel.hscale";
        private const int OD = 1, PERCENT = 2, OUTLINE = 4, INVERT = 8;
        private static int saveID;
        private static int nLanes, saveNLanes;
        private static Rectangle firstRect;
        private const int MAX_LANES = 100;
        private static readonly int[] x = new int[MAX_LANES + 1];
        private static PlotsCanvas plotsCanvas;
        private static ImagePlus plotsImage;
        private static ImagePlus lanesImage;
        private static ImagePlus gel;
        public static int plotHeight;
        private static int options = (int)Prefs.get(OPTIONS, PERCENT + INVERT);
        private static bool uncalibratedOD = (options & OD) != 0;
        public static bool labelWithPercentages = (options & PERCENT) != 0;
        private static bool invertPeaks = (options & INVERT) != 0;
        private static double verticalScaleFactor = Prefs.get(VSCALE, 1.0);
        private static double horizontalScaleFactor = Prefs.get(HSCALE, 1.0);
        private static Overlay overlay;

        private ImagePlus imp;
        private double odMin = double.MaxValue, odMax = -double.MaxValue;
        private static bool isVertical;
        private static bool showLaneDialog = true;

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("options"))
            {
                showDialog();
                return;
            }

            if (arg.Equals("reset"))
            {
                nLanes = 0;
                saveNLanes = 0;
                saveID = 0;
                plotsCanvas?.reset();
                plotsCanvas = null;
                plotsImage = null;
                lanesImage = null;
                overlay = null;
                if (gel != null)
                {
                    gel.setOverlay(null);
                    gel.draw();
                }
                return;
            }

            imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.noImage();
                return;
            }

            if (arg.Equals("percent") && plotsCanvas != null)
            {
                plotsCanvas.displayPercentages();
                return;
            }

            if (arg.Equals("label") && plotsCanvas != null)
            {
                if (plotsCanvas.counter == 0)
                    show("There are no peak area measurements.");
                else
                    plotsCanvas.labelPeaks();
                return;
            }

            if (imp.getID() != saveID)
            {
                nLanes = 0;
                lanesImage = null;
                saveID = 0;
            }

            if (arg.Equals("replot"))
            {
                if (saveNLanes == 0)
                {
                    show("The data needed to re-plot the lanes is not available");
                    return;
                }
                nLanes = saveNLanes;
                plotLanes(gel, true);
                return;
            }

            if (arg.Equals("draw"))
            {
                outlineLanes();
                return;
            }

            Roi roi = imp.getRoi();
            if (roi == null || roi.getType() != Roi.RECTANGLE)
            {
                show("Rectangular selection required.");
                return;
            }
            Rectangle rect = roi.getBounds();
            if (nLanes == 0)
                IJ.register(typeof(GelAnalyzer));

            if (arg.Equals("first"))
            {
                selectFirstLane(rect);
                return;
            }

            if (nLanes == 0)
            {
                show("You must first use the \"Select First Lane\" command.");
                return;
            }
            if (arg.Equals("next"))
            {
                selectNextLane(rect);
                return;
            }

            if (arg.Equals("plot"))
            {
                if ((isVertical && rect.X != x[nLanes]) || (!isVertical && rect.Y != x[nLanes]))
                    selectNextLane(rect);
                plotLanes(gel, false);
            }
        }

        private static void showDialog()
        {
            GenericDialog gd = new GenericDialog("Gel Analyzer");
            gd.addNumericField("Vertical scale factor:", verticalScaleFactor, 1);
            gd.addNumericField("Horizontal scale factor:", horizontalScaleFactor, 1);
            gd.addCheckbox("Uncalibrated OD", uncalibratedOD);
            gd.addCheckbox("Label with percentages", labelWithPercentages);
            gd.addCheckbox("Invert peaks", invertPeaks);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            verticalScaleFactor = gd.getNextNumber();
            horizontalScaleFactor = gd.getNextNumber();
            uncalibratedOD = gd.getNextBoolean();
            labelWithPercentages = gd.getNextBoolean();
            invertPeaks = gd.getNextBoolean();
            options = 0;
            if (uncalibratedOD) options |= OD;
            if (labelWithPercentages) options |= PERCENT;
            if (invertPeaks) options |= INVERT;
            if (verticalScaleFactor == 0.0) verticalScaleFactor = 1.0;
            if (horizontalScaleFactor == 0.0) horizontalScaleFactor = 1.0;
            Prefs.set(OPTIONS, options);
            Prefs.set(VSCALE, verticalScaleFactor);
            Prefs.set(HSCALE, horizontalScaleFactor);
        }

        private void selectFirstLane(Rectangle rect)
        {
            if (rect.Width / Math.Max(1, rect.Height) >= 2 || IJ.altKeyDown())
            {
                if (showLaneDialog && IJ.GetInstance() != null && !IJ.isMacro())
                {
                    string msg = "Are the lanes really horizontal?\n \n" +
                        "ImageJ assumes the lanes are\n" +
                        "horizontal if the selection is more\n" +
                        "than twice as wide as it is tall. Note\n" +
                        "that the selection can only be moved\n" +
                        "vertically when the lanes are horizontal.";
                    GenericDialog gd = new GenericDialog("Gel Analyzer");
                    gd.addMessage(msg);
                    gd.setOKLabel("Yes");
                    gd.showDialog();
                    if (gd.wasCanceled()) return;
                    showLaneDialog = false;
                }
                isVertical = false;
            }
            else
            {
                isVertical = true;
            }

            IJ.ShowStatus("Lane 1 selected (" + (isVertical ? "vertical" : "horizontal") + " lanes)");
            firstRect = rect;
            nLanes = 1;
            saveNLanes = 0;
            x[1] = isVertical ? rect.X : rect.Y;
            gel = imp;
            saveID = imp.getID();
            overlay = null;
            updateRoiList(rect);
        }

        private void selectNextLane(Rectangle rect)
        {
            if (rect.Width != firstRect.Width || rect.Height != firstRect.Height)
            {
                show("Selections must all be the same size.");
                return;
            }
            if (nLanes < MAX_LANES)
                nLanes += 1;
            IJ.ShowStatus("Lane " + nLanes + " selected");
            x[nLanes] = isVertical ? rect.X : rect.Y;
            if (x[nLanes] == x[nLanes - 1])
            {
                nLanes--;
                return;
            }
            if (isVertical && rect.Y != firstRect.Y)
            {
                rect.Y = firstRect.Y;
                gel.setRoi(rect);
            }
            else if (!isVertical && rect.X != firstRect.X)
            {
                rect.X = firstRect.X;
                gel.setRoi(rect);
            }
            updateRoiList(rect);
        }

        private static void updateRoiList(Rectangle rect)
        {
            if (gel == null)
                return;
            if (overlay == null)
            {
                overlay = new Overlay();
                overlay.drawLabels(true);
                overlay.setLabelColor(Color.White);
                overlay.drawBackgrounds(true);
            }
            overlay.add(new Roi(rect.X, rect.Y, rect.Width, rect.Height));
            gel.setOverlay(overlay);
        }

        private void plotLanes(ImagePlus imp, bool replot)
        {
            if (imp == null)
                return;
            const int topMargin = 16;
            const int bottomMargin = 2;
            double min = double.MaxValue;
            double max = -double.MaxValue;
            double[][] profiles = new double[MAX_LANES + 1][];
            IJ.ShowStatus("Plotting " + nLanes + " lanes");

            ImageProcessor ipRotated = imp.getProcessor();
            if (isVertical)
                ipRotated = ipRotated.rotateLeft();
            ImagePlus imp2 = new ImagePlus("", ipRotated);
            imp2.setCalibration(imp.getCalibration());
            if (uncalibratedOD && (imp2.getType() == ImagePlus.GRAY16 || imp2.getType() == ImagePlus.GRAY32))
                new Process.ImageConverter(imp2).convertToGray8();
            if (invertPeaks)
            {
                ImageProcessor ip2 = imp2.getProcessor().duplicate();
                ip2.invert();
                imp2.setProcessor(null, ip2);
            }

            for (int i = 1; i <= nLanes; i++)
            {
                if (isVertical)
                {
                    imp2.setRoi(firstRect.Y,
                        ipRotated.getHeight() - x[i] - firstRect.Width,
                        firstRect.Height, firstRect.Width);
                }
                else
                {
                    imp2.setRoi(firstRect.X, x[i], firstRect.Width, firstRect.Height);
                }
                ProfilePlot pp = new ProfilePlot(imp2);
                profiles[i] = pp.getProfile();
                if (pp.getMin() < min) min = pp.getMin();
                if (pp.getMax() > max) max = pp.getMax();
                if (uncalibratedOD)
                    profiles[i] = od(profiles[i]);
            }
            if (uncalibratedOD)
            {
                min = odMin;
                max = odMax;
            }

            int plotWidth = isVertical ? firstRect.Height : firstRect.Width;
            if (plotWidth < 650) plotWidth = 650;
            int maxAllowed = 4 * (isVertical ? firstRect.Height : firstRect.Width);
            if (plotWidth > maxAllowed) plotWidth = maxAllowed;
            if (plotWidth < 16) plotWidth = 16;

            if (verticalScaleFactor == 0.0) verticalScaleFactor = 1.0;
            if (horizontalScaleFactor == 0.0) horizontalScaleFactor = 1.0;
            Size screen = IJ.getScreenSize();
            if (screen.Width > 0 && plotWidth > screen.Width - screen.Width / 6)
                plotWidth = screen.Width - screen.Width / 6;
            plotWidth = Math.Max(16, (int)(plotWidth * horizontalScaleFactor));
            plotHeight = plotWidth / 2;
            if (plotHeight < 250) plotHeight = 250;
            plotHeight = Math.Max(16, (int)(plotHeight * verticalScaleFactor));

            ImageProcessor ip = new ByteProcessor(plotWidth, topMargin + nLanes * plotHeight + bottomMargin);
            ip.setColor(Color.White);
            ip.fill();
            ip.setColor(Color.Black);

            int h = ip.getHeight();
            ip.moveTo(0, 0);
            ip.lineTo(plotWidth - 1, 0);
            ip.lineTo(plotWidth - 1, h - 1);
            ip.lineTo(0, h - 1);
            ip.lineTo(0, 0);
            ip.moveTo(0, h - 2);
            ip.lineTo(plotWidth - 1, h - 2);

            string s = imp.getTitle() + "; ";
            Calibration cal = imp.getCalibration();
            if (cal.calibrated())
                s += cal.getValueUnit();
            else if (uncalibratedOD)
                s += "Uncalibrated OD";
            else
                s += "Uncalibrated";
            ip.moveTo(5, topMargin);
            ip.drawString(s);

            double xScale = (double)plotWidth / profiles[1].Length;
            double yScale = (max - min) == 0.0 ? 1.0 : plotHeight / (max - min);
            for (int i = 1; i <= nLanes; i++)
            {
                double[] profile = profiles[i];
                int top = (i - 1) * plotHeight + topMargin;
                int baseline = top + plotHeight;
                ip.moveTo(0, baseline);
                ip.lineTo((int)(profile.Length * xScale), baseline);
                ip.moveTo(0, baseline - (int)((profile[0] - min) * yScale));
                for (int j = 1; j < profile.Length; j++)
                    ip.lineTo((int)(j * xScale + 0.5), baseline - (int)((profile[j] - min) * yScale + 0.5));
            }
            Line.setWidth(1);

            ImagePlus plots = new ImagePlus("Plots of " + imp.getShortTitle(), ip);
            plots.changes = true;
            ip.setThreshold(0, 0, ImageProcessor.NO_LUT_UPDATE);
            if (cal.calibrated())
            {
                double pixelsAveraged = isVertical ? firstRect.Width : firstRect.Height;
                double scale = Math.Sqrt((xScale * yScale) / Math.Max(1.0, pixelsAveraged));
                Calibration plotsCal = plots.getCalibration();
                plotsCal.setUnit("unit");
                plotsCal.pixelWidth = 1.0 / scale;
                plotsCal.pixelHeight = 1.0 / scale;
            }

            plotsCanvas = new PlotsCanvas(plots);
            plotsImage = plots;
            if (IJ.GetInstance() != null)
            {
                ImageWindow win = new ImageWindow(plots, plotsCanvas);
                IJ.ShowStatus("");
                if (plotsCanvas.getMagnification() != 1.0)
                {
                    while (plotsCanvas.getMagnification() < 1.0)
                        plotsCanvas.zoomIn(0, 0);
                }
                plots.repaintWindow();
            }
            else
            {
                WindowManager.setTempCurrentImage(plots);
            }

            saveNLanes = nLanes;
            nLanes = 0;
            saveID = 0;
            lanesImage = null;
            ToolBar toolbar = ToolBar.getInstance();
            if (toolbar != null)
            {
                ToolBar.setForegroundColor(Color.Black);
                toolbar.setTool(ToolBar.LINE);
            }
        }

        private double[] od(double[] profile)
        {
            for (int i = 0; i < profile.Length; i++)
            {
                double denom = 255.0 - profile[i];
                double v = denom <= 0.0 ? 0.434294481 * Math.Log(255.0) : 0.434294481 * Math.Log(255.0 / denom);
                if (v < odMin) odMin = v;
                if (v > odMax) odMax = v;
                profile[i] = v;
            }
            return profile;
        }

        private static void outlineLanes()
        {
            if (gel == null || overlay == null)
            {
                show("Data needed to outline lanes is no longer available.");
                return;
            }
            ImageCanvas gelCanvas = gel.getCanvas();
            int lineWidth = gelCanvas != null ? (int)(1.0 / gelCanvas.getMagnification()) : 1;
            if (lineWidth < 1) lineWidth = 1;
            Font font = new Font("Helvetica", 12 * lineWidth, FontStyle.Regular);
            ImageProcessor ip = gel.getProcessor();
            ImageProcessor ipLanes = ip.duplicate();
            if (!(ipLanes is ByteProcessor))
                ipLanes = ipLanes.convertToByte(true);
            ipLanes.setFont(font);
            ipLanes.setLineWidth(lineWidth);
            setCustomLut(ipLanes);

            ImagePlus lanes = new ImagePlus("Lanes of " + gel.getShortTitle(), ipLanes);
            lanes.changes = true;
            lanes.setRoi(gel.getRoi());
            gel.deleteRoi();
            for (int i = 0; i < overlay.size(); i++)
            {
                Roi r0 = overlay.get(i);
                Rectangle r = r0.getBounds();
                ipLanes.drawRect(r.X, r.Y, r.Width, r.Height);
                string s = (i + 1).ToString();
                if (isVertical)
                {
                    int yloc = r.Y;
                    if (yloc < lineWidth * 12) yloc += lineWidth * 14;
                    ipLanes.drawString(s, r.X + r.Width / 2 - ipLanes.getStringWidth(s) / 2, yloc);
                }
                else
                {
                    int xloc = r.X - ipLanes.getStringWidth(s) - 2;
                    if (xloc < lineWidth * 10) xloc = r.X + 2;
                    ipLanes.drawString(s, xloc, r.Y + r.Height / 2 + 6);
                }
            }
            lanes.deleteRoi();
            lanesImage = lanes;
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                lanes.Show();
            else
                WindowManager.setTempCurrentImage(lanes);
        }

        private static void setCustomLut(ImageProcessor ip)
        {
            IndexColorModel cm = (IndexColorModel)ip.getColorModel();
            byte[] reds = new byte[256];
            byte[] greens = new byte[256];
            byte[] blues = new byte[256];
            cm.getReds(reds);
            cm.getGreens(greens);
            cm.getBlues(blues);
            reds[1] = 255;
            greens[1] = 0;
            blues[1] = 0;
            ip.setColorModel(new IndexColorModel(8, 256, reds, greens, blues));
            byte[] pixels = (byte[])ip.getPixels();
            for (int i = 0; i < pixels.Length; i++)
                if ((pixels[i] & 255) == 1)
                    pixels[i] = 0;
            ip.setColor(1);
        }

        private static void show(string msg)
        {
            IJ.showMessage("Gel Analyzer", msg);
        }

        public static ImagePlus getGelImage() => gel;
        public static ImagePlus getPlotsImage() => plotsImage;
        public static ImagePlus getLanesImage() => lanesImage;
        public static PlotsCanvas getPlotsCanvas() => plotsCanvas;
    }

    public class PlotsCanvas : ImageCanvas
    {
        public const int MAX_PEAKS = 200;
        internal readonly double[] measured = new double[MAX_PEAKS];
        internal readonly Rectangle[] rect = new Rectangle[MAX_PEAKS];
        internal int counter;
        private ResultsTable rt;

        public PlotsCanvas(ImagePlus imp)
            : base(imp)
        {
            MouseDown += onMouseDown;
            MouseUp += onMouseUp;
        }

        public void recordPeak(Rectangle bounds, double area)
        {
            if (counter < MAX_PEAKS)
            {
                rect[counter] = bounds;
                measured[counter] = area;
                counter++;
            }
        }

        private void onMouseDown(object sender, MouseEventArgs e)
        {
            Roi roi = imp.getRoi();
            if (roi == null)
                return;
            if (roi.getType() == Roi.LINE)
                Roi.setColor(Color.Blue);
            else
                Roi.setColor(Color.Yellow);
            if (ToolBar.getToolId() != ToolBar.WAND || IJ.spaceBarDown())
                return;
            if (IJ.shiftKeyDown())
            {
                IJ.showMessage("Gel Analyzer", "Unable to measure area because shift key is down.");
                imp.deleteRoi();
                counter = 0;
                return;
            }
            ImageStatistics stats = imp.getStatistics();
            if (counter == 0)
            {
                rt = ResultsTable.getResultsTable();
                rt.reset();
            }
            double perimeter = roi.getLength();
            double area = stats.pixelCount + perimeter / 2.0;
            Calibration cal = imp.getCalibration();
            area = area * cal.pixelWidth * cal.pixelHeight;
            recordPeak(roi.getBounds(), area);
            if (rt == null)
                rt = ResultsTable.getResultsTable();
            rt.incrementCounter();
            rt.addValue("Area", area);
            rt.show("Results");
        }

        private void onMouseUp(object sender, MouseEventArgs e)
        {
            Roi roi = imp.getRoi();
            if (roi != null && roi.getType() == Roi.LINE)
            {
                Undo.setup(Undo.FILTER, imp);
                imp.getProcessor().snapshot();
                roi.drawPixels();
                imp.updateAndDraw();
                imp.deleteRoi();
            }
        }

        public void reset()
        {
            counter = 0;
        }

        public void labelPeaks()
        {
            imp.deleteRoi();
            double total = 0.0;
            for (int i = 0; i < counter; i++)
                total += measured[i];
            ImageProcessor ip = imp.getProcessor();
            ip.setFont(new Font("SansSerif", 9f, FontStyle.Regular));
            for (int i = 0; i < counter; i++)
            {
                Rectangle r = rect[i];
                string s = GelAnalyzer.labelWithPercentages && total > 0
                    ? IJ.d2s((measured[i] / total) * 100.0, 2)
                    : IJ.d2s(measured[i], 0);
                int swidth = ip.getStringWidth(s);
                int px = r.X + r.Width / 2 - swidth / 2;
                int py = r.Y + r.Height * 3 / 4 + 9;
                int[] data = new int[swidth];
                if (swidth > 0 && px >= 0 && px + swidth <= ip.getWidth() && py >= 0 && py < ip.getHeight())
                    ip.getRow(px, py, data, swidth);
                bool fits = swidth > 0;
                for (int j = 0; j < swidth; j++)
                {
                    if (data[j] != 255)
                    {
                        fits = false;
                        break;
                    }
                }
                fits = fits && measured[i] > 500;
                if (r.Height >= (GelAnalyzer.plotHeight - 11))
                    fits = true;
                if (!fits)
                    py = r.Y - 2;
                ip.drawString(s, px, py);
            }
            imp.updateAndDraw();
            displayPercentages();
            reset();
        }

        public void displayPercentages()
        {
            ResultsTable table = ResultsTable.getResultsTable();
            table.reset();
            double total = 0.0;
            for (int i = 0; i < counter; i++)
                total += measured[i];
            for (int i = 0; i < counter; i++)
            {
                double percent = total > 0 ? (measured[i] / total) * 100.0 : 0.0;
                table.incrementCounter();
                table.addValue("Area", measured[i]);
                table.addValue("Percent", percent);
            }
            table.show("Results");
        }
    }
}
