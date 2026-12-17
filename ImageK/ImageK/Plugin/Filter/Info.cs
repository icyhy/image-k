using System;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /**
     * @deprecated replaced by ImageK.Plugin.ImageInfo
     */
    public class Info : BasePlugInFilter
    {
        private ImagePlus? imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
        }

        public string getImageInfo(ImagePlus imp, ImageProcessor ip)
        {
            ImageInfo info = new ImageInfo();
            return info.getImageInfo(imp);
        }
    }
}
