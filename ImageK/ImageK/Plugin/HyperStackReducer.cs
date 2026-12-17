using System;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements the Image/HyperStacks/Reduce Dimensionality command. */
    public class HyperStackReducer : PlugIn, DialogListener
    {
        ImagePlus imp;
        int channels1, slices1, frames1;
        int channels2, slices2, frames2;
        double imageSize;
        static bool keep = true;

        public HyperStackReducer()
        {
        }

        public HyperStackReducer(ImagePlus imp)
        {
            this.imp = imp;
            if (imp != null)
            {
                channels1 = channels2 = imp.getNChannels();
                slices1 = slices2 = imp.getNSlices();
                frames1 = frames2 = imp.getNFrames();
            }
        }

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null) return;
            if (!imp.isHyperStack() && imp.getNChannels() == 1)
            {
                IJ.error("Reducer", "HyperStack required");
                return;
            }
            int width = imp.getWidth();
            int height = imp.getHeight();
            imageSize = width * height * imp.getBytesPerPixel() / (1024.0 * 1024.0);
            channels1 = channels2 = imp.getNChannels();
            slices1 = slices2 = imp.getNSlices();
            frames1 = frames2 = imp.getNFrames();
            int z0 = imp.getSlice();
            int t0 = imp.getFrame();
            if (!showDialog())
                return;
            string title2 = keep ? WindowManager.getUniqueName(imp.getTitle()) : imp.getTitle();
            ImagePlus imp2;
            if (keep)
            {
                string typeStr = imp.getBitDepth() == 24 ? "RGB" : imp.getBitDepth() + "-bit";
                imp2 = IJ.createImage(title2, typeStr, width, height, channels2 * slices2 * frames2);
                if (imp2 == null) return;
                imp2.setDimensions(channels2, slices2, frames2);
                imp2.setCalibration(imp.getCalibration());
                if (channels2 * slices2 * frames2 > 1)
                    imp2.setOpenAsHyperStack(true);
            }
            else
            {
                imp2 = imp.createHyperStack(title2, channels2, slices2, frames2, imp.getBitDepth());
            }
            imp2.setProperty("Info", imp.getProperty("Info"));
            imp2.setProperties(imp.getPropertiesAsArray());
            reduce(imp2);
            imp2.setDisplayRange(imp.getDisplayRangeMin(), imp.getDisplayRangeMax());
            if (imp.getWindow() == null && !keep)
            {
                imp.setImage(imp2);
                return;
            }
            imp2.Show();
            if (z0 > 1 || t0 > 1)
                imp2.setPosition(1, Math.Min(z0, slices2), Math.Min(t0, frames2));
            if (!keep)
            {
                imp.changes = false;
                imp.close();
            }
        }

        public void reduce(ImagePlus imp2)
        {
            channels2 = imp2.getNChannels();
            slices2 = imp2.getNSlices();
            frames2 = imp2.getNFrames();
            int channels = channels2;
            int slices = slices2;
            int frames = frames2;
            int c1 = imp.getChannel();
            int z1 = imp.getSlice();
            int t1 = imp.getFrame();
            ImageStack stack = imp.getStack();
            ImageStack stack2 = imp2.getStack();
            for (int cLoop = 1; cLoop <= channels; cLoop++)
            {
                int c = channels == 1 ? c1 : cLoop;
                LUT lut = imp.isComposite() ? ((CompositeImage)imp).getChannelLut() : imp.getProcessor().getLut();
                imp.setPositionWithoutUpdate(c, 1, 1);
                ImageProcessor ip = imp.getProcessor();
                double min = ip.getMin();
                double max = ip.getMax();
                for (int zLoop = 1; zLoop <= slices; zLoop++)
                {
                    int z = slices == 1 ? z1 : zLoop;
                    for (int tLoop = 1; tLoop <= frames; tLoop++)
                    {
                        int t = frames == 1 ? t1 : tLoop;
                        int n1 = imp.getStackIndex(c, z, t);
                        ip = stack.getProcessor(n1);
                        string label = stack.getSliceLabel(n1);
                        int n2 = imp2.getStackIndex(cLoop, zLoop, tLoop);
                        if (stack2.getPixels(n2) != null)
                            stack2.getProcessor(n2).insert(ip, 0, 0);
                        else
                            stack2.setPixels(ip.getPixels(), n2);
                        stack2.setSliceLabel(label, n2);
                    }
                }
                if (lut != null && !imp2.isComposite() && imp2.getBitDepth() != 24)
                    imp2.getProcessor().setColorModel(lut);
                imp2.getProcessor().setMinAndMax(min, max);
            }
            imp.setPosition(c1, z1, t1);
            if (imp2.getStack() != null && imp2.getStack().size() > 0) imp2.setProcessor(null, imp2.getStack().getProcessor(1));
            imp2.setPosition(1, 1, 1);
            Overlay overlay = imp.getOverlay();
            if (overlay != null && !imp.getHideOverlay())
                imp2.setOverlay(reduce(overlay));
        }

        private Overlay reduce(Overlay overlay)
        {
            int c1 = imp.getChannel();
            int z1 = imp.getSlice();
            int t1 = imp.getFrame();
            Overlay overlay2 = overlay.duplicate();
            if (channels2 == 1 && slices2 == slices1 && frames2 == frames1)
                overlay2.crop(c1, c1, 1, slices1, 1, frames1);
            else if (channels2 == channels1 && slices2 == 1 && frames2 == frames1)
                overlay2.crop(1, channels1, z1, z1, 1, frames1);
            else if (channels2 == channels1 && slices2 == slices1 && frames2 == 1)
                overlay2.crop(1, channels1, 1, slices1, t1, t1);
            else if (channels2 == channels1 && slices2 == 1 && frames2 == 1)
                overlay2.crop(1, channels1, z1, z1, t1, t1);
            else if (channels2 == 1 && slices2 == slices1 && frames2 == 1)
                overlay2.crop(c1, c1, 1, slices1, t1, t1);
            else if (channels2 == 1 && slices2 == 1 && frames2 == frames1)
                overlay2.crop(c1, c1, z1, z1, 1, frames1);
            else if (channels2 == 1 && slices2 == 1 && frames2 == 1)
                overlay2.crop(c1, c1, z1, z1, t1, t1);
            return overlay2;
        }

        bool showDialog()
        {
            GenericDialog gd = new GenericDialog("Reduce");
            gd.setInsets(10, 20, 5);
            gd.addMessage("Create image with:");
            gd.setInsets(0, 35, 0);
            if (channels1 != 1) gd.addCheckbox("Channels (" + channels1 + ")", true);
            gd.setInsets(0, 35, 0);
            if (slices1 != 1) gd.addCheckbox("Slices (" + slices1 + ")", true);
            gd.setInsets(0, 35, 0);
            if (frames1 != 1) gd.addCheckbox("Frames (" + frames1 + ")", true);
            gd.setInsets(5, 20, 0);
            gd.addMessage(getNewDimensions() + "      ");
            gd.setInsets(15, 20, 0);
            gd.addCheckbox("Keep source", keep);
            gd.addDialogListener(this);
            gd.showDialog();
            return !gd.wasCanceled();
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (channels1 != 1) channels2 = gd.getNextBoolean() ? channels1 : 1;
            if (slices1 != 1) slices2 = gd.getNextBoolean() ? slices1 : 1;
            if (frames1 != 1) frames2 = gd.getNextBoolean() ? frames1 : 1;
            keep = gd.getNextBoolean();
            return true;
        }

        string getNewDimensions()
        {
            string s = channels2 + "x" + slices2 + "x" + frames2;
            s += " (" + (int)Math.Round(imageSize * channels2 * slices2 * frames2) + "MB)";
            return s;
        }
    }
}
