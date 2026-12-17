using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Plugin
{
    public class LUT_Editor : PlugIn
    {
        private Button openButton, saveButton, resizeButton, invertButton;
        private LutColorPanel colorPanel;
        private int bitDepth;

        public void run(string args)
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                IJ.showMessage("LUT Editor", "No images are open");
                return;
            }
            bitDepth = imp.getBitDepth();
            if (bitDepth == 24)
            {
                IJ.showMessage("LUT Editor", "RGB images do not use LUTs");
                return;
            }
            if (bitDepth != 8)
            {
                imp.getProcessor().resetMinAndMax();
                imp.updateAndDraw();
            }

            colorPanel = new LutColorPanel(imp);
            if (colorPanel.getMapSize() != 256)
            {
                IJ.showMessage("LUT Editor", "LUT must have 256 entries");
                return;
            }

            Recorder.suspendRecording();
            GenericDialog gd = new GenericDialog("LUT Editor");
            var buttonPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true
            };
            openButton = new Button { Text = "Open...", Width = 75 };
            openButton.Click += (_, _) => colorPanel.open();
            saveButton = new Button { Text = "Save...", Width = 75 };
            saveButton.Click += (_, _) => save();
            resizeButton = new Button { Text = "Set...", Width = 75 };
            resizeButton.Click += (_, _) => colorPanel.resize();
            invertButton = new Button { Text = "Invert...", Width = 75 };
            invertButton.Click += (_, _) => colorPanel.invert();
            buttonPanel.Controls.Add(openButton);
            buttonPanel.Controls.Add(saveButton);
            buttonPanel.Controls.Add(resizeButton);
            buttonPanel.Controls.Add(invertButton);

            var panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true
            };
            panel.Controls.Add(colorPanel);
            panel.Controls.Add(buttonPanel);
            gd.addPanel(panel, AnchorStyles.None, new Padding(10, 0, 0, 0));
            gd.showDialog();
            Recorder.resumeRecording();

            if (gd.wasCanceled())
            {
                colorPanel.cancelLUT();
                return;
            }

            colorPanel.applyLUT();
            string lutName = imp.getProp(LUT.nameKey);
            if (lutName != null && !lutName.EndsWith(" (edited)", StringComparison.Ordinal))
                imp.setProp(LUT.nameKey, lutName + " (edited)");
        }

        private static void save()
        {
            try
            {
                IJ.run("LUT...");
            }
            catch (Exception)
            {
            }
        }
    }

    public class LutColorPanel : Panel
    {
        private const int entryWidth = 12, entryHeight = 12;
        private const int rows = 16, columns = 16;
        private readonly Color[] c = new Color[256];
        private Color b;
        private IndexColorModel origin;
        private ImagePlus imp;
        private int mapSize, initialC = -1, finalC = -1;
        private byte[] reds, greens, blues;
        private bool updateLutPending;
        private static readonly string[] choices = { "Replication", "Interpolation", "Spline Fitting" };
        private static string scaleMethod = choices[1];
        private int bitDepth;

        public LutColorPanel(ImagePlus imp)
        {
            DoubleBuffered = true;
            Size = new Size(columns * entryWidth, rows * entryHeight);
            MinimumSize = Size;
            setup(imp);
            MouseDown += OnMouseDown;
            MouseUp += OnMouseUp;
            MouseMove += OnMouseMove;
        }

        public void setup(ImagePlus imp)
        {
            if (imp == null)
            {
                IJ.noImage();
                return;
            }
            this.imp = imp;
            bitDepth = imp.getBitDepth();
            ImageProcessor ip = imp.getChannelProcessor();
            IndexColorModel cm = (IndexColorModel)ip.getColorModel();
            origin = cm;
            mapSize = cm.getMapSize();
            reds = new byte[256];
            greens = new byte[256];
            blues = new byte[256];
            cm.getReds(reds);
            cm.getGreens(greens);
            cm.getBlues(blues);
            for (int index = 0; index < mapSize; index++)
                c[index] = Color.FromArgb(reds[index] & 255, greens[index] & 255, blues[index] & 255);
        }

        public int getMapSize() => mapSize;
        public byte[] getReds() => reds;
        public byte[] getGreens() => greens;
        public byte[] getBlues() => blues;

        private static int getMouseZone(int x, int y)
        {
            int horizontal = x / entryWidth;
            int vertical = y / entryHeight;
            return columns * vertical + horizontal;
        }

        public void colorRamp(int startIdx, int endIdx, Color startColor, Color endColor)
        {
            initialC = Math.Clamp(startIdx, 0, Math.Max(0, mapSize - 1));
            finalC = Math.Clamp(endIdx, 0, Math.Max(0, mapSize - 1));
            c[initialC] = startColor;
            c[finalC] = endColor;
            colorRamp();
        }

        public void colorRamp()
        {
            if (initialC < 0 || finalC < 0 || mapSize <= 0)
                return;
            if (initialC > finalC)
            {
                int tmp = initialC;
                initialC = finalC;
                finalC = tmp;
            }
            float difference = finalC - initialC + 1;
            int start = c[initialC].R & 255;
            int end = c[finalC].R & 255;
            float rstep = (end - start) / difference;
            for (int index = initialC; index <= finalC; index++)
                reds[index] = (byte)(start + (index - initialC) * rstep);

            start = c[initialC].G & 255;
            end = c[finalC].G & 255;
            float gstep = (end - start) / difference;
            for (int index = initialC; index <= finalC; index++)
                greens[index] = (byte)(start + (index - initialC) * gstep);

            start = c[initialC].B & 255;
            end = c[finalC].B & 255;
            float bstep = (end - start) / difference;
            for (int index = initialC; index <= finalC; index++)
                blues[index] = (byte)(start + (index - initialC) * bstep);

            for (int index = initialC; index <= finalC; index++)
                c[index] = Color.FromArgb(reds[index] & 255, greens[index] & 255, blues[index] & 255);
            Invalidate();
        }

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            initialC = getMouseZone(e.X, e.Y);
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            finalC = getMouseZone(e.X, e.Y);
            if (initialC >= mapSize && finalC >= mapSize)
            {
                initialC = finalC = -1;
                return;
            }
            if (initialC >= mapSize) initialC = mapSize - 1;
            if (finalC >= mapSize) finalC = mapSize - 1;
            if (initialC < 0) initialC = 0;
            if (finalC < 0) finalC = 0;

            if (initialC == finalC)
            {
                b = c[finalC];
                ColorChooser cc = new ColorChooser("Color at Entry " + finalC, c[finalC], false);
                Color chosen = cc.getColor();
                c[finalC] = chosen.IsEmpty ? b : chosen;
                colorRamp();
            }
            else
            {
                b = c[initialC];
                ColorChooser icc = new ColorChooser("Initial Entry (" + initialC + ")", c[initialC], false);
                Color c1 = icc.getColor();
                if (c1.IsEmpty)
                {
                    c[initialC] = b;
                    initialC = finalC = -1;
                    return;
                }
                c[initialC] = c1;

                b = c[finalC];
                ColorChooser fcc = new ColorChooser("Final Entry (" + finalC + ")", c[finalC], false);
                Color c2 = fcc.getColor();
                if (c2.IsEmpty)
                {
                    c[finalC] = b;
                    initialC = finalC = -1;
                    return;
                }
                c[finalC] = c2;
                colorRamp();
            }
            initialC = finalC = -1;
            applyLUT();
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                finalC = getMouseZone(e.X, e.Y);
                IJ.ShowStatus("index=" + getIndex(finalC));
                Invalidate();
                return;
            }
            int entry = getMouseZone(e.X, e.Y);
            if (entry >= 0 && entry < mapSize)
            {
                int red = reds[entry] & 255;
                int green = greens[entry] & 255;
                int blue = blues[entry] & 255;
                IJ.ShowStatus("index=" + getIndex(entry) + ", color=" + red + "," + green + "," + blue);
            }
            else
            {
                IJ.ShowStatus("");
            }
        }

        public string getIndex(int index)
        {
            if (bitDepth == 8 || imp == null)
                return index.ToString();
            ImageProcessor ip = imp.getProcessor();
            double min = ip.getMin();
            double max = ip.getMax();
            Calibration cal = imp.getCalibration();
            min = cal.getCValue(min);
            max = cal.getCValue(max);
            double value = min + (index / 255.0) * (max - min);
            int digits = (max - min) < 100 ? 2 : 0;
            return index + " (" + IJ.d2s(value, digits) + ")";
        }

        public void open()
        {
            try
            {
                IJ.run("LUT... ");
            }
            catch (Exception)
            {
            }
            updateLutPending = true;
            Invalidate();
        }

        public void updateLut()
        {
            if (imp == null || mapSize == 0)
                return;
            IndexColorModel cm = (IndexColorModel)imp.getChannelProcessor().getColorModel();
            cm.getReds(reds);
            cm.getGreens(greens);
            cm.getBlues(blues);
            for (int i = 0; i < mapSize; i++)
                c[i] = Color.FromArgb(reds[i] & 255, greens[i] & 255, blues[i] & 255);
        }

        public void invert()
        {
            byte[] reds2 = new byte[mapSize];
            byte[] greens2 = new byte[mapSize];
            byte[] blues2 = new byte[mapSize];
            for (int i = 0; i < mapSize; i++)
            {
                reds2[i] = reds[mapSize - i - 1];
                greens2[i] = greens[mapSize - i - 1];
                blues2[i] = blues[mapSize - i - 1];
            }
            reds = reds2;
            greens = greens2;
            blues = blues2;
            for (int i = 0; i < mapSize; i++)
                c[i] = Color.FromArgb(reds[i] & 255, greens[i] & 255, blues[i] & 255);
            applyLUT();
            Invalidate();
        }

        public void resize()
        {
            GenericDialog sgd = new GenericDialog("LUT Editor");
            sgd.addNumericField("Number of Colors:", mapSize, 0);
            sgd.addChoice("Scale Using:", choices, scaleMethod);
            sgd.showDialog();
            if (sgd.wasCanceled())
            {
                cancelLUT();
                return;
            }
            int newSize = (int)sgd.getNextNumber();
            if (newSize < 2) newSize = 2;
            if (newSize > 256) newSize = 256;
            scaleMethod = sgd.getNextChoice();
            resizeTo(newSize, scaleMethod);
        }

        public void resizeTo(int newSize, string method)
        {
            if (newSize < 2) newSize = 2;
            if (newSize > 256) newSize = 256;
            scaleMethod = method ?? choices[1];
            scale(reds, greens, blues, newSize);
            mapSize = newSize;
            for (int i = 0; i < mapSize; i++)
                c[i] = Color.FromArgb(reds[i] & 255, greens[i] & 255, blues[i] & 255);
            applyLUT();
            Invalidate();
        }

        public void scale(byte[] rArr, byte[] gArr, byte[] bArr, int newSize)
        {
            if (newSize == mapSize)
                return;
            if (newSize < mapSize || scaleMethod.Equals(choices[0]))
                scaleUsingReplication(rArr, gArr, bArr, newSize);
            else if (scaleMethod.Equals(choices[1]))
                scaleUsingInterpolation(rArr, gArr, bArr, newSize);
            else
                scaleUsingSplineFitting(rArr, gArr, bArr, newSize);
        }

        private void scaleUsingReplication(byte[] rArr, byte[] gArr, byte[] bArr, int newSize)
        {
            byte[] reds2 = new byte[256];
            byte[] greens2 = new byte[256];
            byte[] blues2 = new byte[256];
            for (int i = 0; i < mapSize; i++)
            {
                reds2[i] = rArr[i];
                greens2[i] = gArr[i];
                blues2[i] = bArr[i];
            }
            for (int i = 0; i < newSize; i++)
            {
                int index = (int)(i * ((double)mapSize / newSize));
                rArr[i] = reds2[index];
                gArr[i] = greens2[index];
                bArr[i] = blues2[index];
            }
        }

        private void scaleUsingInterpolation(byte[] rArr, byte[] gArr, byte[] bArr, int newSize)
        {
            int[] r = new int[mapSize];
            int[] g = new int[mapSize];
            int[] b = new int[mapSize];
            for (int i = 0; i < mapSize; i++)
            {
                r[i] = rArr[i] & 255;
                g[i] = gArr[i] & 255;
                b[i] = bArr[i] & 255;
            }
            double scaleFactor = (double)(mapSize - 1) / (newSize - 1);
            for (int i = 0; i < newSize; i++)
            {
                int i1 = (int)(i * scaleFactor);
                int i2 = i1 + 1;
                if (i2 >= mapSize) i2 = mapSize - 1;
                double fraction = i * scaleFactor - i1;
                rArr[i] = (byte)((1.0 - fraction) * r[i1] + fraction * r[i2]);
                gArr[i] = (byte)((1.0 - fraction) * g[i1] + fraction * g[i2]);
                bArr[i] = (byte)((1.0 - fraction) * b[i1] + fraction * b[i2]);
            }
        }

        private void scaleUsingSplineFitting(byte[] rArr, byte[] gArr, byte[] bArr, int newSize)
        {
            int[] reds2 = new int[mapSize];
            int[] greens2 = new int[mapSize];
            int[] blues2 = new int[mapSize];
            for (int i = 0; i < mapSize; i++)
            {
                reds2[i] = rArr[i] & 255;
                greens2[i] = gArr[i] & 255;
                blues2[i] = bArr[i] & 255;
            }
            int[] xValues = new int[mapSize];
            for (int i = 0; i < mapSize; i++)
                xValues[i] = (int)(i * (double)newSize / (mapSize - 1));
            SplineFitter sfReds = new SplineFitter(xValues, reds2, mapSize);
            SplineFitter sfGreens = new SplineFitter(xValues, greens2, mapSize);
            SplineFitter sfBlues = new SplineFitter(xValues, blues2, mapSize);
            for (int i = 0; i < newSize; i++)
            {
                rArr[i] = (byte)Math.Clamp(Math.Round(sfReds.evalSpline(xValues, reds2, mapSize, i)), 0.0, 255.0);
                gArr[i] = (byte)Math.Clamp(Math.Round(sfGreens.evalSpline(xValues, greens2, mapSize, i)), 0.0, 255.0);
                bArr[i] = (byte)Math.Clamp(Math.Round(sfBlues.evalSpline(xValues, blues2, mapSize, i)), 0.0, 255.0);
            }
        }

        public void cancelLUT()
        {
            if (mapSize == 0 || origin == null)
                return;
            reds = new byte[256];
            greens = new byte[256];
            blues = new byte[256];
            origin.getReds(reds);
            origin.getGreens(greens);
            origin.getBlues(blues);
            mapSize = 256;
            for (int i = 0; i < mapSize; i++)
                c[i] = Color.FromArgb(reds[i] & 255, greens[i] & 255, blues[i] & 255);
            applyLUT();
        }

        public void applyLUT()
        {
            if (imp == null)
                return;
            byte[] reds2 = reds, greens2 = greens, blues2 = blues;
            if (mapSize < 256)
            {
                reds2 = new byte[256];
                greens2 = new byte[256];
                blues2 = new byte[256];
                for (int i = 0; i < mapSize; i++)
                {
                    reds2[i] = reds[i];
                    greens2[i] = greens[i];
                    blues2[i] = blues[i];
                }
                scale(reds2, greens2, blues2, 256);
            }
            IndexColorModel cm = new IndexColorModel(8, 256, reds2, greens2, blues2);
            ImageProcessor ip = imp.getChannelProcessor();
            ip.setColorModel(cm);
            if (imp.isComposite())
                ((CompositeImage)imp).setChannelColorModel(cm);
            if (imp.getStackSize() > 1 && !imp.isComposite())
                imp.getStack().setColorModel(cm);
            imp.updateAndDraw();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (updateLutPending)
            {
                updateLut();
                updateLutPending = false;
            }
            Graphics g = e.Graphics;
            int index = 0;
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int px = x * entryWidth;
                    int py = y * entryHeight;
                    if (index >= mapSize)
                    {
                        g.FillRectangle(Brushes.LightGray, px, py, entryWidth, entryHeight);
                    }
                    else if ((index <= finalC && index >= initialC) || (index >= finalC && index <= initialC))
                    {
                        using var br = new SolidBrush(ControlPaint.Light(c[index]));
                        g.FillRectangle(br, px, py, entryWidth, entryHeight);
                        g.DrawRectangle(Pens.White, px, py, entryWidth, entryHeight);
                        g.DrawLine(Pens.Black, px + entryWidth - 1, py, px + entryWidth - 1, py + entryHeight);
                        g.DrawLine(Pens.Black, px, py + entryHeight - 1, px + entryWidth - 1, py + entryHeight - 1);
                    }
                    else
                    {
                        using var br = new SolidBrush(c[index]);
                        g.FillRectangle(br, px, py, entryWidth, entryHeight);
                        g.DrawRectangle(Pens.White, px, py, entryWidth - 1, entryHeight - 1);
                        g.DrawLine(Pens.Black, px, py, px + entryWidth - 1, py);
                        g.DrawLine(Pens.Black, px, py, px, py + entryHeight - 1);
                    }
                    index++;
                }
            }
        }
    }
}
