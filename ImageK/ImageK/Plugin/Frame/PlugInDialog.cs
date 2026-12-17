using System.Windows.Forms;

namespace ImageK.Plugin.Frame
{
    /// <summary>
    /// This is a non-modal dialog that plugins can extend.
    /// </summary>
    public class PlugInDialog : Form, PlugIn
    {
        public PlugInDialog()
        {
            FormClosed += (s, e) => WindowManager.removeWindow(this);
        }

        public PlugInDialog(string title)
            : this()
        {
            Text = title;
        }

        public virtual void run(string arg)
        {
        }

        public virtual void close()
        {
            WindowManager.removeWindow(this);
            if (!IsDisposed)
            {
                Close();
                Dispose();
            }
        }
    }
}
