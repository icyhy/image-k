using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ImageK.Gui
{
    /** Modal or non-modal dialog box that displays HTML-formatted help/information text. */
    public class HTMLDialog : Form
    {
        private bool _escapePressed;
        private readonly RichTextBox editorPane;
        private readonly bool modal = true;

        public HTMLDialog(string title, string message)
            : this(title, message, true)
        {
        }

        public HTMLDialog(Form parent, string title, string message)
            : this(title, message, true, parent)
        {
        }

        public HTMLDialog(string title, string message, bool modal, Form parent = null)
        {
            Text = title ?? "";
            this.modal = modal;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Size = new Size(640, "Channels".Equals(title, StringComparison.Ordinal) ? 560 : 420);

            editorPane = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 10f),
                Text = FormatHtmlAsText(message ?? "")
            };

            var south = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8, 6, 8, 6)
            };
            var okButton = new Button { Text = "OK", AutoSize = true };
            okButton.Click += (s, e) => dispose();
            south.Controls.Add(okButton);

            Controls.Add(editorPane);
            Controls.Add(south);

            KeyDown += (s, e) =>
            {
                _escapePressed = e.KeyCode == Keys.Escape;
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.W || _escapePressed)
                    dispose();
            };
            FormClosed += (s, e) =>
            {
                if (!this.modal)
                    WindowManager.removeWindow(this);
            };

            if (!IJ.isMacro() && (IJ.GetInstance() != null || parent != null))
            {
                if (!this.modal)
                {
                    WindowManager.addWindow(this);
                    Show();
                }
                else if (parent != null)
                {
                    ShowDialog(parent);
                }
                else
                {
                    ShowDialog();
                }
            }
        }

        public bool escapePressed() => _escapePressed;

        public string getPlainText() => editorPane.Text;

        public void dispose()
        {
            if (!modal)
                WindowManager.removeWindow(this);
            if (!IsDisposed)
            {
                Close();
                Dispose();
            }
        }

        // shortcut: render HTML help into readable plain text to avoid STA WebBrowser COM threading issues
        public static string FormatHtmlAsText(string html)
        {
            if (string.IsNullOrEmpty(html))
                return "";
            string s = Regex.Replace(html, @"<\s*br\s*/?\s*>", "\n", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<\s*/\s*(p|h1|h2|h3|ul|div|tr)\s*>", "\n\n", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<\s*li\s*>", "\n• ", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<[^>]+>", "");
            s = s.Replace("&nbsp;", " ").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&amp;", "&");
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }
    }
}
