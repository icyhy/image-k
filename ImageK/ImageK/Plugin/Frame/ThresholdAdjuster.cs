using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Frame
{
    /** Adjusts the lower and upper threshold levels of the active image. */
    public class ThresholdAdjuster : PlugInDialog, ImageListener
    {
        public const string LOC_KEY = "threshold.loc";
        public const string MODE_KEY = "threshold.mode";
        public const string DARK_BACKGROUND = "threshold.dark";
        public const string NO_RESET = "threshold.no-reset";
        public const string RAW_VALUES = "threshold.raw";
        public const string SIXTEEN_BIT = "threshold.16-bit";

        internal const int RED = 0, BLACK_AND_WHITE = 1, OVER_UNDER = 2;
        private static readonly string[] modes = { "Red", "B&W", "Over/Under" };
        private const double defaultMinThreshold = 0;
        private const double defaultMaxThreshold = 255;
        private const int DEFAULT = 0;

        private static ThresholdAdjuster instance;
        private static int mode = RED;
        private static readonly string[] methodNames = AutoThresholder.getMethods();
        private static string method = methodNames[DEFAULT];

        private readonly ThresholdPlot plot = new ThresholdPlot();
        private Thread thread;
        private readonly object _sync = new object();

        private int minValue = -1;
        private int maxValue = -1;
        private const int sliderRange = 256;
        private bool doAutoAdjust, doReset, doApplyLut, doStateChange, doSet;

        private Button autoB, resetB, applyB, setB;
        private int previousImageID;
        private int previousImageType;
        private int previousRoiHashCode;
        private double previousMin, previousMax;
        private int previousSlice;
        private bool imageWasUpdated;
        private double minThreshold, maxThreshold;
        private TrackBar minSlider, maxSlider;
        private TextBox minLabel, maxLabel;
        private Label percentiles;
        private volatile bool done;
        private int lutColor;
        private ComboBox methodChoice, modeChoice;
        private CheckBox darkBackgroundCheckbox, stackCheckbox, noResetCheckbox, rawValues, sixteenBitCheckbox;
        private bool firstActivation = true;
        private bool setButtonPressed;
        private bool noReset = true;
        private bool sixteenBit = false;
        private bool enterPressed;
        private bool windowActivated;
        private bool _updatingControls;

        private const int RESET = 0, AUTO = 1, APPLY = 3, STATE_CHANGE = 4, MIN_THRESHOLD = 5, MAX_THRESHOLD = 6, SET = 7;

        public ThresholdAdjuster()
            : base("Threshold")
        {
            ImagePlus cimp = WindowManager.getCurrentImage();
            if (cimp != null && cimp.getBitDepth() == 24)
            {
                IJ.error("Threshold Adjuster",
                    "Image>Adjust>Threshold only works with grayscale images.\n \n"
                    + "You can:\n"
                    + "   Convert to grayscale: Image>Type>8-bit\n"
                    + "   Convert to RGB stack: Image>Type>RGB Stack\n"
                    + "   Convert to HSB stack: Image>Type>HSB Stack\n"
                    + "   Convert to 3 grayscale images: Image>Color>Split Channels\n"
                    + "   Do color thresholding: Image>Adjust>Color Threshold\n");
                return;
            }
            if (instance != null && !instance.IsDisposed)
            {
                instance.firstActivation = true;
                WindowManager.toFront(instance);
                instance.setup(cimp, true);
                instance.updateScrollBars();
                return;
            }

            WindowManager.addWindow(this);
            instance = this;
            mode = (int)Prefs.get(MODE_KEY, RED);
            if (mode < RED || mode > OVER_UNDER) mode = RED;
            setLutColor(mode);

            BuildUi();

            ImagePlus.addImageListener(this);
            if (IJ.GetInstance() != null)
            {
                Show();
                thread = new Thread(workerLoop)
                {
                    Name = "ThresholdAdjuster",
                    IsBackground = true
                };
                thread.Start();
            }

            if (cimp != null)
            {
                setup(cimp, true);
                updateScrollBars();
            }
        }

        private void BuildUi()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            StartPosition = FormStartPosition.CenterScreen;

            var root = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(8)
            };

            root.Controls.Add(plot);

            percentiles = new Label { Text = "", AutoSize = true };
            root.Controls.Add(percentiles);

            var rowMin = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            minSlider = new TrackBar { Minimum = 0, Maximum = sliderRange - 1, Value = sliderRange / 3, Width = 200, TickStyle = TickStyle.None, AutoSize = false, Height = 26 };
            minSlider.Scroll += (s, e) => enqueueMin(minSlider.Value);
            minLabel = new TextBox { Text = "0", Width = 58 };
            minLabel.Leave += (s, e) => enqueueAction(ref doSet);
            minLabel.KeyDown += onTextBoxKeyDown;
            rowMin.Controls.Add(minSlider);
            rowMin.Controls.Add(minLabel);
            root.Controls.Add(rowMin);

            var rowMax = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            maxSlider = new TrackBar { Minimum = 0, Maximum = sliderRange - 1, Value = sliderRange * 2 / 3, Width = 200, TickStyle = TickStyle.None, AutoSize = false, Height = 26 };
            maxSlider.Scroll += (s, e) => enqueueMax(maxSlider.Value);
            maxLabel = new TextBox { Text = "255", Width = 58 };
            maxLabel.Leave += (s, e) => enqueueAction(ref doSet);
            maxLabel.KeyDown += onTextBoxKeyDown;
            rowMax.Controls.Add(maxSlider);
            rowMax.Controls.Add(maxLabel);
            root.Controls.Add(rowMax);

            var choiceRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            methodChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
            methodChoice.Items.AddRange(methodNames);
            methodChoice.SelectedItem = method;
            methodChoice.SelectedIndexChanged += onChoiceChanged;
            modeChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
            modeChoice.Items.AddRange(modes);
            modeChoice.SelectedIndex = mode;
            modeChoice.SelectedIndexChanged += onChoiceChanged;
            choiceRow.Controls.Add(methodChoice);
            choiceRow.Controls.Add(modeChoice);
            root.Controls.Add(choiceRow);

            var cbGrid = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, AutoSize = true };
            bool db = Prefs.get(DARK_BACKGROUND, Prefs.blackBackground);
            darkBackgroundCheckbox = new CheckBox { Text = "Dark background", Checked = db, AutoSize = true };
            darkBackgroundCheckbox.CheckedChanged += onCheckboxChanged;
            stackCheckbox = new CheckBox { Text = "Stack histogram", Checked = false, AutoSize = true };
            stackCheckbox.CheckedChanged += onCheckboxChanged;
            noReset = Prefs.get(NO_RESET, true);
            sixteenBit = Prefs.get(SIXTEEN_BIT, false);
            if (sixteenBit) noReset = true;
            noResetCheckbox = new CheckBox { Text = "Don't reset range", Checked = noReset, AutoSize = true };
            noResetCheckbox.CheckedChanged += onCheckboxChanged;
            rawValues = new CheckBox { Text = "Raw values", Checked = Prefs.get(RAW_VALUES, false), AutoSize = true };
            rawValues.CheckedChanged += onCheckboxChanged;
            sixteenBitCheckbox = new CheckBox { Text = "16-bit histogram", Checked = sixteenBit, AutoSize = true };
            sixteenBitCheckbox.CheckedChanged += onCheckboxChanged;

            cbGrid.Controls.Add(darkBackgroundCheckbox, 0, 0);
            cbGrid.Controls.Add(stackCheckbox, 1, 0);
            cbGrid.Controls.Add(noResetCheckbox, 0, 1);
            cbGrid.Controls.Add(rawValues, 1, 1);
            cbGrid.Controls.Add(sixteenBitCheckbox, 0, 2);
            root.Controls.Add(cbGrid);

            var btnRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            autoB = new Button { Text = "Auto", AutoSize = true };
            autoB.Click += (s, e) => enqueueAction(ref doAutoAdjust);
            applyB = new Button { Text = "Apply", AutoSize = true };
            applyB.Click += (s, e) => enqueueAction(ref doApplyLut);
            resetB = new Button { Text = "Reset", AutoSize = true };
            resetB.Click += (s, e) => enqueueAction(ref doReset);
            setB = new Button { Text = "Set", AutoSize = true };
            setB.Click += (s, e) => { setButtonPressed = true; enqueueAction(ref doSet); };
            btnRow.Controls.Add(autoB);
            btnRow.Controls.Add(applyB);
            btnRow.Controls.Add(resetB);
            btnRow.Controls.Add(setB);
            root.Controls.Add(btnRow);

            Controls.Add(root);
            Activated += onWindowActivated;
        }

        private void enqueueAction(ref bool flag)
        {
            lock (_sync)
            {
                flag = true;
                if (thread != null)
                    Monitor.Pulse(_sync);
                else
                    doUpdate();
            }
        }

        private void enqueueMin(int val)
        {
            if (_updatingControls) return;
            lock (_sync)
            {
                minValue = val;
                enterPressed = false;
                if (thread != null) Monitor.Pulse(_sync);
                else doUpdate();
            }
        }

        private void enqueueMax(int val)
        {
            if (_updatingControls) return;
            lock (_sync)
            {
                maxValue = val;
                enterPressed = false;
                if (thread != null) Monitor.Pulse(_sync);
                else doUpdate();
            }
        }

        private void onTextBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                enterPressed = true;
                enqueueAction(ref doSet);
            }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                int delta = e.KeyCode == Keys.Up ? 1 : -1;
                if (sender == minLabel)
                {
                    minSlider.Value = Math.Clamp(minSlider.Value + delta, 0, 255);
                    enqueueMin(minSlider.Value);
                }
                else
                {
                    maxSlider.Value = Math.Clamp(maxSlider.Value + delta, 0, 255);
                    enqueueMax(maxSlider.Value);
                }
            }
        }

        private void onChoiceChanged(object sender, EventArgs e)
        {
            if (_updatingControls) return;
            lock (_sync)
            {
                if (sender == methodChoice && methodChoice.SelectedItem != null)
                {
                    method = methodChoice.SelectedItem.ToString();
                    doAutoAdjust = true;
                }
                else if (sender == modeChoice)
                {
                    mode = modeChoice.SelectedIndex;
                    setLutColor(mode);
                    doStateChange = true;
                }
                if (thread != null) Monitor.Pulse(_sync);
                else doUpdate();
            }
        }

        private void onCheckboxChanged(object sender, EventArgs e)
        {
            if (_updatingControls) return;
            lock (_sync)
            {
                if (sender == noResetCheckbox)
                    noReset = noResetCheckbox.Checked;
                else if (sender == rawValues)
                {
                    update();
                    return;
                }
                else if (sender == sixteenBitCheckbox)
                {
                    sixteenBit = sixteenBitCheckbox.Checked;
                    if (sixteenBit) noReset = true;
                }
                ImagePlus imp = WindowManager.getCurrentImage();
                if (imp != null && imp.isThreshold())
                    doAutoAdjust = true;
                if (thread != null) Monitor.Pulse(_sync);
                else doUpdate();
            }
        }

        private void onWindowActivated(object sender, EventArgs e)
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (!firstActivation && imp != null)
            {
                windowActivated = true;
                setup(imp, false);
                updateScrollBars();
            }
        }

        public void imageUpdated(ImagePlus imp)
        {
            if (imp != null && imp.getID() == previousImageID && Thread.CurrentThread != thread)
                imageWasUpdated = true;
        }

        public void imageOpened(ImagePlus imp) { }
        public void imageClosed(ImagePlus imp) { }

        private void setLutColor(int m)
        {
            switch (m)
            {
                case RED: lutColor = ImageProcessor.RED_LUT; break;
                case BLACK_AND_WHITE: lutColor = ImageProcessor.BLACK_AND_WHITE_LUT; break;
                case OVER_UNDER: lutColor = ImageProcessor.OVER_UNDER_LUT; break;
            }
        }

        internal ImageProcessor setup(ImagePlus imp, bool enableAutoThreshold)
        {
            if (imp == null)
                return null;
            int type = imp.getType();
            if (type == ImagePlus.COLOR_RGB || (imp.isComposite() && ((CompositeImage)imp).getMode() == IJ.COMPOSITE))
                return null;
            ImageProcessor ip = imp.getProcessor();
            bool minMaxChange = false;
            bool not8Bits = type == ImagePlus.GRAY16 || type == ImagePlus.GRAY32;
            int slice = imp.getCurrentSlice();
            if (not8Bits)
            {
                if (ip.getMin() == plot.stackMin && ip.getMax() == plot.stackMax && !imageWasUpdated)
                    minMaxChange = false;
                else if (ip.getMin() != previousMin || ip.getMax() != previousMax || imageWasUpdated)
                {
                    minMaxChange = true;
                    previousMin = ip.getMin();
                    previousMax = ip.getMax();
                }
                else if (slice != previousSlice)
                {
                    minMaxChange = true;
                }
            }
            int id = imp.getID();
            int roiHash = roiHashCode(imp.getRoi());
            if (minMaxChange || id != previousImageID || type != previousImageType || imageWasUpdated || roiHash != previousRoiHashCode)
            {
                minThreshold = ip.getMinThreshold();
                maxThreshold = ip.getMaxThreshold();
                bool isThresh = minThreshold != ImageProcessor.NO_THRESHOLD;
                if (not8Bits && minMaxChange && (!noReset || mode == OVER_UNDER))
                {
                    double max1 = ip.getMax();
                    if (!windowActivated)
                        resetMinAndMax(ip);
                    windowActivated = false;
                    if (maxThreshold == max1)
                        maxThreshold = ip.getMax();
                }
                ImageStatistics stats = plot.setHistogram(imp, entireStack(imp), rawValues != null && rawValues.Checked);
                if (stats == null)
                    return null;
                if (isThresh)
                {
                    minThreshold = scaleDown(ip, minThreshold);
                    maxThreshold = scaleDown(ip, maxThreshold);
                }
                else
                {
                    if (enableAutoThreshold)
                        autoSetLevels(imp);
                    else
                        minThreshold = ImageProcessor.NO_THRESHOLD;
                }
                scaleUpAndSet(ip, minThreshold, maxThreshold);
                updateLabels(imp, ip);
                updatePercentiles(imp, ip);
                updatePlot(ip);
                imp.updateAndDraw();
                imageWasUpdated = false;
            }
            previousImageID = id;
            previousImageType = type;
            previousRoiHashCode = roiHash;
            previousSlice = slice;
            firstActivation = false;
            return ip;
        }

        private void resetMinAndMax(ImageProcessor ip)
        {
            if (ip.getBitDepth() != 8 && (!noReset || mode == OVER_UNDER))
            {
                ImageStatistics stats = ip.getStats();
                if (ip.getMin() != stats.min || ip.getMax() != stats.max)
                {
                    ip.resetMinAndMax();
                    ContrastAdjuster.update();
                }
            }
        }

        private bool entireStack(ImagePlus imp)
        {
            return stackCheckbox != null && stackCheckbox.Checked && imp.getStackSize() > 1;
        }

        private void autoSetLevels(ImagePlus imp)
        {
            int bitDepth = imp.getBitDepth();
            bool darkb = darkBackgroundCheckbox != null && darkBackgroundCheckbox.Checked;
            bool stack = entireStack(imp);
            bool hist16 = sixteenBit && bitDepth != 32;
            string methodAndOptions = method + (darkb ? " dark" : "") + (hist16 ? " 16-bit" : "") + (stack ? " stack" : "") + (noReset ? " no-reset" : "");
            imp.setAutoThreshold(methodAndOptions);
            ImageProcessor ip = imp.getProcessor();
            double level1 = ip.getMinThreshold();
            double level2 = ip.getMaxThreshold();
            ip.setThreshold(level1, level2, lutColor);
            imp.updateAndDraw();
            minThreshold = scaleDown(ip, level1);
            maxThreshold = scaleDown(ip, level2);
            updateScrollBars();
        }

        private void scaleUpAndSet(ImageProcessor ip, double lower, double upper)
        {
            ip.scaleAndSetThreshold(lower, upper, lutColor);
        }

        private static double scaleDown(ImageProcessor ip, double threshold)
        {
            if (ip is ByteProcessor)
                return threshold;
            double min = ip.getMin();
            double max = ip.getMax();
            if (max > min)
            {
                double scaledThr = ((threshold - min) / (max - min)) * 255.0;
                return Math.Clamp(scaledThr, 0.0, 255.0);
            }
            return ImageProcessor.NO_THRESHOLD;
        }

        private static double scaleUp(ImageProcessor ip, double threshold)
        {
            double min = ip.getMin();
            double max = ip.getMax();
            return max > min ? min + (threshold / 255.0) * (max - min) : ImageProcessor.NO_THRESHOLD;
        }

        private void updatePlot(ImageProcessor ip)
        {
            int min = (int)Math.Round(minThreshold);
            min = Math.Clamp(min, 0, 255);
            if (ip.getMinThreshold() == ImageProcessor.NO_THRESHOLD)
                min = -1;
            int max = Math.Clamp((int)Math.Round(maxThreshold), 0, 255);
            plot.setThreshold(min, max);
            plot.mode = mode;
            plot.Invalidate();
        }

        private void updatePercentiles(ImagePlus imp, ImageProcessor ip)
        {
            if (percentiles == null)
                return;
            ImageStatistics stats = plot.stats;
            int minThresholdInt = Math.Clamp((int)Math.Round(minThreshold), 0, 255);
            int maxThresholdInt = Math.Clamp((int)Math.Round(maxThreshold), 0, 255);
            if (stats != null && stats.Histogram != null && stats.Histogram.Length == 256 && ip.getMinThreshold() != ImageProcessor.NO_THRESHOLD)
            {
                int[] histogram = stats.Histogram;
                int minV = 0, maxV = 255;
                if (imp.getBitDepth() == 16 && !entireStack(imp))
                {
                    ip.setRoi(imp.getRoi());
                    int[] h16 = ip.getHistogram();
                    if (h16 != null && h16.Length == 65536)
                    {
                        histogram = h16;
                        minThresholdInt = Math.Clamp((int)Math.Round(ip.getMinThreshold()), 0, 65535);
                        maxThresholdInt = Math.Clamp((int)Math.Round(ip.getMaxThreshold()), 0, 65535);
                        maxV = 65535;
                    }
                }
                long below = 0, inside = 0, above = 0;
                for (int i = minV; i < minThresholdInt; i++) below += histogram[i];
                for (int i = minThresholdInt; i <= maxThresholdInt; i++) inside += histogram[i];
                for (int i = maxThresholdInt + 1; i <= maxV; i++) above += histogram[i];
                long total = below + inside + above;
                string text = total <= 0 ? "" : (mode == OVER_UNDER
                    ? "below: " + IJ.d2s(100.0 * below / total, 2) + " %,  above: " + IJ.d2s(100.0 * above / total, 2) + " %"
                    : IJ.d2s(100.0 * inside / total, 2) + " %");
                setControlText(percentiles, text);
            }
            else
            {
                setControlText(percentiles, "");
            }
        }

        private void updateLabels(ImagePlus imp, ImageProcessor ip)
        {
            if (minLabel == null || maxLabel == null || enterPressed)
                return;
            double min = ip.getMinThreshold();
            double max = ip.getMaxThreshold();
            if (min == ImageProcessor.NO_THRESHOLD)
            {
                setControlText(minLabel, "");
                setControlText(maxLabel, "");
            }
            else
            {
                Calibration cal = imp.getCalibration();
                bool calibrated = cal.calibrated() && !(rawValues != null && rawValues.Checked);
                if (calibrated)
                {
                    min = cal.getCValue((int)min);
                    max = cal.getCValue((int)max);
                }
                if (((int)min == min && (int)max == max && Math.Abs(min) < 1e6 && Math.Abs(max) < 1e6) ||
                    (ip is ShortProcessor && (cal.isSigned16Bit() || !calibrated)))
                {
                    setControlText(minLabel, IJ.d2s(min, 0));
                    setControlText(maxLabel, IJ.d2s(max, 0));
                }
                else
                {
                    setControlText(minLabel, min == -1e30 ? "-1e30" : IJ.d2s(min, 3));
                    setControlText(maxLabel, max == 1e30 ? "1e30" : IJ.d2s(max, 3));
                }
            }
        }

        private void updateScrollBars()
        {
            if (minSlider == null || maxSlider == null)
                return;
            void Apply()
            {
                _updatingControls = true;
                try
                {
                    minSlider.Value = Math.Clamp((int)Math.Round(minThreshold), 0, 255);
                    maxSlider.Value = Math.Clamp((int)Math.Round(maxThreshold), 0, 255);
                }
                finally
                {
                    _updatingControls = false;
                }
            }
            if (IsHandleCreated && InvokeRequired)
                BeginInvoke((Action)Apply);
            else
                Apply();
        }

        private void setControlText(Control ctrl, string text)
        {
            if (ctrl == null) return;
            if (IsHandleCreated && InvokeRequired)
                BeginInvoke((Action)(() => ctrl.Text = text));
            else
                ctrl.Text = text;
        }

        private void adjustMinThreshold(ImageProcessor ip, double value)
        {
            minThreshold = Math.Clamp(value, 0, 255);
            if (maxThreshold < minThreshold)
                maxThreshold = minThreshold;
            updateScrollBars();
            scaleUpAndSet(ip, minThreshold, maxThreshold);
        }

        private void adjustMaxThreshold(ImageProcessor ip, int cvalue)
        {
            maxThreshold = Math.Clamp(cvalue, 0, 255);
            if (minThreshold > maxThreshold)
                minThreshold = maxThreshold;
            if (minThreshold < 0)
                minThreshold = 0;
            updateScrollBars();
            scaleUpAndSet(ip, minThreshold, maxThreshold);
        }

        private void reset(ImagePlus imp, ImageProcessor ip)
        {
            ip.resetThreshold();
            if (!noReset)
                resetMinAndMax(ip);
            ImageStatistics stats = plot.setHistogram(imp, entireStack(imp), rawValues != null && rawValues.Checked);
            if (ip.getBitDepth() != 8 && entireStack(imp) && stats != null)
                ip.setMinAndMax(stats.min, stats.max);
            updateScrollBars();
        }

        private void doSetLevels(ImagePlus imp, ImageProcessor ip)
        {
            double level1 = ip.getMinThreshold();
            double level2 = ip.getMaxThreshold();
            Calibration cal = imp.getCalibration();
            if (level1 == ImageProcessor.NO_THRESHOLD)
            {
                level1 = scaleUp(ip, defaultMinThreshold);
                level2 = scaleUp(ip, defaultMaxThreshold);
            }
            bool calibrated = cal.calibrated() && !(rawValues != null && rawValues.Checked);
            if (calibrated)
            {
                level1 = cal.getCValue(level1);
                level2 = cal.getCValue(level2);
            }
            if (setButtonPressed)
            {
                int digits = (ip is FloatProcessor) || (calibrated && !cal.isSigned16Bit()) ? Math.Max(Analyzer.getPrecision(), 4) : 0;
                GenericDialog gd = new GenericDialog("Set Threshold Levels");
                gd.addNumericField("Lower threshold level: ", level1, Math.Abs(level1) < 1e7 ? digits : -4, 10, null);
                gd.addNumericField("Upper threshold level: ", level2, Math.Abs(level2) < 1e7 ? digits : -4, 10, null);
                gd.showDialog();
                setButtonPressed = false;
                if (gd.wasCanceled())
                    return;
                level1 = gd.getNextNumber();
                level2 = gd.getNextNumber();
            }
            else
            {
                level1 = Tools.parseDouble(minLabel.Text, level1);
                level2 = Tools.parseDouble(maxLabel.Text, level2);
            }
            enterPressed = false;
            if (calibrated)
            {
                level1 = cal.getRawValue(level1);
                level2 = cal.getRawValue(level2);
            }
            if (level2 < level1)
                level2 = level1;
            resetMinAndMax(ip);
            if (imp.getStackSize() == 1)
            {
                if (level1 < ip.getMin()) level1 = ip.getMin();
                if (level2 > ip.getMax()) level2 = ip.getMax();
            }
            ip.setThreshold(level1, level2, lutColor);
            ip.setSnapshotPixels(null);
            previousImageID = 0;
            setup(imp, false);
            updateScrollBars();
        }

        private void changeState(ImagePlus imp, ImageProcessor ip)
        {
            scaleUpAndSet(ip, minThreshold, maxThreshold);
            updateScrollBars();
        }

        public void autoThreshold(ImagePlus imp)
        {
            if (imp == null) return;
            imp.getProcessor().resetThreshold();
            previousImageID = 0;
            setup(imp, true);
            updateScrollBars();
        }

        public void apply(ImagePlus imp)
        {
            if (imp == null || imp.getProcessor().getMinThreshold() == ImageProcessor.NO_THRESHOLD)
            {
                IJ.error("Thresholder", "Threshold is not set");
                return;
            }
            if (imp.getBitDepth() == 32)
            {
                YesNoCancelDialog d = new YesNoCancelDialog(null, "Thresholder",
                    "Convert to 8-bit mask or set background pixels to NaN?", "Convert to Mask", "Set to NaN");
                if (d.cancelPressed())
                    return;
                if (!d.yesPressed())
                {
                    IJ.run(imp, "NaN Background", "");
                    return;
                }
            }
            Thresholder.setMethod(method);
            Thresholder.setBackground(darkBackgroundCheckbox != null && darkBackgroundCheckbox.Checked ? "Dark" : "Light");
            WindowManager.setTempCurrentImage(imp);
            try
            {
                new Thresholder().run("mask");
            }
            finally
            {
                WindowManager.setTempCurrentImage(null);
            }
        }

        private void workerLoop()
        {
            while (!done)
            {
                lock (_sync)
                {
                    if (!doAutoAdjust && !doReset && !doApplyLut && !doStateChange && !doSet && minValue < 0 && maxValue < 0 && !done)
                        Monitor.Wait(_sync);
                }
                if (!done)
                    doUpdate();
            }
        }

        private void doUpdate()
        {
            int action;
            int min = minValue;
            int max = maxValue;
            if (doReset) { action = RESET; doReset = false; }
            else if (doAutoAdjust) { action = AUTO; doAutoAdjust = false; }
            else if (doApplyLut) { action = APPLY; doApplyLut = false; }
            else if (doStateChange) { action = STATE_CHANGE; doStateChange = false; }
            else if (doSet) { action = SET; doSet = false; }
            else if (minValue >= 0) { action = MIN_THRESHOLD; minValue = -1; }
            else if (maxValue >= 0) { action = MAX_THRESHOLD; maxValue = -1; }
            else return;

            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.beep();
                IJ.ShowStatus("No image");
                return;
            }
            ImageProcessor ip = setup(imp, false);
            if (ip == null)
            {
                imp.Unlock();
                IJ.beep();
                IJ.ShowStatus(imp.isComposite() ? "\"Composite\" mode images cannot be thresholded" : "RGB images cannot be thresholded");
                return;
            }
            switch (action)
            {
                case RESET: reset(imp, ip); break;
                case AUTO: autoThreshold(imp); break;
                case APPLY: apply(imp); break;
                case STATE_CHANGE: changeState(imp, ip); break;
                case SET: doSetLevels(imp, ip); break;
                case MIN_THRESHOLD: adjustMinThreshold(ip, min); break;
                case MAX_THRESHOLD: adjustMaxThreshold(ip, max); break;
            }
            updatePlot(ip);
            updateLabels(imp, ip);
            updatePercentiles(imp, ip);
            ip.setLutAnimation(true);
            imp.updateAndDraw();
        }

        public override void close()
        {
            instance = null;
            done = true;
            ImagePlus.removeImageListener(this);
            Prefs.set(MODE_KEY, mode);
            if (darkBackgroundCheckbox != null) Prefs.set(DARK_BACKGROUND, darkBackgroundCheckbox.Checked);
            if (noResetCheckbox != null) Prefs.set(NO_RESET, noResetCheckbox.Checked);
            if (sixteenBitCheckbox != null) Prefs.set(SIXTEEN_BIT, sixteenBitCheckbox.Checked);
            if (rawValues != null) Prefs.set(RAW_VALUES, rawValues.Checked);
            lock (_sync)
            {
                Monitor.PulseAll(_sync);
            }
            base.close();
        }

        private static int roiHashCode(Roi roi)
        {
            return roi != null ? (roi.GetHashCode() ^ roi.getBounds().GetHashCode()) : 0;
        }

        public static void update()
        {
            if (instance != null && !instance.IsDisposed)
            {
                ThresholdAdjuster ta = instance;
                ImagePlus imp = WindowManager.getCurrentImage();
                if (imp != null && ta.previousImageID == imp.getID())
                {
                    if ((imp.getCurrentSlice() != ta.previousSlice) && ta.entireStack(imp))
                        return;
                    ta.previousImageID = 0;
                    ta.setup(imp, false);
                    ta.updateScrollBars();
                }
            }
        }

        public static bool isDarkBackground()
        {
            return instance != null && instance.darkBackgroundCheckbox != null && instance.darkBackgroundCheckbox.Checked;
        }

        public static string getMethod() => method;

        public static void setMethod(string thresholdingMethod)
        {
            if (string.IsNullOrEmpty(thresholdingMethod))
                return;
            string token = thresholdingMethod;
            int spaceIdx = token.IndexOf(' ');
            if (spaceIdx > 0)
                token = token.Substring(0, spaceIdx);
            bool valid = false;
            for (int i = 0; i < methodNames.Length; i++)
            {
                if (string.Equals(methodNames[i], token, StringComparison.OrdinalIgnoreCase))
                {
                    token = methodNames[i];
                    valid = true;
                    break;
                }
            }
            if (valid)
            {
                method = token;
                if (instance != null && !instance.IsDisposed && instance.methodChoice != null)
                {
                    instance._updatingControls = true;
                    instance.methodChoice.SelectedItem = method;
                    instance._updatingControls = false;
                }
            }
        }

        public static string getMode() => modes[mode];

        public static void setMode(string tmode)
        {
            int newMode = -1;
            for (int i = 0; i < modes.Length; i++)
            {
                if (string.Equals(modes[i], tmode, StringComparison.OrdinalIgnoreCase))
                {
                    newMode = i;
                    break;
                }
            }
            if (newMode < 0)
                return;
            mode = newMode;
            if (instance != null && !instance.IsDisposed)
            {
                lock (instance._sync)
                {
                    instance.setLutColor(mode);
                    instance.doStateChange = true;
                    if (instance.modeChoice != null)
                    {
                        instance._updatingControls = true;
                        instance.modeChoice.SelectedIndex = mode;
                        instance._updatingControls = false;
                    }
                    if (instance.thread != null)
                        Monitor.Pulse(instance._sync);
                    else
                        instance.doUpdate();
                }
            }
        }

        private sealed class ThresholdPlot : Panel
        {
            private readonly double scale;
            private readonly int w;
            private readonly int h;
            private int lowerThreshold = -1;
            private int upperThreshold;

            internal ImageStatistics stats;
            private int[] histogram;
            private Color[] hColors;
            private int hmax;
            internal int mode;
            internal double stackMin, stackMax;
            private int imageID2;
            private bool entireStack2;
            private double mean2;

            public ThresholdPlot()
            {
                scale = Prefs.getGuiScale();
                if (scale <= 0) scale = 1.0;
                w = (int)Math.Round(256 * scale);
                h = (int)Math.Round(48 * scale);
                upperThreshold = (int)Math.Round(170 * scale);
                Size = new Size(w + 2, h + 2);
                MinimumSize = new Size(w + 2, h + 2);
                DoubleBuffered = true;
            }

            public ImageStatistics setHistogram(ImagePlus imp, bool entireStack, bool rawValues)
            {
                double mean = entireStack ? imp.getProcessor().getStats().mean : 0.0;
                if (entireStack && stats != null && imp.getID() == imageID2 && entireStack == entireStack2 && mean == mean2)
                    return stats;
                mean2 = mean;
                ImageProcessor ip = imp.getProcessor();
                ColorModel cm = ip.getColorModel();
                stats = null;
                if (entireStack)
                {
                    if (imp.isHyperStack())
                    {
                        ImageStack chStack = ChannelSplitter.getChannel(imp, imp.getChannel());
                        stats = new StackStatistics(new ImagePlus("", chStack));
                    }
                    else
                    {
                        stats = new StackStatistics(imp);
                    }
                }
                if (!(ip is ByteProcessor))
                {
                    if (entireStack && stats != null)
                    {
                        if (imp.getLocalCalibration().isSigned16Bit())
                        {
                            stats.min += 32768;
                            stats.max += 32768;
                        }
                        stackMin = stats.min;
                        stackMax = stats.max;
                        ip.setMinAndMax(stackMin, stackMax);
                        imp.updateAndDraw();
                    }
                    else
                    {
                        stackMin = stackMax = 0.0;
                        if (entireStack2)
                        {
                            ip.resetMinAndMax();
                            imp.updateAndDraw();
                        }
                    }
                    ip = ip.convertToByte(true);
                    ip.setColorModel(ip.getDefaultColorModel());
                }
                Roi roi = imp.getRoi();
                if (roi != null && !roi.isArea())
                    roi = null;
                ip.setRoi(roi);
                if (stats == null)
                    stats = ip.getStats();
                histogram = stats.Histogram;
                int maxCount2 = 0;
                for (int i = 0; i < stats.nBins && i < histogram.Length; i++)
                {
                    if (histogram[i] > maxCount2 && i != stats.mode)
                        maxCount2 = histogram[i];
                }
                hmax = stats.maxCount;
                if (hmax > maxCount2 * 1.5 && maxCount2 != 0)
                    hmax = (int)(maxCount2 * 1.2);

                if (cm is IndexColorModel icm && icm.getMapSize() == 256)
                {
                    byte[] r = new byte[256];
                    byte[] g = new byte[256];
                    byte[] b = new byte[256];
                    icm.getReds(r);
                    icm.getGreens(g);
                    icm.getBlues(b);
                    hColors = new Color[256];
                    const int brightnessLimit = 1800;
                    for (int i = 0; i < 256; i++)
                    {
                        int ri = r[i] & 255, gi = g[i] & 255, bi = b[i] & 255;
                        int sum = 4 * ri + 5 * gi + bi;
                        if (sum > brightnessLimit)
                        {
                            ri = (ri * brightnessLimit * 2) / (sum + brightnessLimit);
                            gi = (gi * brightnessLimit * 2) / (sum + brightnessLimit);
                            bi = (bi * brightnessLimit * 2) / (sum + brightnessLimit);
                        }
                        hColors[i] = Color.FromArgb(ri, gi, bi);
                    }
                }
                imageID2 = imp.getID();
                entireStack2 = entireStack;
                return stats;
            }

            public void setThreshold(int min, int max)
            {
                lowerThreshold = min < 0 ? -1 : (int)Math.Round(min * scale);
                upperThreshold = (int)Math.Round(max * scale);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.FillRectangle(Brushes.White, 1, 1, w, h);
                if (histogram != null && hmax > 0)
                {
                    double scale2 = w / 256.0;
                    for (int i = 0; i < 256 && i < histogram.Length; i++)
                    {
                        Color col = hColors != null ? hColors[i] : Color.Gray;
                        int x = 1 + (int)(i * scale2);
                        int barH = Math.Min(h, (h * histogram[i] + hmax - 1) / hmax);
                        using (var pen = new Pen(col))
                            g.DrawLine(pen, x, h, x, h - barH);
                    }
                }
                g.DrawRectangle(Pens.Black, 0, 0, w + 1, h + 1);
                if (lowerThreshold == -1)
                    return;
                if (mode == OVER_UNDER)
                {
                    g.DrawRectangle(Pens.Blue, 0, 0, lowerThreshold, h + 1);
                    g.DrawRectangle(Pens.Green, upperThreshold + 2, 0, Math.Max(0, w - upperThreshold - 1), h + 1);
                    return;
                }
                Pen overlayPen = mode == RED ? Pens.Red : Pens.Black;
                g.DrawRectangle(overlayPen, lowerThreshold + 1, 0, Math.Max(0, upperThreshold - lowerThreshold), h + 1);
            }
        }
    }
}
