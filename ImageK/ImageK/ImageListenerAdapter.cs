using System;

namespace ImageK
{
    /**
     * An Adapter class for the ImageListener interface. Note ImageListenerAdapter
     * supports notification when an ImagePlus gets saved.
     *
     * With this adapter you need only override the methods that you require
     * notification for.
     */
    public class ImageListenerAdapter : ImageListener
    {
        public virtual void imageOpened(ImagePlus imp)
        {
        }

        public virtual void imageClosed(ImagePlus imp)
        {
        }

        public virtual void imageUpdated(ImagePlus imp)
        {
        }

        public virtual void imageSaved(ImagePlus imp)
        {
        }
    }
}
