using System;
using System.Collections.Generic;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements the AddSlice, DeleteSlice and "Stack to Images" commands. */
    public class StackEditor : PlugIn
    {
        ImagePlus imp;
        int nSlices, width, height;

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null) return;
            nSlices = imp.getStackSize();
            width = imp.getWidth();
            height = imp.getHeight();
            arg = arg ?? "";

            if (arg.Equals("add"))
                addSlice();
            else if (arg.Equals("delete"))
                deleteSlice();
            else if (arg.Equals("toimages"))
                convertStackToImages(imp);
        }

        void addSlice()
        {
            if (imp.isHyperStack() || imp.isComposite())
            {
                addHyperstackChannelSliceOrFrame();
                return;
            }
            if (!imp.Lock()) return;
            try
            {
                int id = 0;
                ImageStack stack = imp.getStack();
                if (stack.size() == 1)
                    id = imp.getID();
                ImageProcessor ip = imp.getProcessor();
                int n = imp.getCurrentSlice();
                if (IJ.altKeyDown()) n--;
                stack.addSlice(null, ip.createProcessor(width, height), n);
                imp.setStack(null, stack);
                imp.setSlice(n + 1);
                imp.changes = true;
                if (id != 0 && imp.getWindow() != null)
                    IJ.selectWindow(id);
            }
            finally
            {
                imp.Unlock();
            }
        }

        void deleteSlice()
        {
            if (nSlices < 2)
            {
                IJ.error("\"Delete Slice\" requires a stack");
                return;
            }
            if (imp.isHyperStack() || (imp.isComposite() && nSlices == imp.getNChannels()))
            {
                deleteHyperstackChannelSliceOrFrame();
                return;
            }
            if (!imp.Lock()) return;
            try
            {
                ImageStack stack = imp.getStack();
                int n = imp.getCurrentSlice();
                stack.deleteSlice(n);
                if (stack.size() == 1)
                {
                    string label = stack.getSliceLabel(1);
                    if (label != null) imp.setProp("Slice_Label", label);
                }
                imp.setStack(null, stack);
                if (n-- < 1) n = 1;
                imp.setSlice(n);
                imp.changes = true;
            }
            finally
            {
                imp.Unlock();
            }
        }

        void addHyperstackChannelSliceOrFrame()
        {
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            int c1 = imp.getChannel();
            int z1 = imp.getSlice();
            int t1 = imp.getFrame();
            string[] choices = { "channel", "slice", "frame" };
            string choice = choices[0];
            if (frames > 1 && slices == 1)
                choice = "frame";
            else if (slices > 1)
                choice = "slice";
            GenericDialog gd = new GenericDialog("Add");
            gd.addChoice("Add", choices, choice);
            gd.addCheckbox("Prepend", false);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            choice = gd.getNextChoice();
            bool prepend = gd.getNextBoolean();
            if (!imp.Lock())
                return;
            try
            {
                ImageStack stack = imp.getStack();
                if (choice.Equals("frame"))
                {
                    int index = imp.getStackIndex(channels, slices, t1);
                    if (prepend) index = 0;
                    for (int i = 0; i < channels * slices; i++)
                    {
                        ImageProcessor ip = stack.getProcessor(1).duplicate();
                        ip.setColor(0); ip.fill();
                        stack.addSlice(null, ip, index);
                    }
                    frames++;
                }
                else if (choice.Equals("slice"))
                {
                    for (int t = frames; t >= 1; t--)
                    {
                        int index = imp.getStackIndex(channels, z1, t);
                        if (prepend) index = (t - 1) * channels * slices;
                        for (int i = 0; i < channels; i++)
                        {
                            ImageProcessor ip = stack.getProcessor(1).duplicate();
                            ip.setColor(0); ip.fill();
                            stack.addSlice(null, ip, index);
                        }
                    }
                    slices++;
                }
                else if (choice.Equals("channel"))
                {
                    int index = imp.getStackIndex(c1, slices, frames);
                    int minIndex = 1;
                    if (prepend)
                    {
                        index = channels * slices * frames - channels;
                        minIndex = 0;
                    }
                    while (index >= minIndex)
                    {
                        ImageProcessor ip = stack.getProcessor(1).duplicate();
                        ip.setColor(0); ip.fill();
                        stack.addSlice(null, ip, index);
                        index -= channels;
                    }
                    channels++;
                }
                imp.setStack(stack, channels, slices, frames);
                imp.repaintWindow();
                if (prepend)
                {
                    imp.setPosition(channels, slices, frames);
                    imp.setPosition(1, 1, 1);
                }
                imp.changes = true;
            }
            finally
            {
                imp.Unlock();
            }
        }

        void deleteHyperstackChannelSliceOrFrame()
        {
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            int c1 = imp.getChannel();
            int z1 = imp.getSlice();
            int t1 = imp.getFrame();
            var list = new List<string>();
            if (channels > 1) list.Add("channel");
            if (slices > 1) list.Add("slice");
            if (frames > 1) list.Add("frame");
            if (list.Count == 0) return;
            string[] choices = list.ToArray();
            string choice = choices[0];
            if (frames > 1 && slices == 1 && list.Contains("frame"))
                choice = "frame";
            else if (slices > 1 && list.Contains("slice"))
                choice = "slice";
            string options = Macro.GetOptions();
            if (IJ.isMacro() && options != null && !options.Contains("delete="))
                Macro.setOptions(options.Contains("delete") ? "delete=frame" : "delete=slice");
            if (IJ.isMacro() && options == null && (imp.isComposite() && imp.getStackSize() == imp.getNChannels()))
                Macro.setOptions("delete=channel");
            GenericDialog gd = new GenericDialog("Delete");
            gd.addChoice("Delete current", choices, choice);
            gd.showDialog();
            if (gd.wasCanceled()) return;
            choice = gd.getNextChoice();
            if (!imp.Lock()) return;
            try
            {
                ImageStack stack = imp.getStack();
                if (choice.Equals("frame"))
                {
                    for (int z = slices; z >= 1; z--)
                    {
                        int index = imp.getStackIndex(channels, z, t1);
                        for (int i = 0; i < channels; i++)
                            stack.deleteSlice(index - i);
                    }
                    frames--;
                }
                else if (choice.Equals("slice"))
                {
                    for (int t = frames; t >= 1; t--)
                    {
                        int index = imp.getStackIndex(channels, z1, t);
                        for (int i = 0; i < channels; i++)
                            stack.deleteSlice(index - i);
                    }
                    slices--;
                }
                else if (choice.Equals("channel"))
                {
                    int index = imp.getStackIndex(c1, slices, frames);
                    while (index > 0)
                    {
                        stack.deleteSlice(index);
                        index -= channels;
                    }
                    channels--;
                }
                imp.setStack(stack, channels, slices, frames);
                imp.repaintWindow();
                imp.changes = true;
            }
            finally
            {
                imp.Unlock();
            }
        }

        public void convertImagesToStack()
        {
            new ImagesToStack().run("");
        }

        public void convertStackToImages(ImagePlus imp)
        {
            if (imp == null) return;
            nSlices = imp.getStackSize();
            if (nSlices < 2)
            {
                IJ.error("\"Convert Stack to Images\" requires a stack\n" + imp);
                return;
            }
            if (!imp.Lock())
                return;
            try
            {
                ImageStack stack = imp.getStack();
                int size = stack.size();
                if (size > 30 && !IJ.isMacro())
                {
                    bool ok = IJ.showMessageWithCancel("Convert to Images?",
                        "Are you sure you want to convert this\nstack to " + size + " separate windows?");
                    if (!ok)
                        return;
                }
                Calibration cal = imp.getCalibration();
                Overlay overlay = imp.getOverlay();
                for (int i = 1; i <= size; i++)
                {
                    string label = stack.getShortSliceLabel(i);
                    if (label != null && (label.Contains("/") || label.Contains("\\") || label.Contains(":")))
                        label = null;
                    string title = !string.IsNullOrEmpty(label) ? label : getTitle(imp, i);
                    ImageProcessor ip = stack.getProcessor(i);
                    ImagePlus imp2 = new ImagePlus(title, ip);
                    imp2.setCalibration(cal);
                    string info = stack.getSliceLabel(i);
                    if (info != null && !info.Equals(label))
                        imp2.setProperty("Info", info);
                    imp2.setIJMenuBar(i == size);
                    if (overlay != null)
                    {
                        Overlay overlay2 = new Overlay();
                        for (int j = 0; j < overlay.size(); j++)
                        {
                            Roi roi = overlay.get(j);
                            if (roi.getPosition() == i)
                            {
                                Roi cloned = (Roi)roi.clone();
                                cloned.setPosition(0);
                                overlay2.add(cloned);
                            }
                        }
                        if (overlay2.size() > 0)
                            imp2.setOverlay(overlay2);
                    }
                    imp2.Show();
                }
                imp.changes = false;
                ImageWindow win = imp.getWindow();
                if (win != null)
                    win.close();
                else if (Interpreter.isBatchMode())
                    Interpreter.removeBatchModeImage(imp);
            }
            finally
            {
                imp.Unlock();
            }
        }

        string getTitle(ImagePlus imp, int n)
        {
            string digits = "00000000" + n;
            return getShortTitle(imp) + "-" + digits.Substring(digits.Length - 4);
        }

        private string getShortTitle(ImagePlus imp)
        {
            string title = imp.getTitle() ?? "Image";
            int index = title.IndexOf(' ');
            if (index > -1)
                title = title.Substring(0, index);
            index = title.LastIndexOf('.');
            if (index > 0)
                title = title.Substring(0, index);
            return title;
        }
    }
}
