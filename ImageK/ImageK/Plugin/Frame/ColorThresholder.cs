using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Plugin.Frame
{
    /** Selects pixels in 24-bit RGB images according to HSB, RGB, CIE Lab or YUV components. */
    public class ColorThresholder : PlugInFrame
    {
        public const int HSB = 0, RGB = 1, LAB = 2, YUV = 3;
        private static readonly string[] colorSpaces = { "HSB", "RGB", "Lab", "YUV" };
        private const int DEFAULT = 0;
        private static readonly string[] methodNames = AutoThresholder.getMethods();
        private static string method = methodNames[DEFAULT];
        private static readonly AutoThresholder thresholder = new AutoThresholder();
        private const int RED = 0, WHITE = 1, BLACK = 2, BLACK_AND_WHITE = 3;
        private static readonly string[] modes = { "Red", "White", "Black", "B&W" };
        private static int mode = RED;

        private bool flag;
        private int colorSpace = HSB;
        private Thread thread;
        private static ColorThresholder instance;
        private readonly object _sync = new object();

        private readonly BandPlot plot = new BandPlot();
        private readonly BandPlot splot = new BandPlot();
        private readonly BandPlot bplot = new BandPlot();
        private const int sliderRange = 256;

        private Button originalB, filteredB, stackB, helpB, sampleB, macroB, selectB;
        private CheckBox bandPassH, bandPassS, bandPassB, darkBackground;
        private ComboBox colorSpaceChoice, methodChoice, modeChoice;
        private TrackBar minSlider, maxSlider, minSlider2, maxSlider2, minSlider3, maxSlider3;
        private Label label1, label2, label3, label4, label5, label6, labelh, labels, labelb;

        private int previousImageID = -1;
        private int previousSlice = -1;
        private int minHue = 0, minSat = 0, minBri = 0;
        private int maxHue = 255, maxSat = 255, maxBri = 255;
        private volatile bool done;
        private byte[] hSource, sSource, bSource;
        private bool applyingStack;
        private bool _updatingControls;

        private int numSlices;
        private ImageStack stack;
        private int width, height, numPixels;

        public ColorThresholder()
            : base("Threshold Color")
        {
            if (instance != null && !instance.IsDisposed)
            {
                WindowManager.toFront(instance);
                return;
            }
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null && imp.getBitDepth() != 24)
            {
                IJ.error("Color Thresholder", "The Color Thresholder only works with RGB images.\nUse Image>Type>RGB Color to convert to RGB.");
                return;
            }
            WindowManager.addWindow(this);
            instance = this;

            BuildUi();

            if (IJ.GetInstance() != null)
            {
                Show();
                thread = new Thread(workerLoop)
                {
                    Name = "BandAdjuster",
                    IsBackground = true
                };
                thread.Start();
            }

            if (imp != null && checkImage())
            {
                reset(imp);
                apply(imp);
                imp.updateAndDraw();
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
                Padding = new Padding(6)
            };

            root.Controls.Add(BuildBandSection("Hue", out labelh, plot, out bandPassH,
                out minSlider, out label1, out maxSlider, out label2,
                v => { adjustMinHue(v); triggerApply(); },
                v => { adjustMaxHue(v); triggerApply(); }));

            root.Controls.Add(BuildBandSection("Saturation", out labels, splot, out bandPassS,
                out minSlider2, out label3, out maxSlider2, out label4,
                v => { adjustMinSat(v); triggerApply(); },
                v => { adjustMaxSat(v); triggerApply(); }));

            root.Controls.Add(BuildBandSection("Brightness", out labelb, bplot, out bandPassB,
                out minSlider3, out label5, out maxSlider3, out label6,
                v => { adjustMinBri(v); triggerApply(); },
                v => { adjustMaxBri(v); triggerApply(); }));

            var optionsTable = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, AutoSize = true };
            optionsTable.Controls.Add(new Label { Text = "Thresholding method:", AutoSize = true, Padding = new Padding(0, 4, 4, 0) }, 0, 0);
            methodChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
            methodChoice.Items.AddRange(methodNames);
            methodChoice.SelectedItem = method;
            methodChoice.SelectedIndexChanged += onOptionChanged;
            optionsTable.Controls.Add(methodChoice, 1, 0);

            optionsTable.Controls.Add(new Label { Text = "Threshold color:", AutoSize = true, Padding = new Padding(0, 4, 4, 0) }, 0, 1);
            modeChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
            modeChoice.Items.AddRange(modes);
            modeChoice.SelectedIndex = mode;
            modeChoice.SelectedIndexChanged += onOptionChanged;
            optionsTable.Controls.Add(modeChoice, 1, 1);

            optionsTable.Controls.Add(new Label { Text = "Color space:", AutoSize = true, Padding = new Padding(0, 4, 4, 0) }, 0, 2);
            colorSpaceChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
            colorSpaceChoice.Items.AddRange(colorSpaces);
            colorSpaceChoice.SelectedIndex = HSB;
            colorSpaceChoice.SelectedIndexChanged += onOptionChanged;
            optionsTable.Controls.Add(colorSpaceChoice, 1, 2);
            root.Controls.Add(optionsTable);

            darkBackground = new CheckBox
            {
                Text = "Dark background",
                Checked = Prefs.get("cthresholder.dark", true),
                AutoSize = true
            };
            darkBackground.CheckedChanged += onOptionChanged;
            root.Controls.Add(darkBackground);

            var btnGrid = new TableLayoutPanel { ColumnCount = 4, RowCount = 2, AutoSize = true };
            originalB = new Button { Text = "Original", AutoSize = true };
            originalB.Click += (s, e) => { var imp = WindowManager.getCurrentImage(); if (imp != null) { reset(imp); filteredB.Enabled = true; imp.updateAndDraw(); } };
            filteredB = new Button { Text = "Filtered", AutoSize = true, Enabled = false };
            filteredB.Click += (s, e) => { var imp = WindowManager.getCurrentImage(); if (imp != null && checkImage()) { reset(imp); apply(imp); imp.updateAndDraw(); } };
            selectB = new Button { Text = "Select", AutoSize = true };
            selectB.Click += (s, e) => createSelection();
            sampleB = new Button { Text = "Sample", AutoSize = true };
            sampleB.Click += (s, e) => { var imp = WindowManager.getCurrentImage(); if (imp != null) { sampleFromRoi(imp); apply(imp); imp.updateAndDraw(); } };
            stackB = new Button { Text = "Stack", AutoSize = true };
            stackB.Click += (s, e) => applyStack();
            macroB = new Button { Text = "Macro", AutoSize = true };
            macroB.Click += (s, e) => generateMacro();
            helpB = new Button { Text = "Help", AutoSize = true };
            helpB.Click += (s, e) => showHelp();

            btnGrid.Controls.Add(originalB, 0, 0);
            btnGrid.Controls.Add(filteredB, 1, 0);
            btnGrid.Controls.Add(selectB, 2, 0);
            btnGrid.Controls.Add(sampleB, 3, 0);
            btnGrid.Controls.Add(stackB, 0, 1);
            btnGrid.Controls.Add(macroB, 1, 1);
            btnGrid.Controls.Add(helpB, 2, 1);
            root.Controls.Add(btnGrid);

            Controls.Add(root);
        }

        private Panel BuildBandSection(string title, out Label titleLbl, BandPlot bandPlot, out CheckBox passBox,
            out TrackBar minBar, out Label minLbl, out TrackBar maxBar, out Label maxLbl,
            Action<int> onMin, Action<int> onMax)
        {
            var sec = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
            titleLbl = new Label { Text = title, AutoSize = true };
            sec.Controls.Add(titleLbl);

            var plotRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            plotRow.Controls.Add(bandPlot);
            passBox = new CheckBox { Text = "Pass", Checked = true, AutoSize = true, Margin = new Padding(6, 20, 0, 0) };
            passBox.CheckedChanged += (s, e) => { if (!_updatingControls) triggerApply(); };
            plotRow.Controls.Add(passBox);
            sec.Controls.Add(plotRow);

            var r1 = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            var localMin = new TrackBar { Minimum = 0, Maximum = sliderRange - 1, Value = 0, Width = 220, TickStyle = TickStyle.None, AutoSize = false, Height = 24 };
            localMin.Scroll += (s, e) => { if (!_updatingControls) onMin(localMin.Value); };
            minBar = localMin;
            minLbl = new Label { Text = "0", Width = 36, AutoSize = false };
            r1.Controls.Add(minBar);
            r1.Controls.Add(minLbl);
            sec.Controls.Add(r1);

            var r2 = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
            var localMax = new TrackBar { Minimum = 0, Maximum = sliderRange - 1, Value = 255, Width = 220, TickStyle = TickStyle.None, AutoSize = false, Height = 24 };
            localMax.Scroll += (s, e) => { if (!_updatingControls) onMax(localMax.Value); };
            maxBar = localMax;
            maxLbl = new Label { Text = "255", Width = 36, AutoSize = false };
            r2.Controls.Add(maxBar);
            r2.Controls.Add(maxLbl);
            sec.Controls.Add(r2);

            return sec;
        }

        private void triggerApply()
        {
            updateLabels();
            updatePlot();
            lock (_sync)
            {
                if (thread != null)
                {
                    Monitor.Pulse(_sync);
                }
                else
                {
                    ImagePlus imp = WindowManager.getCurrentImage();
                    if (imp != null && checkImage())
                    {
                        reset(imp);
                        apply(imp);
                        imp.updateAndDraw();
                    }
                }
            }
        }

        private void workerLoop()
        {
            while (!done)
            {
                lock (_sync)
                {
                    Monitor.Wait(_sync);
                    if (!done)
                    {
                        ImagePlus imp = WindowManager.getCurrentImage();
                        if (imp != null && checkImage())
                        {
                            reset(imp);
                            apply(imp);
                            imp.updateAndDraw();
                        }
                    }
                }
            }
        }

        private void onOptionChanged(object sender, EventArgs e)
        {
            if (_updatingControls) return;
            ImagePlus imp = WindowManager.getCurrentImage();
            if (sender == methodChoice && methodChoice.SelectedItem != null)
                method = methodChoice.SelectedItem.ToString();
            else if (sender == modeChoice)
                mode = modeChoice.SelectedIndex;
            else if (sender == colorSpaceChoice)
                setColorSpace(colorSpaceChoice.SelectedIndex);

            if (imp == null) return;
            reset(imp);
            if (sender == methodChoice || sender == colorSpaceChoice || sender == darkBackground)
                autoSetThreshold();
            checkImage();
            updateNames();
            triggerApply();
        }

        public void setColorSpace(int cs)
        {
            if (cs < HSB || cs > YUV) return;
            colorSpace = cs;
            flag = true;
            minHue = minSat = minBri = 0;
            maxHue = maxSat = maxBri = 255;
            _updatingControls = true;
            try
            {
                if (colorSpaceChoice != null) colorSpaceChoice.SelectedIndex = cs;
                if (bandPassH != null) bandPassH.Checked = true;
                if (bandPassS != null) bandPassS.Checked = true;
                if (bandPassB != null) bandPassB.Checked = true;
            }
            finally
            {
                _updatingControls = false;
            }
            updateNames();
        }

        public void setBandRange(int band, int min, int max, bool pass = true)
        {
            min = Math.Clamp(min, 0, 255);
            max = Math.Clamp(max, min, 255);
            _updatingControls = true;
            try
            {
                switch (band)
                {
                    case 0:
                        minHue = min; maxHue = max;
                        if (bandPassH != null) bandPassH.Checked = pass;
                        break;
                    case 1:
                        minSat = min; maxSat = max;
                        if (bandPassS != null) bandPassS.Checked = pass;
                        break;
                    case 2:
                        minBri = min; maxBri = max;
                        if (bandPassB != null) bandPassB.Checked = pass;
                        break;
                }
            }
            finally
            {
                _updatingControls = false;
            }
            updateScrollBars();
            updateLabels();
            updatePlot();
        }

        public void createSelection()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
                selectOn(imp);
        }

        public Roi selectOn(ImagePlus imp)
        {
            if (imp == null || !setup(imp))
                return null;
            reset(imp);
            int saveMode = mode;
            mode = BLACK_AND_WHITE;
            apply(imp);
            mode = saveMode;
            ImageProcessor ip = imp.getProcessor().convertToByte(false);
            int fg = Prefs.blackBackground ? 255 : 0;
            ip.setThreshold(fg, fg, ImageProcessor.NO_LUT_UPDATE);
            Roi roi = new ThresholdToSelection().convert(ip);
            reset(imp);
            imp.setRoi(roi);
            return roi;
        }

        private void generateMacro()
        {
            if (!Recorder.OnRecord)
            {
                IJ.error("Threshold Color", "Command recorder is not running");
                return;
            }
            Recorder.record("ColorThresholder", $"min=({minHue},{minSat},{minBri}) max=({maxHue},{maxSat},{maxBri})");
        }

        private static void showHelp()
        {
            IJ.showMessage("Help",
                "Color Thresholder\n \n" +
                "Thresholds 24-bit RGB images based on HSB, RGB, CIE Lab or YUV components.\n" +
                "[Pass]: Pixels inside range are thresholded; uncheck for band-stop.\n" +
                "[Select]: Converts current color threshold mask into an ImageJ ROI.\n" +
                "[Sample]: Sets channel ranges from pixel values inside current ROI.");
        }

        public void sampleFromRoi(ImagePlus imp)
        {
            if (imp == null || imp.getBitDepth() != 24)
                return;
            Roi roi = imp.getRoi();
            if (roi == null)
            {
                IJ.error("Selection required");
                return;
            }
            if (!setup(imp))
                return;
            reset(imp);

            ImageProcessor mask = roi.getMask();
            Rectangle r = roi.getBounds();
            ImageProcessor ip = imp.getProcessor();

            int snumPixels = 0;
            if (mask == null)
                snumPixels = r.Width * r.Height;
            else
            {
                for (int j = 0; j < r.Height; j++)
                    for (int i = 0; i < r.Width; i++)
                        if (mask.getPixel(i, j) != 0)
                            snumPixels++;
            }
            if (snumPixels <= 0)
                return;

            int[] pixs = new int[snumPixels];
            int counter = 0;
            for (int j = 0; j < r.Height; j++)
            {
                for (int i = 0; i < r.Width; i++)
                {
                    if (mask == null || mask.getPixel(i, j) != 0)
                        pixs[counter++] = ip.getPixel(i + r.X, j + r.Y);
                }
            }
            imp.deleteRoi();

            ColorProcessor cp2 = new ColorProcessor(1, snumPixels, pixs);
            byte[] hs = new byte[snumPixels];
            byte[] ss = new byte[snumPixels];
            byte[] bs = new byte[snumPixels];

            if (colorSpace == RGB) cp2.getRGB(hs, ss, bs);
            else if (colorSpace == HSB) cp2.getHSB(hs, ss, bs);
            else if (colorSpace == LAB) getLab(cp2, hs, ss, bs);
            else if (colorSpace == YUV) getYUV(cp2, hs, ss, bs);

            int[] bin = new int[256];
            int iminhue = 256, imaxhue = -1, iminsat = 256, imaxsat = -1, iminbri = 256, imaxbri = -1;
            for (int i = 0; i < snumPixels; i++)
            {
                int hv = hs[i] & 255, sv = ss[i] & 255, bv = bs[i] & 255;
                bin[hv] = 1;
                if (hv > imaxhue) imaxhue = hv;
                if (hv < iminhue) iminhue = hv;
                if (sv > imaxsat) imaxsat = sv;
                if (sv < iminsat) iminsat = sv;
                if (bv > imaxbri) imaxbri = bv;
                if (bv < iminbri) iminbri = bv;
            }

            bool passH = true;
            if (colorSpace == HSB)
            {
                int gap = bin[0] == 0 ? 1 : 0, maxgap = gap, maxgapst = 0, maxgapen = 0, gapst = 0;
                for (int i = 1; i < 256; i++)
                {
                    if (bin[i] == 0)
                    {
                        if (bin[i - 1] > 0) { gap = 1; gapst = i; }
                        else gap++;
                        if (gap > maxgap) { maxgap = gap; maxgapst = gapst; maxgapen = i; }
                    }
                }
                int rangePassL = 0, rangePassH = 255;
                for (int i = 0; i < 256; i++) { if (bin[i] > 0) { rangePassL = i; break; } }
                for (int i = 255; i >= 0; i--) { if (bin[i] > 0) { rangePassH = i; break; } }
                if ((rangePassH - rangePassL) < maxgap)
                {
                    passH = true;
                    iminhue = rangePassL;
                    imaxhue = rangePassH;
                }
                else
                {
                    passH = false;
                    iminhue = maxgapst;
                    imaxhue = maxgapen;
                }
            }

            setBandRange(0, iminhue, imaxhue, passH);
            setBandRange(1, iminsat, imaxsat, true);
            setBandRange(2, iminbri, imaxbri, true);
        }

        private bool checkImage()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null || imp.getBitDepth() != 24)
            {
                IJ.beep();
                IJ.ShowStatus("No RGB image");
                return false;
            }
            imp.deleteRoi();
            return setup(imp);
        }

        public bool setup(ImagePlus imp)
        {
            if (imp == null || imp.getType() != ImagePlus.COLOR_RGB)
                return false;
            ImageProcessor ip = imp.getProcessor();
            int id = imp.getID();
            int slice = imp.getCurrentSlice();
            if (id != previousImageID || slice != previousSlice || flag)
            {
                Undo.reset();
                flag = false;
                numSlices = imp.getStackSize();
                stack = imp.getStack();
                width = stack.getWidth();
                height = stack.getHeight();
                numPixels = width * height;

                hSource = new byte[numPixels];
                sSource = new byte[numPixels];
                bSource = new byte[numPixels];

                ImageProcessor mask = new ByteProcessor(width, height);
                imp.setProperty("Mask", mask);

                reset(imp);
                ColorProcessor cp = (ColorProcessor)imp.getProcessor();
                if (colorSpace == RGB) cp.getRGB(hSource, sSource, bSource);
                else if (colorSpace == HSB) cp.getHSB(hSource, sSource, bSource);
                else if (colorSpace == LAB) getLab(cp, hSource, sSource, bSource);
                else if (colorSpace == YUV) getYUV(cp, hSource, sSource, bSource);

                byte[] reds = new byte[256];
                byte[] greens = new byte[256];
                byte[] blues = new byte[256];
                for (int i = 0; i < 256; i++)
                {
                    Color c = ColorPicker.HsbToColor(i / 255f, 1f, 1f);
                    reds[i] = c.R;
                    greens[i] = c.G;
                    blues[i] = c.B;
                }
                ColorModel cm = new IndexColorModel(8, 256, reds, greens, blues);

                plot.setHistogram(new ImagePlus("Hue", new ByteProcessor(width, height, hSource, cm)), 0, colorSpace);
                splot.setHistogram(new ImagePlus("Sat", new ByteProcessor(width, height, sSource, cm)), 1, colorSpace);
                bplot.setHistogram(new ImagePlus("Bri", new ByteProcessor(width, height, bSource, cm)), 2, colorSpace);

                if (!applyingStack)
                    autoSetThreshold();
                imp.updateAndDraw();
            }
            previousImageID = id;
            previousSlice = slice;
            return ip != null;
        }

        private void autoSetThreshold()
        {
            bool darkb = darkBackground != null && darkBackground.Checked;
            switch (colorSpace)
            {
                case HSB:
                {
                    int[] hist = bplot.getHistogram();
                    if (hist == null) return;
                    int thr = thresholder.getThreshold(method, hist);
                    if (darkb) { minBri = Math.Min(255, thr + 1); maxBri = 255; }
                    else { minBri = 0; maxBri = thr; }
                    break;
                }
                case RGB:
                {
                    int[] rh = plot.getHistogram();
                    int[] gh = splot.getHistogram();
                    int[] bh = bplot.getHistogram();
                    if (rh == null || gh == null || bh == null) return;
                    int tr = thresholder.getThreshold(method, rh);
                    int tg = thresholder.getThreshold(method, gh);
                    int tb = thresholder.getThreshold(method, bh);
                    if (darkb)
                    {
                        minHue = Math.Min(255, tr + 1); maxHue = 255;
                        minSat = Math.Min(255, tg + 1); maxSat = 255;
                        minBri = Math.Min(255, tb + 1); maxBri = 255;
                    }
                    else
                    {
                        minHue = 0; maxHue = tr;
                        minSat = 0; maxSat = tg;
                        minBri = 0; maxBri = tb;
                    }
                    break;
                }
                case LAB:
                case YUV:
                {
                    int[] hist = plot.getHistogram();
                    if (hist == null) return;
                    int thr = thresholder.getThreshold(method, hist);
                    if (darkb) { minHue = Math.Min(255, thr + 1); maxHue = 255; }
                    else { minHue = 0; maxHue = thr; }
                    break;
                }
            }
            updateScrollBars();
            updateLabels();
            updatePlot();
        }

        private void updatePlot()
        {
            plot.minHue = minHue; plot.maxHue = maxHue; plot.Invalidate();
            splot.minHue = minSat; splot.maxHue = maxSat; splot.Invalidate();
            bplot.minHue = minBri; bplot.maxHue = maxBri; bplot.Invalidate();
        }

        private void updateLabels()
        {
            if (label1 != null) label1.Text = minHue.ToString();
            if (label2 != null) label2.Text = maxHue.ToString();
            if (label3 != null) label3.Text = minSat.ToString();
            if (label4 != null) label4.Text = maxSat.ToString();
            if (label5 != null) label5.Text = minBri.ToString();
            if (label6 != null) label6.Text = maxBri.ToString();
        }

        private void updateNames()
        {
            if (labelh == null) return;
            if (colorSpace == RGB) { labelh.Text = "Red"; labels.Text = "Green"; labelb.Text = "Blue"; }
            else if (colorSpace == HSB) { labelh.Text = "Hue"; labels.Text = "Saturation"; labelb.Text = "Brightness"; }
            else if (colorSpace == LAB) { labelh.Text = "L*"; labels.Text = "a*"; labelb.Text = "b*"; }
            else if (colorSpace == YUV) { labelh.Text = "Y"; labels.Text = "U"; labelb.Text = "V"; }
        }

        private void updateScrollBars()
        {
            if (minSlider == null) return;
            _updatingControls = true;
            try
            {
                minSlider.Value = Math.Clamp(minHue, 0, 255);
                maxSlider.Value = Math.Clamp(maxHue, 0, 255);
                minSlider2.Value = Math.Clamp(minSat, 0, 255);
                maxSlider2.Value = Math.Clamp(maxSat, 0, 255);
                minSlider3.Value = Math.Clamp(minBri, 0, 255);
                maxSlider3.Value = Math.Clamp(maxBri, 0, 255);
            }
            finally
            {
                _updatingControls = false;
            }
        }

        private void adjustMinHue(int v) { minHue = v; if (maxHue < minHue) maxHue = minHue; updateScrollBars(); }
        private void adjustMaxHue(int v) { maxHue = v; if (minHue > maxHue) minHue = maxHue; updateScrollBars(); }
        private void adjustMinSat(int v) { minSat = v; if (maxSat < minSat) maxSat = minSat; updateScrollBars(); }
        private void adjustMaxSat(int v) { maxSat = v; if (minSat > maxSat) minSat = maxSat; updateScrollBars(); }
        private void adjustMinBri(int v) { minBri = v; if (maxBri < minBri) maxBri = minBri; updateScrollBars(); }
        private void adjustMaxBri(int v) { maxBri = v; if (minBri > maxBri) minBri = maxBri; updateScrollBars(); }

        public void applyTo(ImagePlus imp)
        {
            if (imp == null || !setup(imp))
                return;
            reset(imp);
            apply(imp);
        }

        private void apply(ImagePlus imp)
        {
            ImageProcessor fillMaskIP = imp.getProperty("Mask") as ImageProcessor;
            if (fillMaskIP == null)
                return;
            byte[] fillMask = (byte[])fillMaskIP.getPixels();
            bool pH = bandPassH == null || bandPassH.Checked;
            bool pS = bandPassS == null || bandPassS.Checked;
            bool pB = bandPassB == null || bandPassB.Checked;

            for (int j = 0; j < numPixels; j++)
            {
                int hue = hSource[j] & 0xff;
                int sat = sSource[j] & 0xff;
                int bri = bSource[j] & 0xff;
                bool okH = (hue >= minHue && hue <= maxHue) == pH;
                bool okS = (sat >= minSat && sat <= maxSat) == pS;
                bool okB = (bri >= minBri && bri <= maxBri) == pB;
                fillMask[j] = (okH && okS && okB) ? (byte)255 : (byte)0;
            }

            ImageProcessor ip = imp.getProcessor();
            if (ip == null) return;
            if (mode == BLACK_AND_WHITE)
            {
                int[] pixels = (int[])ip.getPixels();
                int fcolor = Prefs.blackBackground ? unchecked((int)0xffffffff) : unchecked((int)0xff000000);
                int bcolor = Prefs.blackBackground ? unchecked((int)0xff000000) : unchecked((int)0xffffffff);
                for (int i = 0; i < numPixels; i++)
                    pixels[i] = fillMask[i] != 0 ? fcolor : bcolor;
            }
            else
            {
                ip.setColor(thresholdColor());
                ip.fill(fillMaskIP);
            }
        }

        private static Color thresholdColor()
        {
            switch (mode)
            {
                case RED: return Color.Red;
                case WHITE: return Color.White;
                default: return Color.Black;
            }
        }

        private void applyStack()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null) return;
            applyingStack = true;
            try
            {
                for (int i = 1; i <= imp.getStackSize(); i++)
                {
                    imp.setSlice(i);
                    if (!setup(imp)) return;
                    apply(imp);
                }
            }
            finally
            {
                applyingStack = false;
            }
        }

        public void reset(ImagePlus imp)
        {
            ImageProcessor ip = imp.getProcessor();
            ImagePlus originalImage = imp.getProperty("OriginalImage") as ImagePlus;
            if (originalImage == null)
            {
                originalImage = imp.createImagePlus();
                originalImage.setTitle(imp.getTitle() + " (Original)");
                originalImage.setProcessor(ip.duplicate());
                imp.setProperty("OriginalImage", originalImage);
            }
            if (originalImage.getBitDepth() == 24)
            {
                int[] restore = (int[])originalImage.getProcessor().getPixels();
                int[] pixels = (int[])ip.getPixels();
                int len = Math.Min(restore.Length, pixels.Length);
                Array.Copy(restore, 0, pixels, 0, len);
            }
        }

        public override void close()
        {
            instance = null;
            done = true;
            if (darkBackground != null)
                Prefs.set("cthresholder.dark", darkBackground.Checked);
            lock (_sync)
            {
                Monitor.PulseAll(_sync);
            }
            base.close();
        }

        /** Returns Lab in 3 byte arrays (L* scaled to 0..255, a* and b* offset by +128). */
        public static void getLab(ImageProcessor ip, byte[] L, byte[] a, byte[] b)
        {
            ColorSpaceConverter converter = new ColorSpaceConverter();
            int[] pixels = (int[])ip.getPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                double[] values = converter.RGBtoLAB(pixels[i]);
                int L1 = (int)(values[0] * 2.55);
                int a1 = (int)Math.Floor((1.0625 * values[1] + 128.0) + 0.5);
                int b1 = (int)Math.Floor((1.0625 * values[2] + 128.0) + 0.5);
                L[i] = (byte)Math.Clamp(L1, 0, 255);
                a[i] = (byte)Math.Clamp(a1, 0, 255);
                b[i] = (byte)Math.Clamp(b1, 0, 255);
            }
        }

        public static void getYUV(ImageProcessor ip, byte[] Y, byte[] U, byte[] V)
        {
            int w = ip.getWidth();
            int h = ip.getHeight();
            int i = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = ip.getPixel(x, y);
                    int r = (c & 0xff0000) >> 16;
                    int g = (c & 0x00ff00) >> 8;
                    int b = c & 0x0000ff;
                    double yf = 0.299 * r + 0.587 * g + 0.114 * b;
                    Y[i] = (byte)Math.Clamp((int)Math.Floor(yf + 0.5), 0, 255);
                    U[i] = (byte)Math.Clamp(128 + (int)Math.Floor(0.493 * (b - yf) + 0.5), 0, 255);
                    V[i] = (byte)Math.Clamp(128 + (int)Math.Floor(0.877 * (r - yf) + 0.5), 0, 255);
                    i++;
                }
            }
        }

        public static void RGBtoLab()
        {
            ImagePlus imp = IJ.getImage();
            if (imp != null && imp.getBitDepth() == 24)
                imp.setProcessor(RGBtoLab(imp.getProcessor()));
        }

        public static ImageProcessor RGBtoLab(ImageProcessor ip)
        {
            int n = ip.getPixelCount();
            byte[] L = new byte[n];
            byte[] a = new byte[n];
            byte[] b = new byte[n];
            getLab(ip, L, a, b);
            ColorProcessor cp = new ColorProcessor(ip.getWidth(), ip.getHeight());
            cp.setRGB(L, a, b);
            return cp;
        }

        public static void RGBtoYUV()
        {
            ImagePlus imp = IJ.getImage();
            if (imp != null && imp.getBitDepth() == 24)
            {
                RGBtoYUV(imp.getProcessor());
                imp.updateAndDraw();
            }
        }

        public static void RGBtoYUV(ImageProcessor ip)
        {
            int xe = ip.getWidth();
            int ye = ip.getHeight();
            for (int y = 0; y < ye; y++)
            {
                for (int x = 0; x < xe; x++)
                {
                    int c = ip.getPixel(x, y);
                    int r = (c & 0xff0000) >> 16;
                    int g = (c & 0x00ff00) >> 8;
                    int b = c & 0x0000ff;
                    double yf = 0.299 * r + 0.587 * g + 0.114 * b;
                    int Y = Math.Clamp((int)Math.Floor(yf + 0.5), 0, 255);
                    int U = Math.Clamp(128 + (int)Math.Floor(0.493 * (b - yf) + 0.5), 0, 255);
                    int V = Math.Clamp(128 + (int)Math.Floor(0.877 * (r - yf) + 0.5), 0, 255);
                    ip.putPixel(x, y, (Y << 16) + (U << 8) + V);
                }
            }
        }

        private sealed class BandPlot : Panel
        {
            private const int WIDTH = 256, HEIGHT = 64;
            internal double minHue = 0, maxHue = 255;
            private int[] histogram;
            private Color[] hColors;
            private int hmax;

            public BandPlot()
            {
                Size = new Size(WIDTH + 1, HEIGHT + 1);
                MinimumSize = new Size(WIDTH + 1, HEIGHT + 1);
                DoubleBuffered = true;
            }

            public void setHistogram(ImagePlus imp, int j, int cSpace)
            {
                ImageProcessor ip = imp.getProcessor();
                ImageStatistics stats = ImageStatistics.getStatistics(ip, Measurements.AREA + Measurements.MODE, null);
                histogram = stats.Histogram;
                int maxCount2 = 0;
                for (int i = 0; i < stats.nBins && i < histogram.Length; i++)
                    if (histogram[i] > maxCount2) maxCount2 = histogram[i];
                hmax = Math.Max(1, (int)(maxCount2 * 1.15));

                if (!(ip.getColorModel() is IndexColorModel icm) || icm.getMapSize() != 256)
                    return;
                byte[] r = new byte[256];
                byte[] g = new byte[256];
                byte[] b = new byte[256];
                icm.getReds(r);
                icm.getGreens(g);
                icm.getBlues(b);
                hColors = new Color[256];

                for (int i = 0; i < 256; i++)
                {
                    if (cSpace == RGB)
                        hColors[i] = j == 0 ? Color.FromArgb(i, 0, 0) : (j == 1 ? Color.FromArgb(0, i, 0) : Color.FromArgb(0, 0, i));
                    else if (cSpace == HSB)
                        hColors[i] = j == 0 ? Color.FromArgb(r[i], g[i], b[i]) : (j == 1 ? Color.FromArgb(255, 255 - i, 255 - i) : Color.FromArgb(i, i, i));
                    else if (cSpace == LAB)
                        hColors[i] = j == 0 ? Color.FromArgb(i, i, i) : (j == 1 ? Color.FromArgb(i, 255 - i, 0) : Color.FromArgb(i, i, 255 - i));
                    else
                        hColors[i] = j == 0 ? Color.FromArgb(i, i, i) : (j == 1 ? Color.FromArgb(Math.Clamp((int)(36 + (255 - i) / 1.4), 0, 255), 255 - i, i) : Color.FromArgb(i, 255 - i, Math.Clamp((int)(83 + (255 - i) / 2.87), 0, 255)));
                }
            }

            public int[] getHistogram() => histogram;

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                if (histogram != null && hmax > 0)
                {
                    using (var bg = new SolidBrush(Color.FromArgb(140, 152, 144)))
                        g.FillRectangle(bg, 0, 0, WIDTH, HEIGHT);
                    for (int i = 0; i < WIDTH && i < histogram.Length; i++)
                    {
                        Color col = hColors != null ? hColors[i] : Color.Black;
                        int hHist = Math.Max(0, HEIGHT - (HEIGHT * histogram[i]) / hmax - 6);
                        using (var pen = new Pen(col))
                            g.DrawLine(pen, i, HEIGHT, i, hHist);
                    }
                }
                else
                {
                    g.FillRectangle(Brushes.White, 0, 0, WIDTH, HEIGHT);
                }
                g.DrawLine(Pens.Black, 0, HEIGHT - 6, WIDTH, HEIGHT - 6);
                g.DrawRectangle(Pens.Black, 0, 0, WIDTH, HEIGHT);
                g.DrawRectangle(Pens.Black, (int)minHue, 1, Math.Max(0, (int)(maxHue - minHue)), HEIGHT - 7);
            }
        }
    }
}
