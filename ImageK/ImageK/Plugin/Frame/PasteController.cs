using System;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin.Frame
{
    /** Implements ImageJ's Paste Control window. */
    public class PasteController : PlugInFrame
    {
        private static readonly string[] modeNames =
        {
            "Copy", "Blend", "Difference", "Transparent-white", "Transparent-zero",
            "AND", "OR", "XOR", "Add", "Subtract", "Multiply", "Divide", "Min", "Max"
        };
        private static readonly int[] blitterModes =
        {
            Blitter.COPY, Blitter.AVERAGE, Blitter.DIFFERENCE, Blitter.COPY_TRANSPARENT, Blitter.COPY_ZERO_TRANSPARENT,
            Blitter.AND, Blitter.OR, Blitter.XOR, Blitter.ADD, Blitter.SUBTRACT,
            Blitter.MULTIPLY, Blitter.DIVIDE, Blitter.MIN, Blitter.MAX
        };

        private readonly ComboBox pasteMode;
        private static PasteController instance;

        public PasteController()
            : base("Paste Control")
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
            StartPosition = FormStartPosition.CenterScreen;

            var panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                Padding = new Padding(8)
            };
            panel.Controls.Add(new Label { Text = "Transfer Mode:", AutoSize = true, Padding = new Padding(0, 4, 4, 0) });

            pasteMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
            pasteMode.Items.AddRange(modeNames);
            pasteMode.SelectedIndex = 0;
            pasteMode.SelectedIndexChanged += onModeChanged;
            panel.Controls.Add(pasteMode);
            Controls.Add(panel);

            Roi.setPasteMode(Blitter.COPY);

            if (IJ.GetInstance() != null)
                Show();
        }

        private void onModeChanged(object sender, EventArgs e)
        {
            int index = pasteMode.SelectedIndex;
            if (index < 0 || index >= blitterModes.Length)
                return;
            Roi.setPasteMode(blitterModes[index]);
            if (Recorder.OnRecord)
                Recorder.record("setPasteMode", modeNames[index]);
        }

        public void selectPasteMode(string name)
        {
            int mode = modeFromName(name);
            Roi.setPasteMode(mode);
            if (pasteMode != null)
            {
                for (int i = 0; i < modeNames.Length; i++)
                {
                    if (string.Equals(modeNames[i], name, StringComparison.OrdinalIgnoreCase))
                    {
                        pasteMode.SelectedIndex = i;
                        break;
                    }
                }
            }
        }

        public static int modeFromName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return Blitter.COPY;
            for (int i = 0; i < modeNames.Length; i++)
            {
                if (string.Equals(modeNames[i], name, StringComparison.OrdinalIgnoreCase))
                    return blitterModes[i];
            }
            return Blitter.COPY;
        }

        public override void close()
        {
            instance = null;
            base.close();
        }
    }
}
