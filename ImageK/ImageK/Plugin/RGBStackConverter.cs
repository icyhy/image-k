using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Converts a 2 or 3 slice stack, or a hyperstack, to RGB. */
    public class RGBStackConverter : PlugIn, DialogListener
    {
        private int channels1, slices1, frames1;
        private int slices2, frames2;
        private int width, height;
        private double imageSize;
        private static bool staticKeep = true;
        private bool keep;
        private ImagePlus image;

        public void run(string arg)
        {
            ImagePlus imp = image ?? IJ.getImage();
            if (imp == null)
                return;
            if (!IJ.isMacro())
                keep = staticKeep;
            CompositeImage cimg = imp.isComposite() ? (CompositeImage)imp : null;
            int size = imp.getStackSize();
            if ((size < 2 || size > 3) && cimg == null)
            {
                IJ.error("A 2 or 3 image stack, or a HyperStack, required");
                return;
            }
            int type = imp.getType();
            if (cimg == null && !(type == ImagePlus.GRAY8 || type == ImagePlus.GRAY16))
            {
                IJ.error("8-bit or 16-bit grayscale stack required");
                return;
            }
            if (!imp.Lock())
                return;
            Undo.reset();
            string title = imp.getTitle() + " (RGB)";
            if (cimg != null)
                compositeToRGB(cimg, title);
            else if (type == ImagePlus.GRAY16)
                sixteenBitsToRGB(imp);
            else
            {
                ImagePlus imp2 = imp.createImagePlus();
                imp2.setStack(title, imp.getStack());
                global::ImageK.Process.ImageConverter ic = new global::ImageK.Process.ImageConverter(imp2);
                ic.convertRGBStackToRGB();
                if (IJ.GetInstance() != null || imp.getWindow() != null)
                    imp2.Show();
            }
            imp.Unlock();
        }

        /** Converts the specified multi-channel (composite) image to RGB. */
        public static void convertToRGB(ImagePlus imp)
        {
            if (imp == null || !imp.isComposite())
                throw new ArgumentException("Multi-channel image required");
            RGBStackConverter converter = new RGBStackConverter();
            ImageWindow win = imp.getWindow();
            if (win != null)
                imp.hide();
            converter.image = imp;
            converter.run("");
            if (win != null)
                imp.Show();
        }

        private void compositeToRGB(CompositeImage imp, string title)
        {
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            int images = channels * slices * frames;
            if (channels == images)
            {
                compositeImageToRGB(imp, title);
                return;
            }
            width = imp.getWidth();
            height = imp.getHeight();
            imageSize = width * height * 4.0 / (1024.0 * 1024.0);
            channels1 = imp.getNChannels();
            slices1 = slices2 = imp.getNSlices();
            frames1 = frames2 = imp.getNFrames();
            if (image != null)
            {
                slices2 = slices1;
                frames2 = frames1;
                keep = false;
            }
            else if (!showDialog())
            {
                return;
            }
            string title2 = keep ? WindowManager.getUniqueName(imp.getTitle()) : imp.getTitle();
            ImagePlus imp2 = imp.createHyperStack(title2, 1, slices2, frames2, 24);
            convertHyperstack(imp, imp2);
            if (imp.getWindow() == null && !keep)
            {
                imp.setImage(imp2);
                imp.setOverlay(imp2.getOverlay());
                return;
            }
            imp2.setOpenAsHyperStack(slices2 > 1 || frames2 > 1);
            object info = imp.getProperty("Info");
            if (info != null)
                imp2.setProperty("Info", info);
            imp2.setProperties(imp.getPropertiesAsArray());
            if (IJ.GetInstance() != null || imp.getWindow() != null)
                imp2.Show();
            if (!keep)
            {
                imp.changes = false;
                imp.close();
            }
        }

        public void convertHyperstack(ImagePlus imp, ImagePlus imp2)
        {
            int slices = imp2.getNSlices();
            int frames = imp2.getNFrames();
            int c1 = imp.getChannel();
            int z1 = imp.getSlice();
            int t1 = imp.getFrame();
            ImageStack stack2 = imp2.getStack();
            imp.setPositionWithoutUpdate(c1, 1, 1);
            bool hsbStack = imp.getProp("HSB_Stack") != null;
            for (int z = 1; z <= slices; z++)
            {
                int zUse = slices == 1 ? z1 : z;
                for (int t = 1; t <= frames; t++)
                {
                    int tUse = frames == 1 ? t1 : t;
                    imp.setPositionWithoutUpdate(c1, zUse, tUse);
                    bool isHSB = hsbStack && imp.getNChannels() == 3;
                    int n2 = imp2.getStackIndex(1, z, t);
                    if (isHSB)
                    {
                        ImagePlus hsbImp = new Duplicator().run(imp, 1, 3, zUse, zUse, tUse, tUse);
                        global::ImageK.Process.ImageConverter ic = new global::ImageK.Process.ImageConverter(hsbImp);
                        ic.convertHSBToRGB();
                        stack2.setPixels(hsbImp.getProcessor().getPixels(), n2);
                    }
                    else
                    {
                        if (imp is CompositeImage ci)
                            ci.updateImage();
                        Image img = imp.getImage();
                        stack2.setPixels((new ColorProcessor(img)).getPixels(), n2);
                    }
                }
            }
            imp.setPosition(c1, z1, t1);
            imp2.resetStack();
            imp2.setPosition(1, 1, 1);

            Overlay overlay = imp.getOverlay();
            if (overlay != null)
            {
                int firstC = c1, lastC = c1, firstZ = z1, lastZ = z1, firstT = t1, lastT = t1;
                if (imp.isComposite() && ((CompositeImage)imp).getMode() == IJ.COMPOSITE)
                {
                    firstC = 1;
                    lastC = imp.getNChannels();
                }
                if (slices2 > 1) { firstZ = 1; lastZ = slices2; }
                if (frames2 > 1) { firstT = 1; lastT = frames2; }
                Overlay overlay2 = overlay.duplicate();
                if (slices2 > 1 && frames2 > 1)
                    overlay2.crop(firstC, lastC, firstZ, lastZ, firstT, lastT);
                else
                    overlay2.crop(c1, c1, firstZ, lastZ, firstT, lastT);
                imp2.setOverlay(overlay2);
            }
        }

        private void compositeImageToRGB(CompositeImage imp, string title)
        {
            if (imp.getMode() == IJ.COMPOSITE)
            {
                ImagePlus imp2 = imp.createImagePlus();
                imp.updateImage();
                imp2.setProcessor(title, new ColorProcessor(imp.getImage()));
                Overlay overlay = imp.getOverlay();
                Overlay overlay2 = null;
                if (overlay != null)
                {
                    overlay2 = overlay.duplicate();
                    overlay2.crop(1, imp.getNChannels());
                    imp2.setOverlay(overlay2);
                }
                if (image != null && imp.getWindow() == null)
                {
                    imp.setImage(imp2);
                    imp.setOverlay(overlay2);
                }
                else if (IJ.GetInstance() != null || imp.getWindow() != null)
                {
                    imp2.Show();
                }
                return;
            }
            ImageStack stack = new ImageStack(imp.getWidth(), imp.getHeight());
            int c = imp.getChannel();
            int n = imp.getNChannels();
            for (int i = 1; i <= n; i++)
            {
                imp.setPositionWithoutUpdate(i, 1, 1);
                imp.updateImage();
                stack.addSlice(null, new ColorProcessor(imp.getImage()));
            }
            imp.setPosition(c, 1, 1);
            ImagePlus imp2Out = imp.createImagePlus();
            imp2Out.setStack(title, stack);
            object info = imp.getProperty("Info");
            if (info != null)
                imp2Out.setProperty("Info", info);
            imp2Out.setProperties(imp.getPropertiesAsArray());
            Overlay ov = imp.getOverlay();
            Overlay ov2 = null;
            if (ov != null)
            {
                ov2 = ov.duplicate();
                ov2.crop(1, imp.getNChannels());
                imp2Out.setOverlay(ov2);
            }
            if (image != null && imp.getWindow() == null)
            {
                imp.setImage(imp2Out);
                imp.setOverlay(ov2);
            }
            else if (IJ.GetInstance() != null || imp.getWindow() != null)
            {
                imp2Out.Show();
                imp2Out.setSlice(c);
            }
        }

        private void sixteenBitsToRGB(ImagePlus imp)
        {
            Roi roi = imp.getRoi();
            Rectangle r = roi != null ? roi.getBounds() : new Rectangle(0, 0, imp.getWidth(), imp.getHeight());
            ImageStack stack1 = imp.getStack();
            ImageStack stack2 = new ImageStack(r.Width, r.Height);
            for (int i = 1; i <= stack1.getSize(); i++)
            {
                ImageProcessor ip = stack1.getProcessor(i);
                ip.setRoi(r);
                ImageProcessor ip2 = ip.crop();
                ip2 = ip2.convertToByte(true);
                stack2.addSlice(null, ip2);
            }
            ImagePlus imp2 = imp.createImagePlus();
            imp2.setStack(imp.getTitle() + " (RGB)", stack2);
            global::ImageK.Process.ImageConverter ic = new global::ImageK.Process.ImageConverter(imp2);
            ic.convertRGBStackToRGB();
            if (IJ.GetInstance() != null || imp.getWindow() != null)
                imp2.Show();
        }

        private bool showDialog()
        {
            GenericDialog gd = new GenericDialog("Convert to RGB");
            gd.setInsets(10, 20, 5);
            gd.addMessage("Create RGB image with:");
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
            if (gd.wasCanceled())
                return false;
            if (slices1 != 1) slices2 = gd.getNextBoolean() ? slices1 : 1;
            if (frames1 != 1) frames2 = gd.getNextBoolean() ? frames1 : 1;
            keep = gd.getNextBoolean();
            if (!IJ.isMacro()) staticKeep = keep;
            return true;
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (slices1 != 1) slices2 = gd.getNextBoolean() ? slices1 : 1;
            if (frames1 != 1) frames2 = gd.getNextBoolean() ? frames1 : 1;
            keep = gd.getNextBoolean();
            if (!IJ.isMacro()) staticKeep = keep;
            if (gd.getMessage() is Label lbl)
                lbl.Text = getNewDimensions();
            return true;
        }

        private string getNewDimensions()
        {
            string s = width + "x" + height;
            if (slices2 > 1) s += "x" + slices2;
            if (frames2 > 1) s += (slices2 == 1 ? "x1x" : "x") + frames2;
            s += " (" + (int)Math.Round(imageSize * slices2 * frames2) + "MB)";
            return s;
        }
    }
}
