#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/15 18:25:51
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
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin.Frame
{
    /// <summary>
    /// This plugin implements the Brightness/Contrast, Window/level and
    /// Color Balance commands, all in the Image/Adjust sub-menu. It
    /// allows the user to interactively adjust the brightness  and
    /// contrast of the active image. It is multi-threaded to
    /// provide a more  responsive user interface.
    /// </summary>
    public class ContrastAdjuster:PlugInDialog
    {
        public const string LOC_KEY = "b&c.loc";
        public static string[] sixteenBitRanges = new string[] {"Automatic", "8-bit (0-255)", "10-bit (0-1023)",
            "12-bit (0-4095)", "14-bit (0-16383)", "15-bit (0-32767)", "16-bit (0-65535)"};
        const int AUTO_THRESHOLD = 5000;
        
        Thread thread;
        private static ContrastAdjuster instance;
        int minSliderValue = -1, maxSliderValue = -1, brightnessValue = -1, contrastValue = -1;
        int sliderRange = 256;
        bool doAutoAdjust, doReset, doSet, doApplyLut;

        int previousImageID;
        int previousType;
        int previousSlice = 1;
        ImageK ij;
        double min, max;
        double previousMin, previousMax;
        double defaultMin, defaultMax;
        int contrast, brightness;
        bool RGBImage;

        bool done;
        int autoThreshold;

        bool windowLevel, balance;

        int channels = 7; // RGB

        private string blankLabel8 = "--------";
        private string blankLabel12 = "------------";
        private double scale = Prefs.getGuiScale();
        private int digits;


        private ContrastPlot _plot = new ContrastPlot();
        private Panel PlotPanel;
        private TrackBar MinSlider;
        private Label label1;
        private Label label2;
        private TrackBar MaxSlider;
        private Label label3;
        private TrackBar BrightnessSlider;
        private Label label4;
        private TrackBar ContrastSlider;
        private Button AutoB;
        private Button ResetB;
        private Button SetB;
        private Button ApplyB;
        private Label MinLabel;
        private Label MaxLabel;
        static readonly object _locker = new object();
        private volatile bool _updatingScrollBars;

        public ContrastAdjuster()
        {
            InitializeComponent();
            Text = "B&C";
        }


        public override void run(string arg)
        {
            arg ??= "";
            windowLevel = arg.Equals("wl");
            balance = arg.Equals("balance");
            if (windowLevel)
                Text = "W&L";
            else if (balance)
            {
                Text = "Color";
                channels = 4;
            }

            if (instance != null && !instance.IsDisposed)
            {
                if (!instance.Text.Equals(Text))
                {
                    ContrastAdjuster ca = instance;
                    // Prefs.saveLocation(LOC_KEY, ca.getLocation());
                    ca.Close();
                }
                else
                {
                    instance.BringToFront();
                    return;
                }
            }
            instance = this;
            // IJ.register(ContrastAdjuster.class);
            WindowManager.addWindow(this);

            ij = IJ.GetInstance();

            if (!PlotPanel.Controls.Contains(_plot))
                PlotPanel.Controls.Add(_plot);

            Show();
            setup();

            thread = new Thread(Run)
            {
                Name = "ContrastAdjuster",
                IsBackground = true
            };
            thread.Start();
        }

        private void InitializeComponent()
        {
            this.PlotPanel = new System.Windows.Forms.Panel();
            this.MinSlider = new System.Windows.Forms.TrackBar();
            this.label1 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.MaxSlider = new System.Windows.Forms.TrackBar();
            this.label3 = new System.Windows.Forms.Label();
            this.BrightnessSlider = new System.Windows.Forms.TrackBar();
            this.label4 = new System.Windows.Forms.Label();
            this.ContrastSlider = new System.Windows.Forms.TrackBar();
            this.AutoB = new System.Windows.Forms.Button();
            this.ResetB = new System.Windows.Forms.Button();
            this.SetB = new System.Windows.Forms.Button();
            this.ApplyB = new System.Windows.Forms.Button();
            this.MinLabel = new System.Windows.Forms.Label();
            this.MaxLabel = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.MinSlider)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.MaxSlider)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.BrightnessSlider)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.ContrastSlider)).BeginInit();
            this.SuspendLayout();
            // 
            // PlotPanel
            // 
            this.PlotPanel.Location = new System.Drawing.Point(12, 12);
            this.PlotPanel.Name = "PlotPanel";
            this.PlotPanel.Size = new System.Drawing.Size(131, 72);
            this.PlotPanel.TabIndex = 0;
            // 
            // MinSlider
            // 
            this.MinSlider.Location = new System.Drawing.Point(11, 104);
            this.MinSlider.Minimum = 0;
            this.MinSlider.Maximum = this.sliderRange;
            this.MinSlider.Name = "MinSlider";
            this.MinSlider.Size = new System.Drawing.Size(131, 45);
            this.MinSlider.TabIndex = 1;
            this.MinSlider.TickStyle = System.Windows.Forms.TickStyle.None;
            this.MinSlider.Scroll += new System.EventHandler(this.SliderScrolled);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(61, 123);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(62, 17);
            this.label1.TabIndex = 2;
            this.label1.Text = "Minimum";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(61, 162);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(65, 17);
            this.label2.TabIndex = 4;
            this.label2.Text = "Maximum";
            // 
            // MaxSlider
            // 
            this.MaxSlider.Location = new System.Drawing.Point(11, 143);
            this.MaxSlider.Minimum = 0;
            this.MaxSlider.Maximum = this.sliderRange;
            this.MaxSlider.Name = "MaxSlider";
            this.MaxSlider.Size = new System.Drawing.Size(131, 45);
            this.MaxSlider.TabIndex = 3;
            this.MaxSlider.TickStyle = System.Windows.Forms.TickStyle.None;
            this.MaxSlider.Scroll += new System.EventHandler(this.SliderScrolled);
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(61, 201);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(69, 17);
            this.label3.TabIndex = 6;
            this.label3.Text = "Brightness";
            // 
            // BrightnessSlider
            // 
            this.BrightnessSlider.Location = new System.Drawing.Point(11, 182);
            this.BrightnessSlider.Minimum = 0;
            this.BrightnessSlider.Maximum = this.sliderRange;
            this.BrightnessSlider.Name = "BrightnessSlider";
            this.BrightnessSlider.Size = new System.Drawing.Size(131, 45);
            this.BrightnessSlider.TabIndex = 5;
            this.BrightnessSlider.TickStyle = System.Windows.Forms.TickStyle.None;
            this.BrightnessSlider.Scroll += new System.EventHandler(this.SliderScrolled);
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(61, 240);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(57, 17);
            this.label4.TabIndex = 8;
            this.label4.Text = "Contrast";
            // 
            // ContrastSlider
            // 
            this.ContrastSlider.Location = new System.Drawing.Point(11, 221);
            this.ContrastSlider.Minimum = 0;
            this.ContrastSlider.Maximum = this.sliderRange;
            this.ContrastSlider.Name = "ContrastSlider";
            this.ContrastSlider.Size = new System.Drawing.Size(131, 45);
            this.ContrastSlider.TabIndex = 7;
            this.ContrastSlider.TickStyle = System.Windows.Forms.TickStyle.None;
            this.ContrastSlider.Scroll += new System.EventHandler(this.SliderScrolled);
            // 
            // AutoB
            // 
            this.AutoB.Location = new System.Drawing.Point(3, 269);
            this.AutoB.Name = "AutoB";
            this.AutoB.Size = new System.Drawing.Size(75, 23);
            this.AutoB.TabIndex = 9;
            this.AutoB.Text = "Auto";
            this.AutoB.UseVisualStyleBackColor = true;
            this.AutoB.Click += new System.EventHandler(this.ActionPerformed);
            // 
            // ResetB
            // 
            this.ResetB.Location = new System.Drawing.Point(79, 269);
            this.ResetB.Name = "ResetB";
            this.ResetB.Size = new System.Drawing.Size(75, 23);
            this.ResetB.TabIndex = 10;
            this.ResetB.Text = "Reset";
            this.ResetB.UseVisualStyleBackColor = true;
            this.ResetB.Click += new System.EventHandler(this.ActionPerformed);
            // 
            // SetB
            // 
            this.SetB.Location = new System.Drawing.Point(3, 295);
            this.SetB.Name = "SetB";
            this.SetB.Size = new System.Drawing.Size(75, 23);
            this.SetB.TabIndex = 11;
            this.SetB.Text = "Set";
            this.SetB.UseVisualStyleBackColor = true;
            this.SetB.Click += new System.EventHandler(this.ActionPerformed);
            // 
            // ApplyB
            // 
            this.ApplyB.Location = new System.Drawing.Point(79, 295);
            this.ApplyB.Name = "ApplyB";
            this.ApplyB.Size = new System.Drawing.Size(75, 23);
            this.ApplyB.TabIndex = 12;
            this.ApplyB.Text = "Apply";
            this.ApplyB.UseVisualStyleBackColor = true;
            this.ApplyB.Click += new System.EventHandler(this.ActionPerformed);
            // 
            // MinLabel
            // 
            this.MinLabel.AutoSize = true;
            this.MinLabel.Location = new System.Drawing.Point(12, 87);
            this.MinLabel.Name = "MinLabel";
            this.MinLabel.Size = new System.Drawing.Size(18, 17);
            this.MinLabel.TabIndex = 13;
            this.MinLabel.Text = "--";
            // 
            // MaxLabel
            // 
            this.MaxLabel.AutoSize = true;
            this.MaxLabel.Location = new System.Drawing.Point(94, 87);
            this.MaxLabel.Name = "MaxLabel";
            this.MaxLabel.Size = new System.Drawing.Size(18, 17);
            this.MaxLabel.TabIndex = 13;
            this.MaxLabel.Text = "--";
            // 
            // ContrastAdjuster
            // 
            this.ClientSize = new System.Drawing.Size(156, 321);
            this.Controls.Add(this.MaxLabel);
            this.Controls.Add(this.ApplyB);
            this.Controls.Add(this.MinLabel);
            this.Controls.Add(this.SetB);
            this.Controls.Add(this.ResetB);
            this.Controls.Add(this.AutoB);
            this.Controls.Add(this.label4);
            this.Controls.Add(this.ContrastSlider);
            this.Controls.Add(this.label3);
            this.Controls.Add(this.BrightnessSlider);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.MaxSlider);
            this.Controls.Add(this.label1);
            this.Controls.Add(this.MinSlider);
            this.Controls.Add(this.PlotPanel);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "ContrastAdjuster";
            ((System.ComponentModel.ISupportInitialize)(this.MinSlider)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.MaxSlider)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.BrightnessSlider)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.ContrastSlider)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }


        void setup()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
            {
                if (imp.getType() == ImagePlus.COLOR_RGB && imp.isLocked())
                    return;
                setup(imp);
                updatePlot();
                updateLabels(imp);
                imp.updateAndDraw();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (instance == this)
                instance = null;
            done = true;
            // Prefs.saveLocation(LOC_KEY, getLocation());
            lock(_locker) {
                Monitor.PulseAll(_locker);
            }
        }

        private void SliderScrolled(object sender, EventArgs e)
        {
            if (_updatingScrollBars)
                return;
            if (sender == MinSlider)
                minSliderValue = MinSlider.Value;
            else if (sender == MaxSlider)
                maxSliderValue = MaxSlider.Value;
            else if (sender == ContrastSlider)
                contrastValue = ContrastSlider.Value;
            else if (sender == BrightnessSlider)
                brightnessValue = BrightnessSlider.Value;

            lock (_locker)
            {
                Monitor.Pulse(_locker);
            }
        }

        private void ActionPerformed(object sender, EventArgs e)
        {
            Button b = (Button)sender;
            if (b == ResetB)
            {
                doReset = true;
            }
            else if (b == AutoB)
                doAutoAdjust = true;
            else if (b == SetB)
                doSet = true;
            else if (b == ApplyB)
                doApplyLut = true;

            lock (_locker)
            {
                Monitor.Pulse(_locker);
            }
            
        }

        ImageProcessor setup(ImagePlus imp)
        {
            Roi roi = imp.getRoi();
            if (roi != null) roi.endPaste();
            ImageProcessor ip = imp.getProcessor();
            int type = imp.getType();
            int slice = imp.getCurrentSlice();
            RGBImage = type == ImagePlus.COLOR_RGB;
            if (imp.getID() != previousImageID || type != previousType || slice != previousSlice)
                setupNewImage(imp, ip);
            previousImageID = imp.getID();
            previousType = type;
            previousSlice = slice;
            return ip;
        }


        void setupNewImage(ImagePlus imp, ImageProcessor ip)
        {
            Undo.reset();
            previousMin = min;
            previousMax = max;
            bool newRGBImage = RGBImage && !((ColorProcessor)ip).caSnapshot();
            if (newRGBImage)
            {
                ip.snapshot();
                ((ColorProcessor)ip).caSnapshot(true);
            }
            double min2 = imp.getDisplayRangeMin();
            double max2 = imp.getDisplayRangeMax();
            if (newRGBImage)
            {
                min2 = 0.0;
                max2 = 255.0;
            }
            int bitDepth = imp.getBitDepth();
            if (bitDepth == 16 || bitDepth == 32)
            {
                Roi roi = imp.getRoi();
                imp.deleteRoi();
                ImageStatistics stats = imp.getRawStatistics();
                defaultMin = stats.min;
                defaultMax = stats.max;
                imp.setRoi(roi);
            }
            else
            {
                defaultMin = 0;
                defaultMax = 255;
            }
            setMinAndMax(imp, min2, max2);
            min = imp.getDisplayRangeMin();
            max = imp.getDisplayRangeMax();
            _plot.defaultMin = defaultMin;
            _plot.defaultMax = defaultMax;
            double valueRangeD = defaultMax - defaultMin;
            int valueRange = (valueRangeD > 0 && valueRangeD < int.MaxValue) ? (int)valueRangeD : 0;
            int newSliderRange = valueRange;
            if (newSliderRange > 640 && newSliderRange < 1280)
                newSliderRange /= 2;
            else if (newSliderRange >= 1280)
                newSliderRange /= 5;
            if (newSliderRange < 256) newSliderRange = 256;
            if (newSliderRange > 1024) newSliderRange = 1024;
            double displayRange = max - min;
            if (valueRange >= 1280 && valueRange != 0 && displayRange / valueRange < 0.25)
                newSliderRange = (int)(newSliderRange * 1.6666);
            if (newSliderRange != sliderRange)
            {
                sliderRange = newSliderRange;
                this.SafeInvoke(()=>
                {
                    updateScrollBars(null, true);
                });
                
            }
            else
            {
                this.SafeInvoke(() =>
                {
                    updateScrollBars(null, false);
                });
            }

            if (balance)
            {
                //todo:
            }
            if (!doReset)
                plotHistogram(imp);
            autoThreshold = 0;
            // if (imp.isComposite())
            //     IJ.setKeyUp(KeyEvent.VK_SHIFT);
        }

        const int RESET = 0, AUTO = 1, SET = 2, APPLY = 3, THRESHOLD = 4, MIN = 5, MAX = 6,
            BRIGHTNESS = 7, CONTRAST = 8, UPDATE = 9;

        private void Run()
        {
            while (!done)
            {
                lock(_locker) {
                    if (done) break;
                    try
                    {
                        Monitor.Wait(_locker);
                    }
                    catch (ThreadInterruptedException)
                    {
                    }
                }
                if (done) break;
                try
                {
                    doUpdate();
                }
                catch (Exception ex)
                {
                    IJ.log("ContrastAdjuster: " + ex);
                }
            }
        }

        void doUpdate()
        {
            ImagePlus imp;
            ImageProcessor ip;
            int action;
            int minvalue = minSliderValue;
            int maxvalue = maxSliderValue;
            int bvalue = brightnessValue;
            int cvalue = contrastValue;
            if (doReset) action = RESET;
            else if (doAutoAdjust) action = AUTO;
            else if (doSet) action = SET;
            else if (doApplyLut) action = APPLY;
            else if (minSliderValue >= 0) action = MIN;
            else if (maxSliderValue >= 0) action = MAX;
            else if (brightnessValue >= 0) action = BRIGHTNESS;
            else if (contrastValue >= 0) action = CONTRAST;
            else return;
            minSliderValue = maxSliderValue = brightnessValue = contrastValue = -1;
            doReset = doAutoAdjust = doSet = doApplyLut = false;
            imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.beep();
                IJ.ShowStatus("No image");
                return;
            }
            else if (imp.getOverlay() != null && imp.getOverlay().isCalibrationBar())
            {
                IJ.beep();
                IJ.ShowStatus("Has calibration bar");
                return;
            }
            ip = imp.getProcessor();
            if (RGBImage && !imp.Lock()) {
                imp = null;
                return;
            }
            try
            {
                switch (action)
                {
                    case RESET:
                        reset(imp, ip);
                        if (Recorder.OnRecord)
                        {
                            Recorder.record("resetMinAndMax");
                        }
                        break;
                    case AUTO:
                        autoAdjust(imp, ip);
                        break;
                    case SET:
                        if (windowLevel) setWindowLevel(imp, ip);
                        else setMinAndMax(imp, ip);
                        break;
                    case APPLY:
                        apply(imp, ip);
                        break;
                    case MIN:
                        adjustMin(imp, ip, minvalue);
                        break;
                    case MAX:
                        adjustMax(imp, ip, maxvalue);
                        break;
                    case BRIGHTNESS:
                        adjustBrightness(imp, ip, bvalue);
                        break;
                    case CONTRAST:
                        adjustContrast(imp, ip, cvalue);
                        break;
                }

                this.SafeInvoke(() =>
                {
                    if (done || IsDisposed)
                        return;
                    updatePlot();
                    updateLabels(imp);

                    if ((IJ.shiftKeyDown() || (balance && channels == 7)) && imp.isComposite())
                        ((CompositeImage)imp).updateAllChannelsAndDraw();
                    else
                        imp.updateChannelAndDraw();
                });
            }
            finally
            {
                if (RGBImage && imp != null)
                    imp.Unlock();
            }
        }

        void plotHistogram(ImagePlus imp)
        {
            ImageStatistics stats = null;
            if (balance && (channels == 4 || channels == 2 || channels == 1) && imp.getType() == ImagePlus.COLOR_RGB)
            {
                int w = imp.getWidth();
                int h = imp.getHeight();
                byte[] r = new byte[w * h];
                byte[] g = new byte[w * h];
                byte[] b = new byte[w * h];
                ((ColorProcessor)imp.getProcessor()).getRGB(r, g, b);
                byte[] pixels = null;
                if (channels == 4)
                    pixels = r;
                else if (channels == 2)
                    pixels = g;
                else if (channels == 1)
                    pixels = b;
                ImageProcessor ip = new ByteProcessor(w, h, pixels, null);
                stats = ImageStatistics.getStatistics(ip, 0, imp.getCalibration());
            }
            else
            {
                int range = imp.getType() == ImagePlus.GRAY16 ? ImagePlus.getDefault16bitRange() : 0;
                if (range != 0 && imp.getProcessor().getMax() == Math.Pow(2, range) - 1 && !(imp.getCalibration().isSigned16Bit()))
                {
                    ImagePlus imp2 = new ImagePlus("Temp", imp.getProcessor());
                    stats = new StackStatistics(imp2, 256, 0, Math.Pow(2, range));
                }
                else
                {
                    stats = imp.getStatistics();
                }

            }
            Color color = Color.Gray;
            if (imp.isComposite() && !(balance && channels == 7))
                color = ((CompositeImage)imp).getChannelColor();

            _plot.setHistogram(stats, color);
        }


        void setMinAndMax(ImagePlus imp, double min, double max)
        {
            bool rgb = imp.getType() == ImagePlus.COLOR_RGB;
            if (channels != 7 && rgb)
                imp.setDisplayRange(min, max, channels);
            else
                imp.setDisplayRange(min, max);
            if (rgb)
                plotHistogram(imp);
        }

        void updatePlot()
        {
            if (_plot == null || _plot.IsDisposed)
                return;
            _plot.min = min;
            _plot.max = max;
            _plot.Refresh();
        }

        void updateLabels(ImagePlus imp)
        {
            double min = imp.getDisplayRangeMin();
            double max = imp.getDisplayRangeMax();
            int type = imp.getType();
            Calibration cal = imp.getCalibration();
            bool realValue = type == ImagePlus.GRAY32;
            if (cal.calibrated())
            {
                min = cal.getCValue((int)min);
                max = cal.getCValue((int)max);
                realValue = true;
            }
            if (windowLevel)
            {
                digits = realValue ? 3 : 0;
            }
            else
            {
                if (MinLabel == null || MaxLabel == null || MinLabel.IsDisposed || MaxLabel.IsDisposed)
                    return;
                digits = realValue ? 4 : 0;
                if (realValue)
                {
                    double s = min < 0 || max < 0 ? 0.1 : 1.0;
                    double amin = Math.Abs(min);
                    double amax = Math.Abs(max);
                    if (amin > 99.0 * s || amax > 99.0 * s) digits = 3;
                    if (amin > 999.0 * s || amax > 999.0 * s) digits = 2;
                    if (amin > 9999.0 * s || amax > 9999.0 * s) digits = 1;
                    if (amin > 99999.0 * s || amax > 99999.0 * s) digits = 0;
                    if (amin > 9999999.0 * s || amax > 9999999.0 * s) digits = -2;
                    if ((amin > 0 && amin < 0.001) || (amax > 0 && amax < 0.001)) digits = -2;
                }
                string minText = (double.IsNaN(min) || double.IsInfinity(min)) ? blankLabel8 : IJ.d2s(min, min == 0.0 ? 0 : digits);
                string minString = minText + blankLabel8;
                MinLabel.Text = minString.Substring(0, blankLabel8.Length);
                string maxText = (double.IsNaN(max) || double.IsInfinity(max)) ? blankLabel8 : IJ.d2s(max, digits);
                string maxString = blankLabel8 + maxText;
                maxString = maxString.Substring(maxString.Length - blankLabel8.Length, blankLabel8.Length);
                MaxLabel.Text = maxString;
            }
        }

        void SetTrackBar(TrackBar tb, int value, bool newRange)
        {
            if (tb == null || tb.IsDisposed)
                return;
            int maxRange = Math.Max(1, sliderRange);
            if (newRange || tb.Minimum != 0 || tb.Maximum != maxRange)
            {
                tb.Minimum = 0;
                tb.Maximum = maxRange;
            }
            tb.Value = Math.Clamp(value, tb.Minimum, tb.Maximum);
        }

        void updateScrollBars(TrackBar sb, bool newRange)
        {
            _updatingScrollBars = true;
            try
            {
                double range = defaultMax - defaultMin;
                double displaySpan = max - min;
                if (sb == null || sb != ContrastSlider)
                {
                    if (range <= 0.0 || double.IsNaN(range) || double.IsInfinity(range))
                    {
                        contrast = sliderRange / 2;
                    }
                    else if (displaySpan <= 0.0 || double.IsNaN(displaySpan) || double.IsInfinity(displaySpan))
                    {
                        contrast = sliderRange;
                    }
                    else
                    {
                        double mid = sliderRange / 2.0;
                        double c = (range / displaySpan) * mid;
                        if (c > mid)
                            c = sliderRange - (displaySpan / range) * mid;
                        contrast = (double.IsNaN(c) || double.IsInfinity(c))
                            ? sliderRange / 2
                            : Math.Clamp((int)c, 0, sliderRange);
                    }
                    SetTrackBar(ContrastSlider, contrast, newRange);
                }
                if (sb == null || sb != BrightnessSlider)
                {
                    if (range <= 0.0 || double.IsNaN(range) || double.IsInfinity(range))
                    {
                        brightness = sliderRange / 2;
                    }
                    else
                    {
                        double level = min + displaySpan / 2.0;
                        double normalizedLevel = 1.0 - (level - defaultMin) / range;
                        double b = normalizedLevel * sliderRange;
                        brightness = (double.IsNaN(b) || double.IsInfinity(b))
                            ? sliderRange / 2
                            : Math.Clamp((int)b, 0, sliderRange);
                    }
                    SetTrackBar(BrightnessSlider, brightness, newRange);
                }
                if (MinSlider != null && (sb == null || sb != MinSlider))
                    SetTrackBar(MinSlider, scaleDown(min), newRange);
                if (MaxSlider != null && (sb == null || sb != MaxSlider))
                    SetTrackBar(MaxSlider, scaleDown(max), newRange);
            }
            finally
            {
                _updatingScrollBars = false;
            }
        }

        int scaleDown(double v)
        {
            if (defaultMax <= defaultMin || double.IsNaN(v) || double.IsInfinity(v))
                return 0;
            if (v < defaultMin) v = defaultMin;
            if (v > defaultMax) v = defaultMax;
            return Math.Clamp((int)((v - defaultMin) * (sliderRange - 1.0) / (defaultMax - defaultMin)), 0, sliderRange);
        }

        /** Restore image outside non-rectangular roi. */
        void doMasking(ImagePlus imp, ImageProcessor ip)
        {
            ImageProcessor mask = imp.getMask();
            if (mask != null)
            {
                Rectangle r = ip.getRoi();
                if (mask.getWidth() != r.Width || mask.getHeight() != r.Height)
                {
                    ip.setRoi(imp.getRoi());
                    mask = ip.getMask();
                }
                ip.reset(mask);
            }
        }

        void setThreshold(ImageProcessor ip)
        {
            if (!(ip is ByteProcessor))
                return;
            if (((ByteProcessor)ip).isInvertedLut())
                ip.setThreshold(max, 255, ImageProcessor.NO_LUT_UPDATE);
            else
                ip.setThreshold(0, max, ImageProcessor.NO_LUT_UPDATE);
        }

        private void resetRGB(ImageProcessor ip)
        {
            if (!(ip is ColorProcessor))
                return;
            if (ip.getMin() == 0 && ip.getMax() == 255 && !((ColorProcessor)ip).caSnapshot())
            {
                ip.snapshot();
                ((ColorProcessor)ip).caSnapshot(true);
            }
        }

        void adjustMin(ImagePlus imp, ImageProcessor ip, double minvalue)
        {
            resetRGB(ip);
            min = defaultMin + minvalue * (defaultMax - defaultMin) / Math.Max(1.0, sliderRange - 1.0);
            if (max > defaultMax)
                max = defaultMax;
            if (min > max)
                max = min;
            setMinAndMax(imp, min, max);
            if (min == max)
                setThreshold(ip);
            if (RGBImage) doMasking(imp, ip);
            this.SafeInvoke(() => updateScrollBars(MinSlider, false));
        }

        void adjustMax(ImagePlus imp, ImageProcessor ip, double maxvalue)
        {
            resetRGB(ip);
            max = defaultMin + maxvalue * (defaultMax - defaultMin) / Math.Max(1.0, sliderRange - 1.0);
            if (min < defaultMin)
                min = defaultMin;
            if (max < min)
                min = max;
            setMinAndMax(imp, min, max);
            if (min == max)
                setThreshold(ip);
            if (RGBImage) doMasking(imp, ip);
            this.SafeInvoke(() => updateScrollBars(MaxSlider, false));
        }

        void adjustBrightness(ImagePlus imp, ImageProcessor ip, double bvalue)
        {
            double center = defaultMin + (defaultMax - defaultMin) * ((sliderRange - bvalue) / Math.Max(1.0, sliderRange));
            double width = max - min;
            min = center - width / 2.0;
            max = center + width / 2.0;
            setMinAndMax(imp, min, max);
            if (min == max)
                setThreshold(ip);
            if (RGBImage) doMasking(imp, ip);
            this.SafeInvoke(() => updateScrollBars(BrightnessSlider, false));
        }

        void adjustContrast(ImagePlus imp, ImageProcessor ip, int cvalue)
        {
            double slope;
            double center = min + (max - min) / 2.0;
            double range = defaultMax - defaultMin;
            double mid = sliderRange / 2.0;
            if (cvalue <= mid)
                slope = cvalue / mid;
            else
                slope = mid / Math.Max(1.0, sliderRange - cvalue);
            if (slope > 0.0 && range > 0.0)
            {
                min = center - (0.5 * range) / slope;
                max = center + (0.5 * range) / slope;
            }
            setMinAndMax(imp, min, max);
            if (RGBImage) doMasking(imp, ip);
            this.SafeInvoke(() => updateScrollBars(ContrastSlider, false));
        }

        void setMinAndMax(ImagePlus imp, ImageProcessor ip)
        {
            min = imp.getDisplayRangeMin();
            max = imp.getDisplayRangeMax();
            Calibration cal = imp.getCalibration();
            double minValue = cal.getCValue(min);
            double maxValue = cal.getCValue(max);
            int channelsCount = imp.getNChannels();
            bool canceled = false;
            int rangeIndex = 0;
            bool propagateFlag = false;
            bool allChannels = false;

            this.SafeInvoke(() =>
            {
                GenericDialog gd = new GenericDialog("Set Display Range");
                gd.addNumericField("Minimum displayed value: ", minValue, digits, 9, "");
                gd.addNumericField("Maximum displayed value: ", maxValue, digits, 9, "");
                gd.addChoice("Unsigned 16-bit range:", sixteenBitRanges, sixteenBitRanges[get16bitRangeIndex()]);
                string label = "Propagate to all other ";
                label = imp.isComposite() ? label + channelsCount + " channel images" : label + "open images";
                gd.addCheckbox(label, false);
                if (imp.isComposite() && channelsCount > 1)
                {
                    label = "Propagate to the other ";
                    label = channelsCount == 2 ? label + "channel of this image" : label + (channelsCount - 1) + " channels of this image";
                    gd.addCheckbox(label, allChannels);
                }
                gd.showDialog();
                if (gd.wasCanceled())
                {
                    canceled = true;
                    return;
                }
                minValue = gd.getNextNumber();
                maxValue = gd.getNextNumber();
                rangeIndex = gd.getNextChoiceIndex();
                propagateFlag = gd.getNextBoolean();
                if (imp.isComposite() && channelsCount > 1)
                    allChannels = gd.getNextBoolean();
            });

            if (canceled)
                return;

            minValue = cal.getRawValue(minValue);
            maxValue = cal.getRawValue(maxValue);
            int range1 = ImagePlus.getDefault16bitRange();
            int range2 = set16bitRange(rangeIndex);
            if (range1 != range2 && imp.getType() == ImagePlus.GRAY16 && !cal.isSigned16Bit())
            {
                reset(imp, ip);
                minValue = imp.getDisplayRangeMin();
                maxValue = imp.getDisplayRangeMax();
            }
            if (maxValue >= minValue)
            {
                min = minValue;
                max = maxValue;
                setMinAndMax(imp, min, max);
                this.SafeInvoke(() => updateScrollBars(null, false));
                if (RGBImage) doMasking(imp, ip);
                if (allChannels)
                {
                    int channel = imp.getChannel();
                    for (int c = 1; c <= channelsCount; c++)
                    {
                        imp.setPositionWithoutUpdate(c, imp.getSlice(), imp.getFrame());
                        imp.setDisplayRange(min, max);
                    }
                    ((CompositeImage)imp).reset();
                    imp.setPosition(channel, imp.getSlice(), imp.getFrame());
                }
                if (propagateFlag)
                    propagate(imp);
                if (Recorder.OnRecord)
                {
                    if (imp.getBitDepth() == 32)
                        recordSetMinAndMax(min, max);
                    else
                    {
                        int imin = (int)min;
                        int imax = (int)max;
                        if (cal.isSigned16Bit())
                        {
                            imin = (int)cal.getCValue(imin);
                            imax = (int)cal.getCValue(imax);
                        }
                        recordSetMinAndMax(imin, imax);
                    }
                }
            }
        }

        void setWindowLevel(ImagePlus imp, ImageProcessor ip)
        {
            min = imp.getDisplayRangeMin();
            max = imp.getDisplayRangeMax();
            Calibration cal = imp.getCalibration();
            double minValue = cal.getCValue(min);
            double maxValue = cal.getCValue(max);
            double windowValue = maxValue - minValue;
            double levelValue = minValue + windowValue / 2.0;
            bool canceled = false;
            bool propagateFlag = false;

            this.SafeInvoke(() =>
            {
                GenericDialog gd = new GenericDialog("Set W&L");
                gd.addNumericField("Window Center (Level): ", levelValue, digits, 9, "");
                gd.addNumericField("Window Width: ", windowValue, digits, 9, "");
                gd.addCheckbox("Propagate to all open images", false);
                gd.showDialog();
                if (gd.wasCanceled())
                {
                    canceled = true;
                    return;
                }
                levelValue = gd.getNextNumber();
                windowValue = gd.getNextNumber();
                propagateFlag = gd.getNextBoolean();
            });

            if (canceled)
                return;

            minValue = levelValue - (windowValue / 2.0);
            maxValue = levelValue + (windowValue / 2.0);
            minValue = cal.getRawValue(minValue);
            maxValue = cal.getRawValue(maxValue);
            if (maxValue >= minValue)
            {
                min = minValue;
                max = maxValue;
                setMinAndMax(imp, minValue, maxValue);
                this.SafeInvoke(() => updateScrollBars(null, false));
                if (RGBImage) doMasking(imp, ip);
                if (propagateFlag)
                    propagate(imp);
                if (Recorder.OnRecord)
                {
                    if (imp.getBitDepth() == 32)
                        recordSetMinAndMax(min, max);
                    else
                    {
                        int imin = (int)min;
                        int imax = (int)max;
                        if (cal.isSigned16Bit())
                        {
                            imin = (int)cal.getCValue(imin);
                            imax = (int)cal.getCValue(imax);
                        }
                        recordSetMinAndMax(imin, imax);
                    }
                }
            }
        }

        private void propagate(ImagePlus img)
        {
            if (img.getBitDepth() == 24)
            {
                this.SafeInvoke(() =>
                {
                    IJ.showMessage("Contrast Adjuster",
                        "Propagation of RGB images not supported. As a work-around,\nconvert images to multi-channel composite color.");
                });
                return;
            }
            int[] list = WindowManager.getIDList();
            if (list == null) return;
            int nImages = list.Length;
            if (nImages <= 1) return;
            ImageProcessor ip = img.getProcessor();
            double minVal = ip.getMin();
            double maxVal = ip.getMax();
            int depth = img.getBitDepth();
            if (depth == 24) return;
            int id = img.getID();
            if (img.isComposite())
            {
                int nChannels = img.getNChannels();
                for (int i = 0; i < nImages; i++)
                {
                    ImagePlus img2 = WindowManager.getImage(list[i]);
                    if (img2 == null) continue;
                    if (img2.isComposite() && img2.getBitDepth() == depth && img2.getID() != id
                        && img2.getNChannels() == nChannels && img2.getWindow() != null)
                    {
                        int channel = img2.getChannel();
                        for (int c = 1; c <= nChannels; c++)
                        {
                            LUT lut = ((CompositeImage)img).getChannelLut(c);
                            img2.setPosition(c, img2.getSlice(), img2.getFrame());
                            img2.setDisplayRange(lut.min, lut.max);
                            img2.updateAndDraw();
                        }
                        img2.setPosition(channel, img2.getSlice(), img2.getFrame());
                    }
                }
            }
            else
            {
                for (int i = 0; i < nImages; i++)
                {
                    ImagePlus img2 = WindowManager.getImage(list[i]);
                    if (img2 != null && img2.getBitDepth() == depth && img2.getID() != id
                        && img2.getNChannels() == 1 && img2.getWindow() != null)
                    {
                        ImageProcessor ip2 = img2.getProcessor();
                        ip2.setMinAndMax(minVal, maxVal);
                        img2.updateAndDraw();
                    }
                }
            }
        }

        void apply(ImagePlus imp, ImageProcessor ip)
        {
            if (balance && imp.isComposite())
                return;
            int bitDepth = imp.getBitDepth();
            if ((bitDepth == 8 || bitDepth == 16) && !IJ.isMacro())
            {
                bool confirmed = true;
                this.SafeInvoke(() =>
                {
                    string msg = "WARNING: the pixel values will\nchange if you click \"OK\".";
                    confirmed = IJ.showMessageWithCancel("Apply Lookup Table?", msg);
                });
                if (!confirmed)
                    return;
            }
            if (RGBImage)
                imp.Unlock();
            if (!imp.Lock())
                return;
            try
            {
                if (RGBImage)
                {
                    if (imp.getStackSize() > 1)
                        applyRGBStack(imp);
                    else
                        applyRGB(imp, ip);
                    return;
                }
                if (bitDepth == 32)
                {
                    IJ.beep();
                    IJ.error("\"Apply\" does not work with 32-bit images");
                    return;
                }
                int range = 256;
                if (bitDepth == 16)
                {
                    range = 65536;
                    int defaultRange = ImagePlus.getDefault16bitRange();
                    if (defaultRange > 0)
                        range = (int)Math.Pow(2, defaultRange) - 1;
                }
                int tableSize = bitDepth == 16 ? 65536 : 256;
                int[] table = new int[tableSize];
                int imin = (int)imp.getDisplayRangeMin();
                int imax = (int)imp.getDisplayRangeMax();
                if (IJ.debugMode) IJ.log("Apply: mapping " + imin + "-" + imax + " to 0-" + (range - 1));
                for (int i = 0; i < tableSize; i++)
                {
                    if (i <= imin)
                        table[i] = 0;
                    else if (i >= imax)
                        table[i] = range - 1;
                    else
                        table[i] = imax > imin ? (int)(((double)(i - imin) / (imax - imin)) * range) : 0;
                }
                ip.setRoi(imp.getRoi());
                if (imp.getStackSize() > 1 && !imp.isComposite())
                {
                    ImageStack stack = imp.getStack();
                    bool cancelPressed = false;
                    bool yesPressed = false;
                    this.SafeInvoke(() =>
                    {
                        YesNoCancelDialog d = new YesNoCancelDialog(this,
                            "Entire Stack?", "Apply LUT to all " + stack.size() + " stack slices?");
                        cancelPressed = d.cancelPressed();
                        yesPressed = d.yesPressed();
                    });
                    if (cancelPressed)
                        return;
                    if (yesPressed)
                    {
                        if (imp.getStack().isVirtual())
                        {
                            IJ.error("\"Apply\" does not work with virtual stacks. Use\nImage>Duplicate to convert to a normal stack.");
                            return;
                        }
                        int current = imp.getCurrentSlice();
                        ImageProcessor mask = imp.getMask();
                        for (int i = 1; i <= imp.getStackSize(); i++)
                        {
                            imp.setSlice(i);
                            ip = imp.getProcessor();
                            if (mask != null) ip.snapshot();
                            ip.applyTable(table);
                            ip.reset(mask);
                        }
                        imp.setSlice(current);
                    }
                    else
                    {
                        ip.snapshot();
                        ip.applyTable(table);
                        ip.reset(ip.getMask());
                    }
                }
                else
                {
                    ip.snapshot();
                    ip.applyTable(table);
                    ip.reset(ip.getMask());
                }
                reset(imp, ip);
                imp.changes = true;
            }
            finally
            {
                imp.Unlock();
            }
        }

        void applyRGB(ImagePlus imp, ImageProcessor ip)
        {
            recordSetMinAndMax(ip.getMin(), ip.getMax());
            ip.snapshot();
            ip.setMinAndMax(0, 255);
            reset(imp, ip);
        }

        private void applyRGBStack(ImagePlus imp)
        {
            double curMin = imp.getDisplayRangeMin();
            double curMax = imp.getDisplayRangeMax();
            int current = imp.getCurrentSlice();
            int n = imp.getStackSize();
            bool confirmed = true;
            this.SafeInvoke(() =>
            {
                confirmed = IJ.showMessageWithCancel("Update Entire Stack?",
                    "Apply brightness and contrast settings\n" +
                    "to all " + n + " slices in the stack?\n \n" +
                    "NOTE: There is no Undo for this operation.");
            });
            if (!confirmed)
                return;
            ImageProcessor mask = imp.getMask();
            Rectangle roiRect = imp.getRoi() != null ? imp.getRoi().getBounds() : Rectangle.Empty;
            ImageStack stack = imp.getStack();
            for (int i = 1; i <= n; i++)
            {
                IJ.showProgress(i, n);
                IJ.ShowStatus(i + "/" + n);
                if (i != current)
                {
                    ImageProcessor ip = stack.getProcessor(i);
                    if (!roiRect.IsEmpty)
                        ip.setRoi(roiRect);
                    if (mask != null) ip.snapshot();
                    if (channels != 7)
                        ((ColorProcessor)ip).setMinAndMax(curMin, curMax, channels);
                    else
                        ip.setMinAndMax(curMin, curMax);
                    if (mask != null) ip.reset(mask);
                }
            }
            imp.setStack(null, stack);
            imp.setSlice(current);
            imp.changes = true;
            previousImageID = 0;
            setup();
        }

        public static int get16bitRangeIndex()
        {
            int range = ImagePlus.getDefault16bitRange();
            int index = 0;
            if (range == 8) index = 1;
            else if (range == 10) index = 2;
            else if (range == 12) index = 3;
            else if (range == 14) index = 4;
            else if (range == 15) index = 5;
            else if (range == 16) index = 6;
            return index;
        }

        public static int set16bitRange(int index)
        {
            int range = 0;
            if (index == 1) range = 8;
            else if (index == 2) range = 10;
            else if (index == 3) range = 12;
            else if (index == 4) range = 14;
            else if (index == 5) range = 15;
            else if (index == 6) range = 16;
            ImagePlus.setDefault16bitRange(range);
            return range;
        }

        public static string[] getSixteenBitRanges()
        {
            return sixteenBitRanges;
        }

        /**
         * auto histogram and contrast
         *
         * @param imp
         * @param ip
         */
        void autoAdjust(ImagePlus imp, ImageProcessor ip)
        {
            if (RGBImage)
                ip.reset();
            //获取图像数据
            ImageStatistics stats = imp.getRawStatistics();
            int limit = stats.pixelCount / 10;
            int[] histogram = stats.Histogram;
            if (autoThreshold < 10)
                autoThreshold = AUTO_THRESHOLD;
            else
                autoThreshold /= 2;
            int threshold = stats.pixelCount / autoThreshold;
            int i = -1;
            bool found = false;
            int count;
            do
            {
                i++;
                count = histogram[i];
                if (count > limit) count = 0;
                found = count > threshold;
            } while (!found && i < 255);
            int hmin = i;
            i = 256;
            do
            {
                i--;
                count = histogram[i];
                if (count > limit) count = 0;
                found = count > threshold;
            } while (!found && i > 0);
            int hmax = i;
            Roi roi = imp.getRoi();
            if (hmax >= hmin)
            {
                //todo:
                // if (RGBImage) imp.deleteRoi();
                min = stats.histMin + hmin * stats.binSize;
                max = stats.histMin + hmax * stats.binSize;
                if (min == max)
                {
                    min = stats.min;
                    max = stats.max;
                }
                setMinAndMax(imp, min, max);

                //todo:
                // if (RGBImage && roi != null) imp.setRoi(roi);
            }
            else
            {
                reset(imp, ip);
                return;
            }
            this.SafeInvoke(() =>
            {
                updateScrollBars(null, false);
            });
            if (Recorder.OnRecord)
            {
                //todo:
                // if (Recorder.scriptMode())
                //     Recorder.recordCall("IJ.run(imp, \"Enhance Contrast\", \"saturated=0.35\");");
                // else
                //     Recorder.record("run", "Enhance Contrast", "saturated=0.35");
            }
        }

        void reset(ImagePlus imp, ImageProcessor ip)
        {
            if (RGBImage)
                ip.reset();
            int bitDepth = imp.getBitDepth();
            if (bitDepth == 16 || bitDepth == 32)
            {
                imp.resetDisplayRange();
                defaultMin = imp.getDisplayRangeMin();
                defaultMax = imp.getDisplayRangeMax();
                _plot.defaultMin = defaultMin;
                _plot.defaultMax = defaultMax;
            }
            min = defaultMin;
            max = defaultMax;
            setMinAndMax(imp, min, max);
            this.SafeInvoke(() =>
            {
                updateScrollBars(null, false);
            });
            
            plotHistogram(imp);
            autoThreshold = 0;
        }

        public static void update()
        {
            if (instance != null)
            {
                lock (_locker)
                {
                    Monitor.Pulse(_locker);
                }
            }
        }

        public static void recordSetMinAndMax(double min, double max)
        {
            if (Recorder.OnRecord)
                Recorder.record("setMinAndMax", IJ.d2s(min, 2) + ", " + IJ.d2s(max, 2));
        }
    }
}
