using System.Windows.Forms;

namespace ImageK.Plugin.Frame
{
    public class PlugInFrame : Form, PlugIn
    {
        public PlugInFrame()
        {
            FormClosed += (s, e) => WindowManager.removeWindow(this);
        }

        public PlugInFrame(string title)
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
