using System;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Saves the current ROI outline to a file. */
    public class RoiWriter : BasePlugInFilter
    {
        ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + ROI_REQUIRED + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            try
            {
                saveRoi(imp);
            }
            catch (IOException e)
            {
                string msg = e.Message;
                if (string.IsNullOrEmpty(msg))
                    msg = "" + e;
                IJ.error("ROI Writer", msg);
            }
        }

        public void saveRoi(ImagePlus imp)
        {
            Roi roi = imp.getRoi();
            if (roi == null)
                throw new ArgumentException("ROI required");
            string name = roi.getName();
            if (name == null)
                name = imp.getTitle();
            SaveDialog sd = new SaveDialog("Save Selection...", name, ".roi");
            name = sd.getFileName();
            if (name == null)
                return;
            string dir = sd.getDirectory();
            RoiEncoder re = new RoiEncoder(dir + name);
            re.write(roi);
            if (name.EndsWith(".roi", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            roi.setName(name);
        }
    }
}
