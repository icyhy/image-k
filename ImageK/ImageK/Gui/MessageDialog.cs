using System.Drawing;
using System.Windows.Forms;

namespace ImageK.Gui
{
    /** A modal dialog box that displays information. */
    public class MessageDialog : Form
    {
        protected Button button;
        protected Label label;
        private bool _escapePressed;

        public MessageDialog(Form parent, string title, string message)
        {
            Text = title ?? "";
            message = message ?? "";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            double scale = Prefs.getGuiScale();
            if (scale <= 0) scale = 1.0;

            var root = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(15)
            };

            label = new Label
            {
                Text = message,
                AutoSize = true,
                Font = new Font("Segoe UI", (float)(10.0 * scale)),
                Margin = new Padding(4, 4, 4, 12)
            };
            root.Controls.Add(label);

            button = new Button
            {
                Text = "  OK  ",
                AutoSize = true,
                Anchor = AnchorStyles.None
            };
            button.Click += (s, e) => { Close(); Dispose(); };
            root.Controls.Add(button);
            Controls.Add(root);

            KeyDown += (s, e) =>
            {
                _escapePressed = e.KeyCode == Keys.Escape;
                if (e.KeyCode == Keys.Enter || _escapePressed)
                {
                    Close();
                    Dispose();
                }
            };

            if (!IJ.isMacro() && (IJ.GetInstance() != null || parent != null))
            {
                if (parent != null)
                    ShowDialog(parent);
                else
                    ShowDialog();
            }
        }

        public bool escapePressed() => _escapePressed;
    }
}
