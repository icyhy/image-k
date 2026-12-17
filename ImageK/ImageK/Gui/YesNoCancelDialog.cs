using System;
using System.Drawing;
using System.Windows.Forms;

namespace ImageK.Gui
{
    /** A modal dialog box with a message and "Yes", "No" and "Cancel" buttons. */
    public class YesNoCancelDialog : Form
    {
        private readonly Button yesB, noB, cancelB;
        private bool _cancelPressed, _yesPressed;

        public YesNoCancelDialog(Form parent, string title, string msg)
            : this(parent, title, msg, "  Yes  ", "  No  ")
        {
        }

        public YesNoCancelDialog(Form parent, string title, string msg, string yesLabel, string noLabel)
        {
            Text = title ?? "";
            msg = msg ?? "";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var root = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(12)
            };

            var message = new Label
            {
                Text = msg,
                AutoSize = true,
                Font = new Font("Segoe UI", 10f),
                Margin = new Padding(4, 4, 4, 12)
            };
            root.Controls.Add(message);

            var btnPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true
            };

            if (msg.StartsWith("Save", StringComparison.Ordinal))
            {
                yesB = new Button { Text = "  Save  ", AutoSize = true };
                noB = new Button { Text = "Don't Save", AutoSize = true };
                cancelB = new Button { Text = "  Cancel  ", AutoSize = true };
            }
            else
            {
                yesB = new Button { Text = yesLabel ?? "Yes", AutoSize = true };
                noB = new Button { Text = noLabel ?? "No", AutoSize = true };
                cancelB = new Button { Text = " Cancel ", AutoSize = true };
            }

            yesB.Click += (s, e) => { _yesPressed = true; closeDialog(); };
            noB.Click += (s, e) => { closeDialog(); };
            cancelB.Click += (s, e) => { _cancelPressed = true; closeDialog(); };

            btnPanel.Controls.Add(yesB);
            btnPanel.Controls.Add(noB);
            btnPanel.Controls.Add(cancelB);
            root.Controls.Add(btnPanel);
            Controls.Add(root);

            KeyDown += onKeyDown;
            FormClosing += (s, e) =>
            {
                if (!_yesPressed && DialogResult == DialogResult.None)
                    _cancelPressed = false;
            };

            string opts = Macro.GetOptions();
            if (opts != null)
            {
                if (opts.IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0)
                    _cancelPressed = true;
                else if (opts.IndexOf("no", StringComparison.OrdinalIgnoreCase) >= 0 || opts.IndexOf("nan", StringComparison.OrdinalIgnoreCase) >= 0)
                    _yesPressed = false;
                else
                    _yesPressed = true;
                return;
            }

            if (IJ.GetInstance() != null || parent != null)
            {
                if (parent != null)
                    ShowDialog(parent);
                else
                    ShowDialog();
            }
        }

        private void onKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Y || e.KeyCode == Keys.S)
            {
                _yesPressed = true;
                closeDialog();
            }
            else if (e.KeyCode == Keys.N || e.KeyCode == Keys.D)
            {
                closeDialog();
            }
            else if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.C)
            {
                _cancelPressed = true;
                closeDialog();
                IJ.resetEscape();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                if (cancelB.Focused) _cancelPressed = true;
                else if (!noB.Focused) _yesPressed = true;
                closeDialog();
            }
        }

        public bool cancelPressed() => _cancelPressed;

        public bool yesPressed() => _yesPressed;

        public void closeDialog()
        {
            Close();
            Dispose();
        }
    }
}
