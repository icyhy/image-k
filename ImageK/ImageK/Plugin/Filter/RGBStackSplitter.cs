using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Deprecated; replaced by ImageK.Plugin.ChannelSplitter. */
    public class RGBStackSplitter : BasePlugInFilter
    {
        private ImagePlus imp;
        public ImageStack red, green, blue;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            new ChannelSplitter().run(arg);
            return DONE;
        }

        public override void run(ImageProcessor ip)
        {
        }

        /** Deprecated; replaced by ImageK.Plugin.ChannelSplitter. */
        public void split(ImagePlus imp)
        {
            WindowManager.setTempCurrentImage(imp);
            new ChannelSplitter().run("");
        }

        /** Deprecated; replaced by ChannelSplitter.splitRGB(). */
        public void split(ImageStack rgb, bool keepSource)
        {
            ImageStack[] channels = ChannelSplitter.splitRGB(rgb, keepSource);
            red = channels[0];
            green = channels[1];
            blue = channels[2];
        }
    }
}
