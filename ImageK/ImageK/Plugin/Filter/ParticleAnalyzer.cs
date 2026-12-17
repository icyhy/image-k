using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Text;
using ImageK.Util;

namespace ImageK.Plugin.Filter
{
    /** Implements ImageJ's Analyze Particles command. */
    public class ParticleAnalyzer : BasePlugInFilter
    {
        public const int SHOW_RESULTS = 1;
        public const int SHOW_SUMMARY = 2;
        public const int SHOW_OUTLINES = 4;
        public const int EXCLUDE_EDGE_PARTICLES = 8;
        public const int SHOW_ROI_MASKS = 16;
        public const int SHOW_PROGRESS = 32;
        public const int CLEAR_WORKSHEET = 64;
        public const int RECORD_STARTS = 128;
        public const int DISPLAY_SUMMARY = 256;
        public const int SHOW_NONE = 512;
        public const int INCLUDE_HOLES = 1024;
        public const int ADD_TO_MANAGER = 2048;
        public const int SHOW_MASKS = 4096;
        public const int FOUR_CONNECTED = 8192;
        public const int IN_SITU_SHOW = 16384;
        public const int SHOW_OVERLAY_OUTLINES = 32768;
        public const int SHOW_OVERLAY_MASKS = 65536;
        public const int COMPOSITE_ROIS = 131072;
        public const int OVERLAY = 262144;

        private const string OPTIONS_KEY = "ap.options";
        private const int BYTE = 0, SHORT = 1, FLOAT = 2, RGB = 3;
        private const double DEFAULT_MIN_SIZE = 0.0;
        private const double DEFAULT_MAX_SIZE = double.PositiveInfinity;

        private static double staticMinSize = 0.0;
        private static double staticMaxSize = DEFAULT_MAX_SIZE;
        private static bool pixelUnits;
        private static int staticOptions = Prefs.getInt(OPTIONS_KEY, CLEAR_WORKSHEET);
        private static readonly string[] showStrings = { "Nothing", "Outlines", "Bare Outlines", "Ellipses", "Masks", "Count Masks", "Overlay", "Overlay Masks" };
        private static readonly string[] showStrings2 = { "Nothing", "Overlay", "Overlay Masks", "Outlines", "Bare Outlines", "Ellipses", "Masks", "Count Masks" };
        private static readonly int[] showStringOrder = { 0, 6, 7, 1, 2, 3, 4, 5 };
        private static double staticMinCircularity = 0.0, staticMaxCircularity = 1.0;

        protected const int NOTHING = 0, OUTLINES = 1, BARE_OUTLINES = 2, ELLIPSES = 3, MASKS = 4, ROI_MASKS = 5,
            OVERLAY_OUTLINES = 6, OVERLAY_MASKS = 7;
        protected static int staticShowChoice;
        protected ImagePlus imp;
        protected ResultsTable rt;
        protected Analyzer analyzer;
        protected int slice;
        protected bool processStack;
        protected bool showResultsFlag, excludeEdgeParticles, showSizeDistribution,
            resetCounter, showProgress, recordStarts, displaySummary, floodFill,
            addToManager, inSituShow, compositeRois, showOverlay;

        private bool showResultsTable = true;
        private bool showSummaryTable = true;
        private double level1, level2;
        private double minSize, maxSize;
        private double minCircularity, maxCircularity;
        private int showChoice;
        private int options;
        private int measurements;
        private Calibration calibration;
        private string arg;
        private double fillColor;
        private ImageProcessor drawIP;
        private int width, height;
        private bool canceled;
        private ImageStack outlines;
        private IndexColorModel customLut;
        private int particleCount;
        private int maxParticleCount = 0;
        private int totalCount;
        private ResultsTable summaryTable;
        private Wand wand;
        private int imageType, imageType2;
        private bool roiNeedsImage;
        private int minX, maxX, minY, maxY;
        private ImagePlus redirectImp;
        private ImageProcessor redirectIP;
        private PolygonFiller pf;
        private Roi saveRoi;
        private int saveSlice;
        private int beginningCount;
        private System.Drawing.Rectangle r;
        private bool hasR;
        private ImageProcessor mask;
        private double totalArea;
        private FloodFiller ff;
        private Roi exclusionRoi;
        private RoiManager roiManager;
        private static RoiManager staticRoiManager;
        private static ResultsTable staticResultsTable, staticSummaryTable;
        private ImagePlus outputImage;
        private bool hideOutputImage;
        private int roiType;
        private int wandMode = Wand.LEGACY_MODE;
        private Overlay overlay;
        private bool blackBackground;
        private const int defaultFontSize = 9;
        private static int nextFontSize = defaultFontSize;
        private static readonly Color defaultFontColor = Color.Red;
        private static Color nextFontColor = defaultFontColor;
        private static int nextLineWidth = 1;
        private readonly int fontSize = nextFontSize;
        private readonly Color fontColor = nextFontColor;
        private readonly int lineWidth = nextLineWidth;
        private bool noThreshold;
        private readonly bool calledByPlugin;
        private bool hyperstack;
        private static LUT glasbeyLut;

        public ParticleAnalyzer(int options, int measurements, ResultsTable rt, double minSize, double maxSize, double minCirc, double maxCirc)
        {
            this.options = options;
            this.measurements = measurements;
            this.rt = rt ?? new ResultsTable();
            this.minSize = minSize;
            this.maxSize = maxSize;
            minCircularity = minCirc;
            maxCircularity = maxCirc;
            slice = 1;
            if ((options & SHOW_ROI_MASKS) != 0)
                showChoice = ROI_MASKS;
            if ((options & SHOW_OVERLAY_OUTLINES) != 0)
                showChoice = OVERLAY_OUTLINES;
            if ((options & SHOW_OVERLAY_MASKS) != 0)
                showChoice = OVERLAY_MASKS;
            if ((options & SHOW_OUTLINES) != 0)
                showChoice = OUTLINES;
            if ((options & SHOW_MASKS) != 0)
                showChoice = MASKS;
            if ((options & SHOW_NONE) != 0)
                showChoice = NOTHING;
            if ((options & FOUR_CONNECTED) != 0)
            {
                wandMode = Wand.FOUR_CONNECTED;
                this.options |= INCLUDE_HOLES;
            }
            nextFontSize = defaultFontSize;
            nextFontColor = defaultFontColor;
            nextLineWidth = 1;
            calledByPlugin = true;
        }

        public ParticleAnalyzer(int options, int measurements, ResultsTable rt, double minSize, double maxSize)
            : this(options, measurements, rt, minSize, maxSize, 0.0, 1.0)
        {
        }

        public ParticleAnalyzer()
        {
            slice = 1;
        }

        public override int setup(string arg, ImagePlus imp)
        {
            this.arg = arg;
            this.imp = imp;
            if (imp == null)
            {
                IJ.noImage();
                return DONE;
            }
            if (imp.getBitDepth() == 24 && !isThresholdedRGB(imp))
            {
                IJ.error("Particle Analyzer",
                    "RGB images must be thresholded using\nImage>Adjust>Color Threshold.");
                return DONE;
            }
            if (!showDialog())
                return DONE;
            int baseFlags = DOES_ALL + NO_CHANGES + NO_UNDO;
            int flags = IJ.setupDialog(imp, baseFlags);
            processStack = (flags & DOES_STACKS) != 0;
            slice = 0;
            saveRoi = imp.getRoi();
            saveSlice = imp.getCurrentSlice();
            if (saveRoi != null && saveRoi.isArea())
                exclusionRoi = saveRoi;
            imp.startTiming();
            nextFontSize = defaultFontSize;
            nextFontColor = defaultFontColor;
            nextLineWidth = 1;
            return flags;
        }

        public override void run(ImageProcessor ip)
        {
            if (canceled)
                return;
            slice++;
            if (imp.getStackSize() > 1 && processStack)
                imp.setSlice(slice);
            if (imp.getType() == ImagePlus.COLOR_RGB)
            {
                ip = (ImageProcessor)imp.getProperty("Mask");
                ip.setThreshold(255, 255, ImageProcessor.NO_LUT_UPDATE);
                ip.setRoi(imp.getRoi());
            }
            if (!analyze(imp, ip))
                canceled = true;
            if (slice == imp.getStackSize())
            {
                imp.updateAndDraw();
                if (saveRoi != null) imp.setRoi(saveRoi);
                if (processStack) imp.setSlice(saveSlice);
            }
        }

        public bool showDialog()
        {
            Calibration cal = imp != null ? imp.getCalibration() : new Calibration();
            double unitSquared = cal.pixelWidth * cal.pixelHeight;
            if (pixelUnits)
                unitSquared = 1.0;
            string mOptions = Macro.GetOptions();
            if (mOptions != null)
            {
                bool oldMacro = updateMacroOptions();
                if (oldMacro) unitSquared = 1.0;
                if (mOptions.Contains("in_situ"))
                    inSituShow = true;
                if (mOptions.Contains("record"))
                    recordStarts = true;
                if (mOptions.Contains("four"))
                    wandMode = Wand.FOUR_CONNECTED;
                staticMinSize = 0.0;
                staticMaxSize = DEFAULT_MAX_SIZE;
                staticMinCircularity = 0.0;
                staticMaxCircularity = 1.0;
                staticShowChoice = NOTHING;
            }
            GenericDialog gd = new GenericDialog("Analyze Particles");
            minSize = staticMinSize;
            maxSize = staticMaxSize;
            minCircularity = staticMinCircularity;
            maxCircularity = staticMaxCircularity;
            showChoice = staticShowChoice;
            if (maxSize == 999999)
                maxSize = DEFAULT_MAX_SIZE;
            options = staticOptions;
            string unit = cal.getUnit();
            bool scaled = cal.scaled();
            string units = unit + "^2";
            int places = 0;
            double cmin = minSize * unitSquared;
            if ((int)cmin != cmin) places = 2;
            double cmax = maxSize * unitSquared;
            if ((int)cmax != cmax && !double.IsPositiveInfinity(cmax)) places = 2;
            string minStr = IJ.d2s(cmin, places);
            string maxStr = double.IsPositiveInfinity(cmax) ? "Infinity" : IJ.d2s(cmax, places);

            if (scaled)
                gd.setInsets(5, 0, 0);
            gd.addStringField("Size (" + units + "):", minStr + "-" + maxStr, 12);
            if (scaled)
            {
                gd.setInsets(0, 40, 5);
                gd.addCheckbox("Pixel units", pixelUnits);
            }
            gd.addStringField("Circularity:", IJ.d2s(minCircularity) + "-" + IJ.d2s(maxCircularity), 12);
            gd.addChoice("Show:", showStrings2, showStrings[showChoice]);
            string[] labels =
            {
                "Display results",
                "Exclude on edges",
                "Clear results",
                "Include holes",
                "Summarize",
                "Overlay",
                "Add to Manager",
                "Composite ROIs",
                "Record starts"
            };
            bool[] states =
            {
                (options & SHOW_RESULTS) != 0,
                (options & EXCLUDE_EDGE_PARTICLES) != 0,
                (options & CLEAR_WORKSHEET) != 0,
                (options & INCLUDE_HOLES) != 0,
                (options & DISPLAY_SUMMARY) != 0,
                (options & OVERLAY) != 0,
                (options & ADD_TO_MANAGER) != 0,
                (options & COMPOSITE_ROIS) != 0,
                (options & RECORD_STARTS) != 0
            };
            gd.addCheckboxGroup(5, 2, labels, states);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            string sizeStr = gd.getNextString() ?? "0-Infinity";
            if (scaled)
                pixelUnits = gd.getNextBoolean();
            unitSquared = pixelUnits ? 1.0 : cal.pixelWidth * cal.pixelHeight;

            string[] minAndMax = Tools.split(sizeStr, " -");
            double mins = minAndMax.Length >= 1 ? Tools.parseDouble(minAndMax[0]) : 0.0;
            double maxs = minAndMax.Length == 2
                ? (minAndMax[1].Equals("Infinity", StringComparison.OrdinalIgnoreCase) ? double.PositiveInfinity : Tools.parseDouble(minAndMax[1]))
                : double.NaN;
            minSize = double.IsNaN(mins) ? DEFAULT_MIN_SIZE : mins / unitSquared;
            maxSize = double.IsNaN(maxs) ? DEFAULT_MAX_SIZE : maxs / unitSquared;
            if (minSize < DEFAULT_MIN_SIZE) minSize = DEFAULT_MIN_SIZE;
            if (maxSize < minSize) maxSize = DEFAULT_MAX_SIZE;
            staticMinSize = minSize;
            staticMaxSize = maxSize;

            minAndMax = Tools.split(gd.getNextString() ?? "0.00-1.00", " -");
            double minc = minAndMax.Length >= 1 ? Tools.parseDouble(minAndMax[0]) : 0.0;
            double maxc = minAndMax.Length == 2 ? Tools.parseDouble(minAndMax[1]) : double.NaN;
            minCircularity = double.IsNaN(minc) ? 0.0 : minc;
            maxCircularity = double.IsNaN(maxc) ? 1.0 : maxc;
            if (minCircularity < 0.0) minCircularity = 0.0;
            if (minCircularity > maxCircularity && maxCircularity == 1.0) minCircularity = 0.0;
            if (minCircularity > maxCircularity) minCircularity = maxCircularity;
            if (maxCircularity < minCircularity) maxCircularity = minCircularity;
            if (minCircularity == 1.0 && maxCircularity == 1.0) minCircularity = 0.0;
            staticMinCircularity = minCircularity;
            staticMaxCircularity = maxCircularity;

            if (gd.invalidNumber())
            {
                IJ.error("Bins invalid.");
                canceled = true;
                return false;
            }
            int choiceIdx = Math.Max(0, Math.Min(showStringOrder.Length - 1, gd.getNextChoiceIndex()));
            showChoice = showStringOrder[choiceIdx];
            staticShowChoice = showChoice;
            if (gd.getNextBoolean()) options |= SHOW_RESULTS; else options &= ~SHOW_RESULTS;
            if (gd.getNextBoolean()) options |= EXCLUDE_EDGE_PARTICLES; else options &= ~EXCLUDE_EDGE_PARTICLES;
            if (gd.getNextBoolean()) options |= CLEAR_WORKSHEET; else options &= ~CLEAR_WORKSHEET;
            if (gd.getNextBoolean()) options |= INCLUDE_HOLES; else options &= ~INCLUDE_HOLES;
            if (gd.getNextBoolean()) options |= DISPLAY_SUMMARY; else options &= ~DISPLAY_SUMMARY;
            if (gd.getNextBoolean()) options |= OVERLAY; else options &= ~OVERLAY;
            if (gd.getNextBoolean()) options |= ADD_TO_MANAGER; else options &= ~ADD_TO_MANAGER;
            if (gd.getNextBoolean()) options |= COMPOSITE_ROIS; else options &= ~COMPOSITE_ROIS;
            if (gd.getNextBoolean()) options |= RECORD_STARTS; else options &= ~RECORD_STARTS;
            staticOptions = options;
            options |= SHOW_PROGRESS;
            if ((options & DISPLAY_SUMMARY) != 0)
                Analyzer.setMeasurements(Analyzer.getMeasurements() | Measurements.AREA);
            if (wandMode == Wand.FOUR_CONNECTED)
                options |= INCLUDE_HOLES;
            return true;
        }

        private static bool isThresholdedRGB(ImagePlus imp)
        {
            return imp.getProperty("Mask") is ImageProcessor m
                && m.getWidth() == imp.getWidth()
                && m.getHeight() == imp.getHeight();
        }

        private static bool updateMacroOptions()
        {
            string opts = Macro.GetOptions();
            if (opts == null)
                return false;
            opts = opts.Replace("show=[Overlay Outlines]", "show=Overlay");
            Macro.setOptions(opts);
            int index = opts.IndexOf("maximum=", StringComparison.Ordinal);
            if (index == -1)
                return false;
            index += 8;
            int len = opts.Length;
            while (index < len - 1 && opts[index] != ' ')
                index++;
            if (index == len - 1)
                return false;
            int min = (int)Tools.parseDouble(Macro.getValue(opts, "minimum", "1"));
            int max = (int)Tools.parseDouble(Macro.getValue(opts, "maximum", "999999"));
            opts = "size=" + min + "-" + max + opts.Substring(index);
            Macro.setOptions(opts);
            return true;
        }

        public bool analyze(ImagePlus imp)
        {
            return analyze(imp, imp.getProcessor());
        }

        public bool analyze(ImagePlus imp, ImageProcessor ip)
        {
            if (this.imp == null) this.imp = imp;
            showResultsFlag = (options & SHOW_RESULTS) != 0;
            excludeEdgeParticles = (options & EXCLUDE_EDGE_PARTICLES) != 0;
            resetCounter = (options & CLEAR_WORKSHEET) != 0;
            showProgress = (options & SHOW_PROGRESS) != 0;
            floodFill = (options & INCLUDE_HOLES) == 0;
            if ((options & RECORD_STARTS) != 0)
                recordStarts = true;
            showOverlay = (options & OVERLAY) != 0;
            addToManager = (options & ADD_TO_MANAGER) != 0;
            if (staticRoiManager != null)
            {
                addToManager = true;
                roiManager = staticRoiManager;
                staticRoiManager = null;
            }
            hyperstack = imp.isHyperStack();
            if (staticResultsTable != null)
            {
                rt = staticResultsTable;
                staticResultsTable = null;
                showResultsTable = false;
            }
            if (staticSummaryTable != null)
            {
                summaryTable = staticSummaryTable;
                staticSummaryTable = null;
                showSummaryTable = false;
            }
            displaySummary = (options & DISPLAY_SUMMARY) != 0 || (options & SHOW_SUMMARY) != 0;
            compositeRois = (options & COMPOSITE_ROIS) != 0;
            outputImage = null;
            ip.snapshot();
            if (Analyzer.isRedirectImage())
            {
                redirectImp = Analyzer.getRedirectImage(imp);
                if (redirectImp == null) return false;
                int depth = redirectImp.getStackSize();
                if (depth > 1 && depth == imp.getStackSize())
                    redirectIP = redirectImp.getStack().getProcessor(imp.getCurrentSlice());
                else
                    redirectIP = redirectImp.getProcessor();
            }
            else if (imp.getType() == ImagePlus.COLOR_RGB)
            {
                if (imp.getProperty("OriginalImage") is ImagePlus original
                    && original.getWidth() == imp.getWidth()
                    && original.getHeight() == imp.getHeight())
                {
                    redirectImp = original;
                    redirectIP = original.getProcessor();
                }
            }
            if (!setThresholdLevels(imp, ip))
                return false;
            width = ip.getWidth();
            height = ip.getHeight();
            if (inSituShow && showChoice == NOTHING)
                showChoice = OUTLINES;
            if (!(showChoice == NOTHING || showChoice == OVERLAY_OUTLINES || showChoice == OVERLAY_MASKS))
            {
                blackBackground = Prefs.blackBackground && inSituShow;
                if (slice == 1)
                    outlines = new ImageStack(width, height);
                if (showChoice == ROI_MASKS)
                    drawIP = new ShortProcessor(width, height);
                else
                    drawIP = new ByteProcessor(width, height);
                drawIP.setLineWidth(lineWidth);
                if (showChoice == MASKS && !blackBackground)
                    drawIP.invertLut();
                else if (showChoice == OUTLINES)
                {
                    if (!inSituShow)
                    {
                        if (customLut == null)
                            makeCustomLut();
                        drawIP.setColorModel(customLut);
                    }
                    drawIP.setFont(new Font("SansSerif", fontSize, FontStyle.Regular));
                    if (fontSize > 12 && inSituShow)
                        drawIP.setAntialiasedText(true);
                }
                outlines.addSlice(null, drawIP);

                if (showChoice == ROI_MASKS || blackBackground)
                {
                    drawIP.setColor(Color.Black);
                    drawIP.fill();
                    drawIP.setColor(Color.White);
                }
                else
                {
                    drawIP.setColor(Color.White);
                    drawIP.fill();
                    drawIP.setColor(Color.Black);
                }
            }
            calibration = redirectImp != null ? redirectImp.getCalibration() : imp.getCalibration();

            if (measurements == 0)
                measurements = Analyzer.getMeasurements();
            measurements &= ~Measurements.LIMIT;
            if (rt == null)
                rt = Analyzer.getResultsTable();
            analyzer = new Analyzer(imp, measurements, rt);
            if (resetCounter && slice == 1 && rt.size() > 0)
            {
                if (!Analyzer.resetCounter())
                    return false;
            }
            beginningCount = Analyzer.getCounter();

            byte[] pixels = ip is ByteProcessor ? (byte[])ip.getPixels() : null;
            if (!hasR)
            {
                r = ip.getRoi();
                hasR = true;
                mask = ip.getMask();
                if (displaySummary)
                {
                    if (mask != null)
                        totalArea = ImageStatistics.getStatistics(ip, Measurements.AREA, calibration).area;
                    else
                        totalArea = r.Width * calibration.pixelWidth * r.Height * calibration.pixelHeight;
                }
            }
            minX = r.X;
            maxX = r.X + r.Width;
            minY = r.Y;
            maxY = r.Y + r.Height;
            if (r.Width < width || r.Height < height || mask != null)
            {
                if (!eraseOutsideRoi(ip, r, mask))
                    return false;
            }
            int inc = Math.Max(r.Height / 25, 1);
            ImageWindow win = imp.getWindow();
            if (win != null)
                win.running = true;
            if (showChoice == ELLIPSES)
                measurements |= Measurements.ELLIPSE;
            roiNeedsImage = (measurements & Measurements.PERIMETER) != 0
                || (measurements & Measurements.SHAPE_DESCRIPTORS) != 0
                || (measurements & Measurements.FERET) != 0;
            particleCount = 0;
            wand = new Wand(ip);
            pf = new PolygonFiller();
            if (floodFill)
            {
                ImageProcessor ipf = ip.duplicate();
                ipf.setValue(fillColor);
                ff = new FloodFiller(ipf);
            }
            roiType = Wand.allPoints() ? Roi.FREEROI : Roi.TRACED_ROI;

            bool done = false;
            for (int y = r.Y; y < (r.Y + r.Height); y++)
            {
                int offset = y * width;
                for (int x = r.X; x < (r.X + r.Width); x++)
                {
                    double value;
                    if (pixels != null)
                        value = pixels[offset + x] & 255;
                    else if (imageType == SHORT)
                        value = ip.getPixel(x, y);
                    else
                        value = ip.getPixelValue(x, y);
                    if (value >= level1 && value <= level2 && !done)
                    {
                        analyzeParticle(x, y, imp, ip);
                        done = level1 == 0.0 && level2 == 255.0 && imp.getBitDepth() == 8;
                    }
                }
                if (showProgress && (y % inc) == 0)
                    IJ.showProgress((double)(y - r.Y) / r.Height);
                if (win != null)
                    canceled = !win.running;
                if (canceled)
                {
                    Macro.abort();
                    break;
                }
            }
            if (showProgress)
                IJ.showProgress(1.0);
            if (showResultsFlag && showResultsTable && rt.size() > 0 && IJ.GetInstance() != null)
                rt.show("Results");
            imp.deleteRoi();
            ip.resetRoi();
            ip.reset();
            if (displaySummary)
                updateSliceSummary();
            maxParticleCount = particleCount > maxParticleCount ? particleCount : maxParticleCount;
            totalCount += particleCount;
            if (!canceled)
                finishShowResults();
            return true;
        }

        private void updateSliceSummary()
        {
            int slices = imp.getStackSize();
            if (summaryTable == null)
                summaryTable = new ResultsTable();
            float[] areas = rt.getColumn(ResultsTable.AREA) ?? Array.Empty<float>();
            string label = imp.getTitle();
            if (slices > 1)
            {
                int targetSlice = processStack ? slice : imp.getCurrentSlice();
                string rawLabel = imp.getStack().getSliceLabel(targetSlice);
                if (!string.IsNullOrEmpty(rawLabel))
                    label = rawLabel.Split('\n')[0];
                else
                    label = "" + slice;
            }
            summaryTable.incrementCounter();
            summaryTable.addValue("Slice", label);

            double sum = 0.0;
            int validLen = Math.Min(areas.Length, rt.size());
            int start = validLen - particleCount;
            if (start < 0)
                start = 0;
            for (int i = start; i < validLen; i++)
                sum += areas[i];
            summaryTable.addValue("Count", particleCount);
            summaryTable.addValue("Total Area", sum);
            summaryTable.addValue("Average Size", particleCount > 0 ? sum / particleCount : 0.0);
            summaryTable.addValue("%Area", totalArea > 0 ? sum * 100.0 / totalArea : 0.0);
            addMeans(validLen > 0 && particleCount > 0 ? start : -1, validLen);
            string title = slices == 1 ? "Summary" : "Summary of " + imp.getTitle();
            if (showSummaryTable && IJ.GetInstance() != null)
                summaryTable.show(title);
        }

        private void addMeans(int start, int validLen)
        {
            if ((measurements & Measurements.MEAN) != 0) addMean(ResultsTable.MEAN, "Mean", start, validLen);
            if ((measurements & Measurements.MODE) != 0) addMean(ResultsTable.MODE, "Mode", start, validLen);
            if ((measurements & Measurements.PERIMETER) != 0) addMean(ResultsTable.PERIMETER, "Perim.", start, validLen);
            if ((measurements & Measurements.ELLIPSE) != 0)
            {
                addMean(ResultsTable.MAJOR, "Major", start, validLen);
                addMean(ResultsTable.MINOR, "Minor", start, validLen);
                addMean(ResultsTable.ANGLE, "Angle", start, validLen);
            }
            if ((measurements & Measurements.SHAPE_DESCRIPTORS) != 0)
            {
                addMean(ResultsTable.CIRCULARITY, "Circ.", start, validLen);
                addMean(ResultsTable.SOLIDITY, "Solidity", start, validLen);
            }
            if ((measurements & Measurements.FERET) != 0)
            {
                addMean(ResultsTable.FERET, "Feret", start, validLen);
                addMean(ResultsTable.FERET_X, "FeretX", start, validLen);
                addMean(ResultsTable.FERET_Y, "FeretY", start, validLen);
                addMean(ResultsTable.FERET_ANGLE, "FeretAngle", start, validLen);
                addMean(ResultsTable.MIN_FERET, "MinFeret", start, validLen);
            }
            if ((measurements & Measurements.INTEGRATED_DENSITY) != 0)
                addMean(ResultsTable.INTEGRATED_DENSITY, "IntDen", start, validLen);
            if ((measurements & Measurements.MEDIAN) != 0)
                addMean(ResultsTable.MEDIAN, "Median", start, validLen);
            if ((measurements & Measurements.SKEWNESS) != 0)
                addMean(ResultsTable.SKEWNESS, "Skew", start, validLen);
            if ((measurements & Measurements.KURTOSIS) != 0)
                addMean(ResultsTable.KURTOSIS, "Kurt", start, validLen);
        }

        private void addMean(int column, string heading, int start, int validLen)
        {
            double value = double.NaN;
            if (start >= 0 && validLen > start)
            {
                float[] c = column >= 0 ? rt.getColumn(column) : null;
                if (c != null && validLen <= c.Length)
                {
                    double sum = 0.0;
                    int cnt = 0;
                    for (int i = start; i < validLen; i++)
                    {
                        if (!float.IsNaN(c[i]))
                        {
                            sum += c[i];
                            cnt++;
                        }
                    }
                    if (cnt > 0)
                        value = sum / cnt;
                }
            }
            summaryTable.addValue(heading, value);
        }

        private bool eraseOutsideRoi(ImageProcessor ip, System.Drawing.Rectangle r, ImageProcessor mask)
        {
            int w = ip.getWidth();
            int h = ip.getHeight();
            ip.setRoi(r);
            if (excludeEdgeParticles && exclusionRoi != null)
            {
                ImageStatistics stats = ImageStatistics.getStatistics(ip, Measurements.MIN_MAX, null);
                if (fillColor >= stats.min && fillColor <= stats.max)
                {
                    double replaceColor = level1 - 1.0;
                    if (replaceColor < 0.0 || replaceColor == fillColor)
                    {
                        replaceColor = level2 + 1.0;
                        int maxColor = imageType == BYTE ? 255 : 65535;
                        if (replaceColor > maxColor || replaceColor == fillColor)
                        {
                            IJ.error("Particle Analyzer", "Unable to remove edge particles");
                            return false;
                        }
                    }
                    for (int y = minY; y < maxY; y++)
                    {
                        for (int x = minX; x < maxX; x++)
                        {
                            int v = ip.getPixel(x, y);
                            if (v == (int)fillColor)
                                ip.putPixel(x, y, (int)replaceColor);
                        }
                    }
                }
            }
            ip.setValue(fillColor);
            if (mask != null)
            {
                mask = mask.duplicate();
                mask.invert();
                ip.fill(mask);
            }
            ip.setRoi(0, 0, r.X, h);
            ip.fill();
            ip.setRoi(r.X, 0, r.Width, r.Y);
            ip.fill();
            ip.setRoi(r.X, r.Y + r.Height, r.Width, h - (r.Y + r.Height));
            ip.fill();
            ip.setRoi(r.X + r.Width, 0, w - (r.X + r.Width), h);
            ip.fill();
            ip.resetRoi();
            return true;
        }

        private bool setThresholdLevels(ImagePlus imp, ImageProcessor ip)
        {
            double t1 = ip.getMinThreshold();
            double t2 = ip.getMaxThreshold();
            bool invertedLut = imp.isInvertedLut();
            if (ip is ShortProcessor)
                imageType = SHORT;
            else if (ip is FloatProcessor)
                imageType = FLOAT;
            else
                imageType = BYTE;

            if (t1 == ImageProcessor.NO_THRESHOLD)
            {
                noThreshold = true;
                ip.resetRoi();
                ImageStatistics stats = ImageStatistics.getStatistics(ip, Measurements.MIN_MAX, null);
                int[] hist = stats.Histogram;
                if (imageType != BYTE || hist == null || (hist[0] + hist[255] != stats.pixelCount))
                {
                    IJ.error("Particle Analyzer",
                        "A threshold has not been set using the\nImage->Adjust->Threshold tool or the \nsetThreshold(min,max) macro function.");
                    canceled = true;
                    return false;
                }
                level1 = 255;
                level2 = 255;
                fillColor = 64;
                if (!Prefs.blackBackground && !invertedLut)
                {
                    level1 = 0;
                    level2 = 0;
                    fillColor = 192;
                }
            }
            else
            {
                level1 = t1;
                level2 = t2;
                if (imageType == BYTE)
                {
                    if (level1 > 0) fillColor = 0;
                    else if (level2 < 255) fillColor = 255;
                }
                else if (imageType == SHORT)
                {
                    if (level1 > 0) fillColor = 0;
                    else if (level2 < 65535) fillColor = 65535;
                }
                else if (imageType == FLOAT)
                    fillColor = -float.MaxValue;
                else
                    return false;
            }
            imageType2 = imageType;
            if (redirectIP != null)
            {
                if (redirectIP is ShortProcessor) imageType2 = SHORT;
                else if (redirectIP is FloatProcessor) imageType2 = FLOAT;
                else if (redirectIP is ColorProcessor) imageType2 = RGB;
                else imageType2 = BYTE;
            }
            return true;
        }

        private void analyzeParticle(int x, int y, ImagePlus imp, ImageProcessor ip)
        {
            ImageProcessor ip2 = redirectIP ?? ip;
            wand.autoOutline(x, y, level1, level2, wandMode);
            if (wand.npoints == 0)
            {
                IJ.log("wand error: " + x + " " + y);
                return;
            }
            Roi roi = new PolygonRoi(wand.xpoints, wand.ypoints, wand.npoints, roiType);
            System.Drawing.Rectangle pr = roi.getBounds();
            if (pr.Width > 1 && pr.Height > 1)
            {
                PolygonRoi proi = (PolygonRoi)roi;
                pf.setPolygon(proi.getXCoordinates(), proi.getYCoordinates(), proi.getNCoordinates());
                ip2.setMask(pf.getMask(pr.Width, pr.Height));
                if (floodFill)
                    ff.particleAnalyzerFill(x, y, level1, level2, ip2.getMask(), pr);
            }
            ip2.setRoi(pr);
            ip.setValue(fillColor);
            ImageStatistics stats = getStatistics(ip2, measurements, calibration);
            bool include = true;
            if (excludeEdgeParticles)
            {
                if (pr.X == minX || pr.Y == minY || pr.X + pr.Width == maxX || pr.Y + pr.Height == maxY)
                    include = false;
                if (exclusionRoi != null && include)
                {
                    System.Drawing.Rectangle bounds = roi.getBounds();
                    int x1 = bounds.X + wand.xpoints[wand.npoints - 1];
                    int y1 = bounds.Y + wand.ypoints[wand.npoints - 1];
                    for (int i = 0; i < wand.npoints; i++)
                    {
                        int x2 = bounds.X + wand.xpoints[i];
                        int y2 = bounds.Y + wand.ypoints[i];
                        if (!exclusionRoi.contains(x2, y2))
                        {
                            include = false;
                            break;
                        }
                        if ((x1 == x2 && ip.getPixel(x1, y1 - 1) == (int)fillColor) ||
                            (y1 == y2 && ip.getPixel(x1 - 1, y1) == (int)fillColor))
                        {
                            include = false;
                            break;
                        }
                        x1 = x2;
                        y1 = y2;
                    }
                }
            }
            ImageProcessor pMask = ip2.getMask();
            if (compositeRois && floodFill && pMask != null)
            {
                pMask.setThreshold(255, 255, ImageProcessor.NO_LUT_UPDATE);
                Roi roi2 = new ThresholdToSelection().convert(pMask);
                if (roi2 != null)
                {
                    roi2.setLocation(roi.getXBase(), roi.getYBase());
                    roi = roi2;
                }
            }
            if (minCircularity > 0.0 || maxCircularity != 1.0)
            {
                double perimeter = roi.getLength();
                double circularity = perimeter == 0.0 ? 0.0 : 4.0 * Math.PI * (stats.pixelCount / (perimeter * perimeter));
                if (circularity > 1.0 && maxCircularity <= 1.0) circularity = 1.0;
                if (circularity < minCircularity || circularity > maxCircularity) include = false;
            }
            if (stats.pixelCount >= minSize && stats.pixelCount <= maxSize && include)
            {
                particleCount++;
                if (roiNeedsImage)
                    roi.setImage(imp);
                stats.xstart = x;
                stats.ystart = y;
                saveResults(stats, roi);
                if (addToManager)
                    addToRoiManager(roi, particleCount);
                int saveShowChoice = showChoice;
                if (showOverlay && showChoice == NOTHING)
                    showChoice = OVERLAY_OUTLINES;
                if (showChoice != NOTHING)
                    drawParticle(drawIP, roi, stats, pMask);
                showChoice = saveShowChoice;
            }
            ip.setRoi(pr);
            ip.fill(pMask);
        }

        private ImageStatistics getStatistics(ImageProcessor ip, int mOptions, Calibration cal)
        {
            switch (imageType2)
            {
                case BYTE: return new ByteStatistics(ip, mOptions, cal);
                case SHORT: return new ShortStatistics(ip, mOptions, cal);
                case FLOAT: return new FloatStatistics(ip, mOptions, cal);
                case RGB: return new ColorStatistics(ip, mOptions, cal);
                default: return null;
            }
        }

        protected virtual void saveResults(ImageStatistics stats, Roi roi)
        {
            analyzer.saveResults(stats, roi);
            if (maxCircularity > 1.0 && rt.columnExists("Circ.") && rt.getValue("Circ.", rt.size() - 1) == 1.0)
            {
                double perimeter = roi.getLength();
                double circularity = perimeter == 0.0 ? 0.0 : 4.0 * Math.PI * (stats.pixelCount / (perimeter * perimeter));
                rt.addValue("Circ.", circularity);
            }
            if (recordStarts)
            {
                rt.addValue("XStart", stats.xstart);
                rt.addValue("YStart", stats.ystart);
            }
        }

        private void addToRoiManager(Roi roi, int particleNumber)
        {
            if (roiManager == null)
            {
                if (Macro.GetOptions() != null && Interpreter.isBatchMode())
                    roiManager = Interpreter.getBatchModeRoiManager();
                if (roiManager == null)
                    roiManager = RoiManager.getInstance2() ?? new RoiManager();
                if (resetCounter)
                    roiManager.reset();
            }
            if (imp.getStackSize() > 1)
            {
                int n = imp.getCurrentSlice();
                if (hyperstack)
                {
                    int[] pos = convertIndexToPosition(imp, n);
                    roi.setPosition(pos[0], pos[1], pos[2]);
                }
                else
                    roi.setPosition(n);
            }
            if (lineWidth != 1)
                roi.setStrokeWidth(lineWidth);
            Roi copy = (Roi)roi.clone();
            if (string.IsNullOrEmpty(copy.getName()))
                copy.setName(particleNumber.ToString("D4"));
            roiManager.addRoi(copy);
        }

        private static int[] convertIndexToPosition(ImagePlus imp, int n)
        {
            int nCh = Math.Max(1, imp.getNChannels());
            int nSl = Math.Max(1, imp.getNSlices());
            int idx0 = Math.Max(0, n - 1);
            return new[]
            {
                (idx0 % nCh) + 1,
                ((idx0 / nCh) % nSl) + 1,
                (idx0 / (nCh * nSl)) + 1
            };
        }

        protected virtual void drawParticle(ImageProcessor drawIP, Roi roi, ImageStatistics stats, ImageProcessor mask)
        {
            switch (showChoice)
            {
                case MASKS:
                    drawFilledParticle(drawIP, roi, mask);
                    break;
                case OUTLINES:
                case BARE_OUTLINES:
                case OVERLAY_OUTLINES:
                case OVERLAY_MASKS:
                    drawOutline(drawIP, roi, rt.size());
                    break;
                case ELLIPSES:
                    stats.drawEllipse(drawIP);
                    break;
                case ROI_MASKS:
                    drawRoiFilledParticle(drawIP, roi, mask, rt.size());
                    break;
            }
        }

        private static void drawFilledParticle(ImageProcessor ip, Roi roi, ImageProcessor mask)
        {
            ip.setRoi(roi.getBounds());
            ip.fill(mask);
        }

        private void drawOutline(ImageProcessor ip, Roi roi, int count)
        {
            if (showChoice == OVERLAY_OUTLINES || showChoice == OVERLAY_MASKS)
            {
                if (overlay == null)
                {
                    overlay = new Overlay();
                    overlay.drawLabels(true);
                    overlay.setLabelFont(new Font("SansSerif", fontSize, FontStyle.Regular));
                    overlay.setDraggable(false);
                }
                Roi roi2 = (Roi)roi.clone();
                roi2.setStrokeColor(Color.Cyan);
                if (lineWidth != 1)
                    roi2.setStrokeWidth(lineWidth);
                if (showChoice == OVERLAY_MASKS)
                    roi2.setFillColor(getMaskColor(count - 1));
                if (processStack || imp.getStackSize() > 1)
                {
                    int currentSlice = processStack ? slice : imp.getCurrentSlice();
                    if (hyperstack)
                    {
                        int[] pos = convertIndexToPosition(imp, currentSlice);
                        roi2.setPosition(pos[0], pos[1], pos[2]);
                    }
                    else
                        roi2.setPosition(currentSlice);
                }
                if (showResultsFlag)
                    roi2.setName("" + count);
                overlay.add(roi2);
            }
            else
            {
                System.Drawing.Rectangle pr = roi.getBounds();
                if (!inSituShow)
                    ip.setValue(0.0);
                if (roi is PolygonRoi proi)
                {
                    int nPoints = proi.getNCoordinates();
                    int[] xp = proi.getXCoordinates();
                    int[] yp = proi.getYCoordinates();
                    int x = pr.X, y = pr.Y;
                    ip.moveTo(x + xp[0], y + yp[0]);
                    for (int i = 1; i < nPoints; i++)
                        ip.lineTo(x + xp[i], y + yp[i]);
                    ip.lineTo(x + xp[0], y + yp[0]);
                }
                else
                    roi.drawPixels(ip);
                if (showChoice != BARE_OUTLINES)
                {
                    string s = IJ.d2s(count, 0);
                    ip.moveTo(pr.X + pr.Width / 2 - ip.getStringWidth(s) / 2, pr.Y + pr.Height / 2 + fontSize / 2);
                    if (!inSituShow)
                        ip.setValue(1.0);
                    ip.drawString(s);
                }
            }
        }

        private static Color getMaskColor(int index)
        {
            Color color = Color.Cyan;
            if (index < 0) index = 0;
            if (glasbeyLut == null)
            {
                string path = IJ.getDir("luts") + "Glasbey.lut";
                glasbeyLut = LutLoader.openLut("noerror:" + path);
                if (glasbeyLut == null)
                {
                    path = IJ.getDir("luts") + "glasbey.lut";
                    glasbeyLut = LutLoader.openLut("noerror:" + path);
                }
            }
            if (glasbeyLut != null)
                color = Color.FromArgb(unchecked((int)(0xff000000u | (uint)glasbeyLut.getRGB(index + 5))));
            return color;
        }

        private static void drawRoiFilledParticle(ImageProcessor ip, Roi roi, ImageProcessor mask, int count)
        {
            int grayLevel = count < 65535 ? count : 65535;
            ip.setValue(grayLevel);
            ip.setRoi(roi.getBounds());
            ip.fill(mask);
        }

        private void finishShowResults()
        {
            int count = rt.size();
            bool lastSlice = !processStack || slice == imp.getStackSize();
            if ((showOverlay || showChoice == OVERLAY_OUTLINES || showChoice == OVERLAY_MASKS) && overlay != null && count > 0 && lastSlice)
            {
                if (processStack)
                    imp.setOverlay(overlay);
                else
                {
                    Overlay overlay0 = imp.getOverlay();
                    if (overlay0 == null || imp.getStackSize() == 1)
                        imp.setOverlay(overlay);
                    else
                    {
                        for (int i = 0; i < overlay.size(); i++)
                            overlay0.add(overlay.get(i));
                        imp.setOverlay(overlay0);
                    }
                }
            }
            else if (outlines != null && lastSlice)
            {
                string title = imp != null ? imp.getTitle() : "Outlines";
                string prefix;
                if (showChoice == MASKS)
                    prefix = "Mask of ";
                else if (showChoice == ROI_MASKS)
                    prefix = "Count Masks of ";
                else
                    prefix = "Drawing of ";
                outputImage = new ImagePlus(prefix + title, outlines);
                outputImage.setCalibration(imp.getCalibration());
                if (inSituShow)
                {
                    if (imp.getStackSize() == 1 && !Recorder.OnRecord)
                        Undo.setup(Undo.TRANSFORM, imp);
                    ImageStack outputStack = outputImage.getStack();
                    if (imp.getStackSize() > 1 && outputStack.getSize() == 1 && imp.getBitDepth() == 8)
                        imp.setProcessor(outputStack.getProcessor(1));
                    else
                        imp.setStack(null, outputStack);
                }
                else if (!hideOutputImage && !IJ.isMacro() && IJ.GetInstance() != null)
                {
                    outputImage.Show();
                }
            }
            if (showResultsFlag && !processStack)
            {
                Analyzer.firstParticle = beginningCount;
                Analyzer.lastParticle = Analyzer.getCounter() - 1;
            }
            else
            {
                Analyzer.firstParticle = Analyzer.lastParticle = 0;
            }
        }

        public ImagePlus getOutputImage() => outputImage;

        public void setHideOutputImage(bool hideOutputImage) => this.hideOutputImage = hideOutputImage;

        public static void setFontSize(int size) => nextFontSize = size;

        public static void setFontColor(string color) => nextFontColor = Colors.decode(color, defaultFontColor);

        public static void setLineWidth(int width) => nextLineWidth = width;

        public static void setRoiManager(RoiManager manager) => staticRoiManager = manager;

        public static void setResultsTable(ResultsTable rt) => staticResultsTable = rt;

        public static void setSummaryTable(ResultsTable rt) => staticSummaryTable = rt;

        public ResultsTable getSummaryTable() => summaryTable;

        private void makeCustomLut()
        {
            byte[] reds = new byte[256];
            byte[] greens = new byte[256];
            byte[] blues = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                reds[i] = (byte)i;
                greens[i] = (byte)i;
                blues[i] = (byte)i;
            }
            reds[1] = fontColor.R;
            greens[1] = fontColor.G;
            blues[1] = fontColor.B;
            customLut = new IndexColorModel(8, 256, reds, greens, blues);
        }

        public static void savePreferences(Dictionary<string, string> prefs)
        {
            if (prefs != null)
                prefs[OPTIONS_KEY] = staticOptions.ToString();
        }
    }
}
