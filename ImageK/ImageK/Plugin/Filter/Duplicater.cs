using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /**
     * @deprecated
     * replaced by ImageK.Plugin.Duplicator class
     */
    public class Duplicater : BasePlugInFilter
    {
        private ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
        }

        public ImagePlus duplicateStack(ImagePlus imp, string newTitle)
        {
            ImagePlus imp2 = new Duplicator().run(imp);
            imp2.setTitle(newTitle);
            return imp2;
        }

        public ImagePlus duplicateSubstack(ImagePlus imp, string newTitle, int first, int last)
        {
            ImagePlus imp2 = new Duplicator().run(imp, first, last);
            imp2.setTitle(newTitle);
            return imp2;
        }
    }
}
