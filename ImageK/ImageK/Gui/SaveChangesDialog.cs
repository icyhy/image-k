using System;
using System.Drawing;
using System.Windows.Forms;

namespace ImageK.Gui
{
    /** A modal dialog box with a message and "Save", "Don't Save" and "Cancel" buttons. */
    public class SaveChangesDialog : Form
    {
        private readonly Button dontSave, cancel, save;
        private bool _cancelPressed, _savePressed;

        public SaveChangesDialog(Form parent, string fileName)
        {
            Text = "Save?";
            fileName = fileName ?? "";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            string msg = fileName.StartsWith("Save ", StringComparison.Ordinal)
                ? fileName
                : (fileName.Length > 22 ? $"Save changes to\n\"{fileName}\"?" : $"Save changes to \"{fileName}\"?");

            var root = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(12)
            };

            var label = new Label
            {
                Text = msg,
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Margin = new Padding(4, 4, 4, 12)
            };
            root.Controls.Add(label);

            var btnPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true
            };
            save = new Button { Text = "  Save  ", AutoSize = true };
            dontSave = new Button { Text = "Don't Save", AutoSize = true };
            cancel = new Button { Text = "  Cancel  ", AutoSize = true };

            save.Click += (s, e) => { _savePressed = true; closeDialog(); };
            dontSave.Click += (s, e) => { closeDialog(); };
            cancel.Click += (s, e) => { _cancelPressed = true; closeDialog(); };

            btnPanel.Controls.Add(save);
            btnPanel.Controls.Add(dontSave);
            btnPanel.Controls.Add(cancel);
            root.Controls.Add(btnPanel);
            Controls.Add(root);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    _cancelPressed = true;
                    closeDialog();
                    IJ.resetEscape();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    _savePressed = true;
                    closeDialog();
                }
            };

            if (IJ.isMacro())
                return;

            if (IJ.GetInstance() != null || parent != null)
            {
                if (parent != null)
                    ShowDialog(parent);
                else
                    ShowDialog();
            }
        }

        public bool cancelPressed()
        {
            if (_cancelPressed)
                Macro.abort();
            return _cancelPressed;
        }

        public bool savePressed() => _savePressed;

        public void closeDialog()
        {
            Close();
            Dispose();
        }
    }
}
