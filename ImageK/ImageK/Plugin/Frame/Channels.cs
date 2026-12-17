using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;

namespace ImageK.Plugin.Frame
{
    /** Displays the ImageJ "Channels" dialog. */
    public class Channels : PlugInDialog
    {
        private static readonly string[] modes =
        {
            "Composite", "Color", "Grayscale", "---------",
            "Composite Max", "Composite Min", "Composite Invert"
        };
        private const int COMP = 0, COLOR = 1, GRAY = 2, DIVIDER = 3, MAX = 4, MIN = 5, INVERT = 6;
        private static readonly string[] menuItems =
        {
            "Make Composite", "Create RGB Image", "Split Channels", "Merge Channels...",
            "Show LUT", "Invert LUTs", "-", "Red", "Green", "Blue", "Cyan", "Magenta", "Yellow", "Grays"
        };
        private static readonly string moreLabel = "More \u00bb";

        public const string help = "<html>"
            + "<h1>Composite Display Modes</h1>"
            + "<ul>"
            + "<li><u>Composite</u> - Creates an RGB image for each channel based on its LUT and sums R/G/B values (clipped at 255).<br>"
            + "<li><u>Composite Max</u> - Uses the maximum R/G/B values across active channels.<br>"
            + "<li><u>Composite Min</u> - Uses the minimum R/G/B values across active channels.<br>"
            + "<li><u>Composite Invert</u> - Subtracts inverted-LUT channel absorptions from 255.<br>"
            + "</ul>"
            + "<h1>More\u00bb Commands</h1>"
            + "<ul>"
            + "<li><u>Make Composite</u> - Converts an RGB image into a three channel composite image.<br>"
            + "<li><u>Create RGB Image</u> - Creates an RGB version of a multichannel image.<br>"
            + "<li><u>Split Channels</u> - Splits a multichannel image into separate images.<br>"
            + "<li><u>Merge Channels</u> - Combines multiple images into a single multichannel image.<br>"
            + "<li><u>Red, Green, Blue, Cyan, Magenta, Yellow, Grays</u> - Updates the current channel's LUT.<br>"
            + "</ul></html>";

        private ComboBox choice;
        private CheckBox[] checkbox;
        private Button helpButton, moreButton;
        private static Channels instance;
        private static Point? location;
        private ContextMenuStrip pm;
        private bool _updating;

        public Channels()
            : base("Channels")
        {
            if (instance != null && !instance.IsDisposed)
            {
                WindowManager.toFront(instance);
                return;
            }
            WindowManager.addWindow(this);
            instance = this;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var root = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(12)
            };

            choice = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 145
            };
            choice.Items.AddRange(modes);
            choice.SelectedIndex = 0;
            choice.SelectedIndexChanged += onModeChanged;
            root.Controls.Add(choice);

            CompositeImage ci = getImage();
            int nCheckBoxes = ci != null ? ci.getNChannels() : 3;
            if (nCheckBoxes > CompositeImage.MAX_CHANNELS)
                nCheckBoxes = CompositeImage.MAX_CHANNELS;
            checkbox = new CheckBox[nCheckBoxes];
            for (int i = 0; i < nCheckBoxes; i++)
            {
                int idx = i;
                checkbox[i] = new CheckBox
                {
                    Text = "Channel " + (i + 1),
                    Checked = true,
                    AutoSize = true,
                    Margin = new Padding(12, 2, 4, i == nCheckBoxes - 1 ? 8 : 2)
                };
                checkbox[i].CheckedChanged += (s, e) =>
                {
                    if (!_updating)
                        setChannelActive(idx, checkbox[idx].Checked);
                };
                root.Controls.Add(checkbox[i]);
            }

            var btnPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true
            };
            helpButton = new Button { Text = "Help", AutoSize = true };
            helpButton.Click += (s, e) => new HTMLDialog("Channels", help, false);
            moreButton = new Button { Text = moreLabel, AutoSize = true };
            moreButton.Click += (s, e) => pm?.Show(moreButton, new Point(0, moreButton.Height));
            btnPanel.Controls.Add(helpButton);
            btnPanel.Controls.Add(moreButton);
            root.Controls.Add(btnPanel);
            Controls.Add(root);

            pm = new ContextMenuStrip();
            foreach (string item in menuItems)
            {
                if (item == "-")
                    pm.Items.Add(new ToolStripSeparator());
                else
                {
                    string cmd = item;
                    var mi = new ToolStripMenuItem(cmd);
                    mi.Click += (s, e) => runPopupCommand(cmd);
                    pm.Items.Add(mi);
                }
            }

            update();

            if (location.HasValue)
            {
                StartPosition = FormStartPosition.Manual;
                Location = location.Value;
            }
            else
            {
                StartPosition = FormStartPosition.CenterScreen;
            }

            if (IJ.GetInstance() != null)
                Show();
        }

        public void update()
        {
            CompositeImage ci = getImage();
            if (ci == null || checkbox == null)
                return;
            int n = checkbox.Length;
            int nChannels = ci.getNChannels();
            if (nChannels != n && nChannels <= CompositeImage.MAX_CHANNELS && IJ.GetInstance() != null)
            {
                instance = null;
                location = Location;
                close();
                _ = new Channels();
                return;
            }
            _updating = true;
            try
            {
                bool[] active = ci.getActiveChannels();
                for (int i = 0; i < checkbox.Length && i < active.Length; i++)
                    checkbox[i].Checked = active[i];

                string cmode = ci.getProp("CompositeProjection");
                int cindex = COMP;
                if (cmode != null)
                {
                    if (cmode.Contains("Max") || cmode.Contains("max")) cindex = MAX;
                    else if (cmode.Contains("Min") || cmode.Contains("min")) cindex = MIN;
                    else if (cmode.Contains("Invert") || cmode.Contains("invert")) cindex = INVERT;
                }
                int index = 0;
                switch (ci.getMode())
                {
                    case IJ.COMPOSITE: index = cindex; break;
                    case IJ.COLOR: index = COLOR; break;
                    case IJ.GRAYSCALE: index = GRAY; break;
                }
                if (index >= 0 && index < choice.Items.Count)
                    choice.SelectedIndex = index;
            }
            finally
            {
                _updating = false;
            }
        }

        public static void updateChannels()
        {
            if (instance != null && !instance.IsDisposed)
                instance.update();
        }

        private static CompositeImage getImage()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            return (imp != null && imp.isComposite()) ? (CompositeImage)imp : null;
        }

        private void onModeChanged(object sender, EventArgs e)
        {
            if (_updating)
                return;
            setDisplayModeIndex(choice.SelectedIndex);
        }

        public void setDisplayModeIndex(int index)
        {
            ImagePlus imp = ensureComposite(WindowManager.getCurrentImage());
            if (imp == null || !imp.isComposite())
                return;
            CompositeImage ci = (CompositeImage)imp;
            string cstr = null;
            int cmode = IJ.COMPOSITE;
            switch (index)
            {
                case COMP:
                case DIVIDER:
                    cmode = IJ.COMPOSITE;
                    cstr = "Sum";
                    break;
                case COLOR:
                    cmode = IJ.COLOR;
                    break;
                case GRAY:
                    cmode = IJ.GRAYSCALE;
                    break;
                case MAX:
                    cmode = IJ.COMPOSITE;
                    cstr = "Max";
                    break;
                case MIN:
                    cmode = IJ.COMPOSITE;
                    cstr = "Min";
                    break;
                case INVERT:
                    cmode = IJ.COMPOSITE;
                    cstr = "Invert";
                    break;
            }
            if (cstr != null && !(cstr.Equals("Sum", StringComparison.Ordinal) && ci.getProp("CompositeProjection") == null))
                ci.setProp("CompositeProjection", cstr);
            ci.setMode(cmode);
            ci.updateImage();
            ci.updateAndDraw();
        }

        public void setChannelActive(int channelIndex, bool state)
        {
            ImagePlus imp = ensureComposite(WindowManager.getCurrentImage());
            if (imp == null || !imp.isComposite())
                return;
            CompositeImage ci = (CompositeImage)imp;
            if (channelIndex < 0 || channelIndex >= CompositeImage.MAX_CHANNELS)
                return;
            if (ci.getMode() == IJ.COMPOSITE)
            {
                bool[] active = ci.getActiveChannels();
                active[channelIndex] = state;
            }
            else if (state)
            {
                imp.setPosition(channelIndex + 1, imp.getSlice(), imp.getFrame());
            }
            ci.updateImage();
            ci.updateAndDraw();
        }

        private static ImagePlus ensureComposite(ImagePlus imp)
        {
            if (imp == null)
                return null;
            if (imp.isComposite())
                return imp;
            int channels = imp.getNChannels();
            if (channels == 1 && imp.getStackSize() <= 4)
                channels = imp.getStackSize();
            if (imp.getBitDepth() == 24 || (channels > 1 && channels < CompositeImage.MAX_CHANNELS))
            {
                GenericDialog gd = new GenericDialog(imp.getTitle());
                gd.addMessage("Convert to multichannel composite image?");
                gd.showDialog();
                if (gd.wasCanceled())
                    return null;
                IJ.doCommand("Make Composite");
                return WindowManager.getCurrentImage();
            }
            IJ.error("Channels", "A composite image is required.");
            return null;
        }

        private static void runPopupCommand(string command)
        {
            if (string.IsNullOrEmpty(command))
                return;
            if (command.Equals("Create RGB Image", StringComparison.Ordinal))
                IJ.run("Stack to RGB");
            else
                IJ.run(command);
        }

        public static Form getInstance() => null;

        public override void close()
        {
            if (!IsDisposed)
                location = Location;
            instance = null;
            base.close();
        }
    }
}
