using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace ImageK.Gui
{
    /**
     * This is a non-modal dialog box used to ask the user to perform some task
     * while a macro or plugin is running. Implements waitForUser().
     */
    public class WaitForUserDialog : Form
    {
        protected Button button;
        protected Button cancelButton;
        protected Label label;
        protected static int xloc = -1, yloc = -1;
        private bool _escPressed;
        private readonly object _waitLock = new object();

        public WaitForUserDialog(string title, string text)
        {
            Text = title ?? "Action Required";
            if (text != null && text.StartsWith("IJ: ", StringComparison.Ordinal))
                text = text.Substring(4);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            TopMost = true;
            KeyPreview = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            if (xloc == -1)
                StartPosition = FormStartPosition.CenterScreen;
            else
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(xloc, yloc);
            }

            var root = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(10)
            };

            label = new Label
            {
                Text = text ?? "",
                AutoSize = true,
                MaximumSize = new Size(360, 0),
                Font = new Font("Segoe UI", 10f),
                Margin = new Padding(4, 4, 4, 10)
            };
            root.Controls.Add(label);

            var btnRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true
            };
            if (IJ.isMacro())
            {
                cancelButton = new Button { Text = " Cancel ", AutoSize = true };
                cancelButton.Click += (s, e) => { _escPressed = true; close(); };
                btnRow.Controls.Add(cancelButton);
            }
            button = new Button { Text = "  OK  ", AutoSize = true };
            button.Click += (s, e) => close();
            btnRow.Controls.Add(button);
            root.Controls.Add(btnRow);
            Controls.Add(root);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape)
                {
                    _escPressed = e.KeyCode == Keys.Escape;
                    close();
                }
            };
        }

        public WaitForUserDialog(string text)
            : this("Action Required", text)
        {
        }

        public void show()
        {
            if (IJ.GetInstance() == null)
                return;
            Show();
            if (InvokeRequired)
            {
                lock (_waitLock)
                {
                    Monitor.Wait(_waitLock);
                }
            }
            else
            {
                while (Visible && !IsDisposed)
                {
                    Application.DoEvents();
                    Thread.Sleep(15);
                }
            }
        }

        public void close()
        {
            lock (_waitLock)
            {
                Monitor.PulseAll(_waitLock);
            }
            if (!IsDisposed)
            {
                xloc = Location.X;
                yloc = Location.Y;
                Close();
                Dispose();
            }
        }

        public bool escPressed() => _escPressed;

        public Button getButton() => button;

        public static void setNextLocation(int x, int y)
        {
            xloc = x;
            yloc = y;
        }
    }
}
