using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Process;

namespace ImageK.Plugin
{
    /**
     * This plugin implements the Image/Color/Arrange Channels command,
     * which allows the user to change the order of channels.
     */
    public class ChannelArranger : PlugIn
    {
        private ThumbnailsPanel thumbNails;
        private string patternString;
        private string allowedDigits;
        private TextBox orderField;
        private int nChannels;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            nChannels = imp.getNChannels();
            if (nChannels == 1)
            {
                IJ.error("Channel Arranger", "Image must have more than one channel");
                return;
            }
            if (nChannels > 9)
            {
                IJ.error("Channel Arranger", "This command does not work with more than 9 channels.");
                return;
            }
            patternString = "1234567890".Substring(0, nChannels);
            allowedDigits = patternString;
            GenericDialog gd = new GenericDialog("Arrange Channels");
            if (Macro.GetOptions() == null && IJ.GetInstance() != null)
            {
                thumbNails = new ThumbnailsPanel(imp);
                var panel = new Panel { AutoSize = true };
                panel.Controls.Add(thumbNails);
                gd.addPanel(panel);
            }
            gd.addStringField("New channel order:", allowedDigits);
            ArrayList fields = gd.getStringFields();
            if (fields != null && fields.Count > 0 && fields[0] is TextBox tb)
            {
                orderField = tb;
                orderField.TextChanged += OnOrderTextChanged;
            }
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            string newOrder = gd.getNextString();
            int nChannels2 = newOrder.Length;
            if (nChannels2 == 0)
                return;
            for (int i = 0; i < nChannels2; i++)
            {
                if (!char.IsDigit(newOrder[i]))
                {
                    IJ.error("Channel Arranger", "Non-digit in new order string: \"" + newOrder + "\"");
                    return;
                }
            }
            if (nChannels2 < nChannels && IJ.GetInstance() != null && Macro.GetOptions() == null)
            {
                string msg = "The number of channels will be reduced from " + nChannels + " to " + nChannels2 + ".";
                if (!IJ.showMessageWithCancel("Reduce Number of Channels?", msg))
                    return;
            }
            Point? location = imp.getWindow() != null ? imp.getWindow().Location : null;
            int[] newOrder2 = new int[nChannels2];
            for (int i = 0; i < nChannels2; i++)
                newOrder2[i] = newOrder[i] - '0';

            ImagePlus imp2 = run(imp, newOrder2);
            imp2.copyAttributes(imp);
            if (location.HasValue)
                ImageWindow.setNextLocation(location.Value.X, location.Value.Y);
            imp2.changes = true;
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                imp2.Show();
            else
                WindowManager.setTempCurrentImage(imp2);
        }

        /** Changes the order of the channels in a hyperstack. */
        public static ImagePlus run(ImagePlus img, int[] newOrder)
        {
            int channel = img.getChannel();
            int slice = img.getSlice();
            int frame = img.getFrame();
            ImagePlus[] channels = ChannelSplitter.split(img);
            int nChannels2 = newOrder.Length;
            if (nChannels2 > channels.Length)
                nChannels2 = channels.Length;
            ImagePlus[] channels2 = new ImagePlus[nChannels2];
            for (int i = 0; i < nChannels2; i++)
            {
                int index = newOrder[i] - 1;
                if (index < 0 || index >= channels.Length)
                    throw new ArgumentException("value out of range:" + newOrder[i]);
                channels2[i] = channels[index];
            }
            ImagePlus img2 = nChannels2 == 1
                ? channels2[0]
                : RGBStackMerge.mergeChannels(channels2, false);

            int mode2 = IJ.COLOR;
            if (img.isComposite())
                mode2 = ((CompositeImage)img).getMode();
            if (img2.isComposite())
                ((CompositeImage)img2).setMode(mode2);
            if (channel <= nChannels2)
            {
                int channel2 = newOrder[channel - 1];
                img2.setPosition(channel2, slice, frame);
            }
            Overlay overlay = img.getOverlay();
            if (overlay != null)
            {
                for (int i = 0; i < overlay.size(); i++)
                {
                    Roi roi = overlay.get(i);
                    int c = roi.getCPosition();
                    int z = roi.getZPosition();
                    int t = roi.getTPosition();
                    if (c >= 1 && c <= nChannels2)
                        roi.setPosition(newOrder[c - 1], z, t);
                }
                img2.setOverlay(overlay);
            }
            img2.setProperty("Info", img.getProperty("Info"));
            img.changes = false;
            img.close();
            return img2;
        }

        private void OnOrderTextChanged(object sender, EventArgs e)
        {
            if (orderField == null)
                return;
            string typed = orderField.Text ?? "";
            if (typed.Length > nChannels)
            {
                orderField.Text = patternString;
                return;
            }
            for (int jj = 0; jj < typed.Length; jj++)
            {
                string digit = typed.Substring(jj, 1);
                int found = typed.IndexOf(digit, jj + 1, StringComparison.Ordinal);
                if (found != -1 || allowedDigits.IndexOf(digit, StringComparison.Ordinal) == -1)
                {
                    orderField.Text = patternString;
                    return;
                }
            }
            patternString = typed;
            if (thumbNails != null)
            {
                thumbNails.setSequence(patternString);
                thumbNails.Invalidate();
            }
        }
    }

    internal class ThumbnailsPanel : Panel
    {
        private readonly CompositeImage cImp;
        private readonly int iconSize = 100;
        private readonly int iconWidth = 100, iconHeight = 100;
        private readonly int dx = 0, dy = 0;
        private readonly int separatorY = 6, marginY = 10, marginX = 44;
        private readonly int nChannels;
        private int channelUnderCursor;
        private string seq = "1234567890";
        private readonly int currentChannel, currentSlice, currentFrame;

        public ThumbnailsPanel(ImagePlus imp)
        {
            if (!imp.isComposite())
                return;
            DoubleBuffered = true;
            cImp = (CompositeImage)imp;
            currentChannel = cImp.getChannel();
            currentSlice = cImp.getSlice();
            currentFrame = cImp.getFrame();
            channelUnderCursor = currentChannel;
            int ww = cImp.getWidth();
            int hh = cImp.getHeight();
            if (ww > hh)
            {
                iconHeight = iconWidth * hh / ww;
                dy = (iconWidth - iconHeight) / 2;
            }
            else if (ww < hh)
            {
                iconWidth = iconHeight * ww / hh;
                dx = (iconHeight - iconWidth) / 2;
            }
            nChannels = cImp.getNChannels();
            seq = seq.Substring(0, nChannels);
            Size = new Size((nChannels + 1) * iconSize, 2 * iconSize + 30);
            MouseMove += OnMouseMove;
            MouseDown += OnMouseDown;
        }

        public void setSequence(string s) => seq = s;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (cImp == null)
                return;
            Graphics g = e.Graphics;
            int savedMode = cImp.getMode();
            if (savedMode == IJ.COMPOSITE)
                cImp.setMode(IJ.COLOR);

            using Font font = new Font("SansSerif", 10f);
            for (int chn = 1; chn <= nChannels; chn++)
            {
                cImp.setPositionWithoutUpdate(chn, currentSlice, currentFrame);
                cImp.updateImage();
                ImageProcessor ipSmall = cImp.getProcessor().resize(iconWidth, iconHeight, true);
                using Bitmap bmp = new Bitmap(ipSmall.createImage());
                int index = chn - 1;
                int y1 = marginY;
                for (int row = 0; row < 2; row++)
                {
                    if (index >= 0)
                    {
                        int xx = index * iconSize + marginX;
                        g.DrawImage(bmp, xx + dx, y1 + dy, iconWidth, iconHeight);
                        g.DrawRectangle(Pens.LightGray, xx, y1, iconSize, iconSize);
                        g.FillRectangle(Brushes.LightGray, xx + iconSize / 2 - 4, y1 + iconSize - 22, 18, 18);
                        g.DrawRectangle(Pens.Black, xx + iconSize / 2 - 4, y1 + iconSize - 22, 18, 18);
                        g.DrawString(chn.ToString(), font, Brushes.Black, xx + 50, y1 + iconSize - 20);
                        index = seq.IndexOf(chn.ToString(), StringComparison.Ordinal);
                        if (index >= 0 && seq.IndexOf(chn.ToString(), index + 1, StringComparison.Ordinal) != -1)
                            index = -1;
                    }
                    y1 += iconSize + separatorY;
                }
            }
            int yLabel = marginY + iconSize - 20;
            g.DrawString("Old:", font, Brushes.Black, 6, yLabel);
            yLabel += iconSize + separatorY;
            g.DrawString("New:", font, Brushes.Black, 6, yLabel);

            if (savedMode == IJ.COMPOSITE)
                cImp.setMode(savedMode);
            cImp.setPosition(currentChannel, currentSlice, currentFrame);
            cImp.updateImage();
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            int x = e.X - marginX;
            int y = e.Y - marginY;
            if (x < 0 || x > nChannels * iconSize || y < 0 || y > iconSize * 2 + separatorY)
            {
                Cursor = Cursors.Default;
                channelUnderCursor = 0;
            }
            else
            {
                int chn = x / iconSize + 1;
                if (y > iconSize)
                {
                    if (chn <= seq.Length)
                        chn = "1234567890".IndexOf(seq[chn - 1]) + 1;
                    else
                        chn = 0;
                }
                if (y > 2 * iconSize + separatorY)
                    chn = 0;
                channelUnderCursor = chn;
            }
            Cursor = channelUnderCursor > 0 ? Cursors.Hand : Cursors.Default;
        }

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (channelUnderCursor <= 0 || cImp == null)
                return;
            var menu = new ContextMenuStrip();
            string[] lutNames = "Grays,-,Red,Green,Blue,Yellow,Magenta,Cyan,-,Fire,Ice,Spectrum,3-3-2 RGB,Red/Green".Split(',');
            foreach (string name in lutNames)
            {
                if (name == "-")
                    menu.Items.Add(new ToolStripSeparator());
                else
                {
                    var item = new ToolStripMenuItem(name);
                    item.Click += (s, _) =>
                    {
                        cImp.setPosition(channelUnderCursor, currentSlice, currentFrame);
                        IJ.run(cImp, name, "");
                        Invalidate();
                    };
                    menu.Items.Add(item);
                }
            }
            menu.Show(this, e.Location);
        }
    }
}
