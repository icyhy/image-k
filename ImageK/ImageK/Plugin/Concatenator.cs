using System;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin, which concatenates two or more images or stacks,
     *  implements the Image/Stacks/Tools/Concatenate command.
     */
    public class Concatenator : PlugIn
    {
        public string pluginName = "Concatenator";
        public int maxEntries = 18;
        private static bool all_option = false;
        private bool keep = false;
        private static bool keep_option = false;
        private bool batch = false;
        private bool macro = false;
        private bool im4D = true;
        private static bool im4D_option = true;
        private string[] imageTitles;
        private ImagePlus[] images;
        private const string none = "-- None --";
        private string newtitle = "Untitled";
        private ImagePlus newImp;
        private int stackSize;
        private double min = 0, max = float.MaxValue;
        private int maxWidth, maxHeight;

        public void run(string arg)
        {
            macro = !string.IsNullOrEmpty(arg);
            if (!showDialog())
                return;
            newImp = concatenate(images, keep);
            if (newImp != null)
                newImp.Show();
        }

        public ImagePlus run()
        {
            if (!showDialog())
                return null;
            newImp = createHypervol();
            return newImp;
        }

        public static ImagePlus run(ImagePlus img1, ImagePlus img2)
        {
            return new Concatenator().concatenate(new[] { img1, img2 }, false);
        }

        public static ImagePlus run(ImagePlus img1, ImagePlus img2, ImagePlus img3)
        {
            return new Concatenator().concatenate(new[] { img1, img2, img3 }, false);
        }

        public static ImagePlus run(ImagePlus img1, ImagePlus img2, ImagePlus img3, ImagePlus img4)
        {
            return new Concatenator().concatenate(new[] { img1, img2, img3, img4 }, false);
        }

        public static ImagePlus run(ImagePlus img1, ImagePlus img2, ImagePlus img3, ImagePlus img4, ImagePlus img5)
        {
            return new Concatenator().concatenate(new[] { img1, img2, img3, img4, img5 }, false);
        }

        public static ImagePlus run(ImagePlus[] images)
        {
            return new Concatenator().concatenate(images, false);
        }

        public ImagePlus concatenate(ImagePlus[] ims, bool keepIms)
        {
            if (ims == null || ims.Length == 0)
                return null;
            images = ims;
            imageTitles = new string[ims.Length];
            for (int i = 0; i < ims.Length; i++)
            {
                if (ims[i] != null)
                {
                    imageTitles[i] = ims[i].getTitle();
                }
                else
                {
                    IJ.error(pluginName, "Null ImagePlus passed to concatenate(...) method");
                    return null;
                }
            }
            keep = keepIms;
            batch = true;
            ImagePlus imp0 = images[0];
            if (imp0.isComposite() || imp0.getNChannels() > 1)
                newImp = concatenateHyperstacks(images, newtitle, keep);
            else
                newImp = createHypervol();
            if (imp0 != null && newImp != null)
                newImp.setProperty("Info", imp0.getProperty("Info"));
            return newImp;
        }

        public ImagePlus concatenate(ImagePlus imp1, ImagePlus imp2, bool keep)
        {
            return concatenate(new[] { imp1, imp2 }, keep);
        }

        private ImagePlus createHypervol()
        {
            bool firstImage = true;
            ImageStack concat_Stack = null;
            stackSize = 0;
            int dataType = 0;
            Calibration cal = null;
            int count = 0;
            findMaxDimensions(images);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == null) continue;
                ImagePlus currentImp = images[i];
                if (firstImage)
                {
                    cal = currentImp.getCalibration();
                    stackSize = currentImp.getNSlices();
                    dataType = currentImp.getType();
                    ColorModel cm = currentImp.getProcessor().getColorModel();
                    concat_Stack = new ImageStack(maxWidth, maxHeight, cm);
                    min = currentImp.getProcessor().getMin();
                    max = currentImp.getProcessor().getMax();
                    firstImage = false;
                }

                if (currentImp.getNSlices() != stackSize)
                    im4D = false;
                if (currentImp.getType() != dataType)
                {
                    IJ.log("Omitting " + imageTitles[i] + " - image type not matched");
                    continue;
                }

                bool duplicated = isDuplicated(currentImp, i);
                concat(concat_Stack, currentImp.getStack(), keep || duplicated);
                imageTitles[count] = currentImp.getTitle();
                if (!(keep || duplicated))
                {
                    currentImp.changes = false;
                    currentImp.close();
                }
                count++;
            }
            if (concat_Stack == null || concat_Stack.getSize() == 0)
                return null;
            ImagePlus imp = new ImagePlus(newtitle, concat_Stack);
            imp.setCalibration(cal);
            imp.setProperty("Number of Stacks", count);
            imp.setProperty("Image Titles", imageTitles);
            imp.getProcessor().setMinAndMax(min, max);
            if (im4D && stackSize > 0)
            {
                imp.setDimensions(1, stackSize, imp.getStackSize() / stackSize);
                imp.setOpenAsHyperStack(true);
            }
            return imp;
        }

        private void concat(ImageStack stack3, ImageStack stack1, bool dup)
        {
            int slice = 1;
            int size = stack1.getSize();
            for (int i = 1; i <= size; i++)
            {
                ImageProcessor ip = stack1.getProcessor(slice);
                string label = stack1.getSliceLabel(slice);
                if (dup)
                {
                    ip = ip.duplicate();
                    slice++;
                }
                else
                {
                    stack1.deleteSlice(slice);
                }
                ImageProcessor ip2 = ip;
                if (ip.getWidth() != maxWidth || ip.getHeight() != maxHeight)
                {
                    ip2 = ip.createProcessor(maxWidth, maxHeight);
                    ip2.insert(ip, (maxWidth - ip.getWidth()) / 2, (maxHeight - ip.getHeight()) / 2);
                }
                stack3.addSlice(label, ip2);
            }
        }

        public ImagePlus concatenateHyperstacks(ImagePlus[] images, string newTitle, bool keep)
        {
            int n = images.Length;
            int width = images[0].getWidth();
            int height = images[0].getHeight();
            int bitDepth = images[0].getBitDepth();
            int channels = images[0].getNChannels();
            int slices = images[0].getNSlices();
            int frames = images[0].getNFrames();
            bool concatSlices = slices > 1 && frames == 1;
            bool keepCalibration = true;
            Calibration cal = images[0].getCalibration();
            maxWidth = width;
            maxHeight = height;

            for (int i = 1; i < n; i++)
            {
                if (images[i].getNFrames() > 1)
                    concatSlices = false;
                if (images[i].getBitDepth() != bitDepth ||
                    images[i].getNChannels() != channels ||
                    (!concatSlices && images[i].getNSlices() != slices))
                {
                    IJ.error(pluginName, "Images do not all have the same dimensions or type");
                    return null;
                }
                Calibration cal2 = images[i].getCalibration();
                if (cal2.pixelWidth != cal.pixelWidth ||
                    cal2.pixelHeight != cal.pixelHeight ||
                    cal2.pixelDepth != cal.pixelDepth)
                    keepCalibration = false;
                if (images[i].getWidth() > maxWidth)
                    maxWidth = images[i].getWidth();
                if (images[i].getHeight() > maxHeight)
                    maxHeight = images[i].getHeight();
            }
            ImageStack stack2 = new ImageStack(maxWidth, maxHeight);
            int slices2 = 0, frames2 = 0;
            for (int i = 0; i < n; i++)
            {
                ImageStack stack = images[i].getStack();
                slices = images[i].getNSlices();
                if (concatSlices)
                {
                    slices2 += slices;
                    frames2 = frames;
                }
                else
                {
                    frames = images[i].getNFrames();
                    frames2 += frames;
                    slices2 = slices;
                }
                for (int f = 1; f <= frames; f++)
                {
                    for (int s = 1; s <= slices; s++)
                    {
                        for (int c = 1; c <= channels; c++)
                        {
                            int index = (f - 1) * channels * slices + (s - 1) * channels + c;
                            ImageProcessor ip = stack.getProcessor(index);
                            if (keep)
                                ip = ip.duplicate();
                            string label = stack.getSliceLabel(index);
                            ImageProcessor ip2 = ip;
                            if (ip.getWidth() != maxWidth || ip.getHeight() != maxHeight)
                            {
                                ip2 = ip.createProcessor(maxWidth, maxHeight);
                                ip2.insert(ip, (maxWidth - ip.getWidth()) / 2, (maxHeight - ip.getHeight()) / 2);
                            }
                            stack2.addSlice(label, ip2);
                        }
                    }
                }
            }
            ImagePlus imp2 = new ImagePlus(newTitle, stack2);
            imp2.setDimensions(channels, slices2, frames2);
            if (channels > 1)
            {
                int mode = 0;
                if (images[0].isComposite())
                    mode = ((CompositeImage)images[0]).getMode();
                imp2 = new CompositeImage(imp2, mode);
                ((CompositeImage)imp2).copyLuts(images[0]);
            }
            if (channels > 1 && frames2 > 1)
                imp2.setOpenAsHyperStack(true);
            if (keepCalibration)
                imp2.setCalibration(cal);
            if (!keep)
            {
                for (int i = 0; i < n; i++)
                {
                    images[i].changes = false;
                    images[i].close();
                }
            }
            return imp2;
        }

        private bool showDialog()
        {
            batch = Interpreter.isBatchMode();
            macro = macro || (IJ.isMacro() && Macro.GetOptions() != null);
            if (macro)
            {
                string options = Macro.GetOptions();
                if (options != null && options.Contains("stack1") && options.Contains("stack2"))
                    Macro.setOptions(options.Replace("stack", "image"));
                int macroImageCount = 0;
                options = Macro.GetOptions() ?? "";
                while (options.Contains("image" + (macroImageCount + 1)))
                    macroImageCount++;
                if (macroImageCount > 0)
                    maxEntries = macroImageCount;
            }

            int[] wList = WindowManager.getIDList();
            if (wList == null)
            {
                IJ.error("No windows are open.");
                return false;
            }
            if (wList.Length < 2)
            {
                IJ.error("Two or more windows must be open");
                return false;
            }
            int nImages = wList.Length;
            string[] titles = new string[nImages];
            string[] titles_none = new string[nImages + 1];
            for (int i = 0; i < nImages; i++)
            {
                ImagePlus imp = WindowManager.getImage(wList[i]);
                titles[i] = imp != null ? imp.getTitle() : "";
                titles_none[i] = titles[i];
            }
            titles_none[nImages] = none;

            GenericDialog gd = new GenericDialog(pluginName);
            gd.addCheckbox("All_open windows", all_option);
            gd.addChoice("Image1:", titles, titles[0]);
            gd.addChoice("Image2:", titles, titles[1]);
            int limit = (nImages + 1) < maxEntries ? (nImages + 1) : maxEntries;
            for (int i = 2; i < limit; i++)
                gd.addChoice("Image" + (i + 1) + ":", titles_none, titles_none[i]);
            gd.addStringField("Title:", newtitle, 16);
            gd.addCheckbox("Keep original images", keep_option);
            gd.addCheckbox("Open as 4D_image", im4D_option);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            bool all_windows = gd.getNextBoolean();
            all_option = all_windows;
            gd.setSmartRecording(true);
            newtitle = gd.getNextString();
            gd.setSmartRecording(false);
            keep = gd.getNextBoolean();
            keep_option = keep;
            im4D = gd.getNextBoolean();
            im4D_option = im4D;

            ImagePlus[] tmpImpArr = new ImagePlus[nImages + 1];
            string[] tmpStrArr = new string[nImages + 1];
            int count = 0;
            for (int i = 0; i <= nImages; i++)
            {
                int index;
                if (all_windows)
                {
                    index = i;
                }
                else
                {
                    if (i == limit) break;
                    gd.setSmartRecording(i == nImages);
                    index = gd.getNextChoiceIndex();
                }
                if (index < 0 || index >= nImages) break;
                if (!string.IsNullOrEmpty(titles[index]))
                {
                    tmpStrArr[count] = titles[index];
                    tmpImpArr[count] = WindowManager.getImage(wList[index]);
                    count++;
                }
            }
            if (count < 2)
            {
                IJ.error(pluginName, "Please select at least 2 images");
                return false;
            }
            imageTitles = new string[count];
            images = new ImagePlus[count];
            Array.Copy(tmpStrArr, 0, imageTitles, 0, count);
            Array.Copy(tmpImpArr, 0, images, 0, count);
            return true;
        }

        bool isDuplicated(ImagePlus imp, int index)
        {
            int length = images.Length;
            for (int i = index + 1; i < length; i++)
                if (imp == images[i]) return true;
            return false;
        }

        public void setIm5D(bool b)
        {
            im4D_option = b;
            im4D = b;
        }

        private void findMaxDimensions(ImagePlus[] images)
        {
            bool first = true;
            int dataType = 0;
            maxWidth = maxHeight = 0;
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == null) continue;
                ImagePlus currentImp = images[i];
                if (first)
                {
                    dataType = currentImp.getType();
                    first = false;
                }
                if (currentImp.getType() != dataType)
                    continue;
                if (currentImp.getWidth() > maxWidth)
                    maxWidth = currentImp.getWidth();
                if (currentImp.getHeight() > maxHeight)
                    maxHeight = currentImp.getHeight();
            }
        }
    }
}
