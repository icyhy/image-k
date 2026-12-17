using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the File/New/Hyperstack command. */
    public class HyperStackMaker : PlugIn
    {
        private static string defaults = "8-bit Color 400 300 3 4 5 1";
        private static readonly string[] types = { "8-bit", "16-bit", "32-bit", "RGB" };
        private static readonly string[] modes = { "Composite", "Color", "Grayscale" };
        private static string title = "HyperStack";
        private string type, mode;
        private int width, height, c, z, t;
        private bool label;

        public void run(string arg)
        {
            string defaults2 = Prefs.get("hyperstack.new", defaults);
            if (Macro.GetOptions() != null)
                defaults2 = defaults;
            string[] prefs = (defaults2 ?? defaults).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (prefs.Length < 8)
                prefs = defaults.Split(' ');
            type = prefs[0];
            mode = prefs[1];
            width = (int)Tools.parseDouble(prefs[2], 400);
            height = (int)Tools.parseDouble(prefs[3], 300);
            c = (int)Tools.parseDouble(prefs[4], 3);
            z = (int)Tools.parseDouble(prefs[5], 4);
            t = (int)Tools.parseDouble(prefs[6], 5);
            int labelInt = (int)Tools.parseDouble(prefs[7], 1);
            label = labelInt == 1;
            if (!showDialog())
                return;
            string type2 = type;
            if (label)
                type2 += " ramp label";
            if (mode.Equals("Composite"))
                type2 += " composite";
            else if (mode.Equals("Color"))
                type2 += " color";
            else if (mode.Equals("Grayscale"))
                type2 += " grayscale";
            ImagePlus imp = IJ.createImage(title, type2, width, height, c, z, t);
            WindowManager.CheckForDuplicateName = true;
            imp.Show();
            if (Macro.GetOptions() == null)
            {
                defaults2 = type + " " + mode + " " + width + " " + height + " " + c + " " + z + " " + t + " " + (label ? "1" : "0");
                Prefs.set("hyperstack.new", defaults2);
            }
        }

        private bool showDialog()
        {
            string options = IJ.isMacro() ? Macro.GetOptions() : null;
            if (options != null && options.Contains("title="))
                Macro.setOptions(options.Replace("title=", "name="));
            GenericDialog gd = new GenericDialog("New Hyperstack...");
            gd.addStringField("Name:", title, 12);
            gd.addChoice("Type:", types, type);
            gd.addChoice("Display mode:", modes, mode);
            gd.addNumericField("Width:", width, 0, 5, "pixels");
            gd.addNumericField("Height:", height, 0, 5, "pixels");
            gd.addNumericField("Channels (c):", c, 0, 5, "");
            gd.addNumericField("Slices (z):", z, 0, 5, "");
            gd.addNumericField("Frames (t):", t, 0, 5, "");
            gd.addCheckbox("Label images", label);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            title = gd.getNextString();
            type = gd.getNextChoice();
            mode = gd.getNextChoice();
            width = (int)gd.getNextNumber();
            height = (int)gd.getNextNumber();
            c = (int)gd.getNextNumber();
            if (c < 1) c = 1;
            z = (int)gd.getNextNumber();
            if (z < 1) z = 1;
            t = (int)gd.getNextNumber();
            if (t < 1) t = 1;
            label = gd.getNextBoolean();
            if (width < 1 || height < 1)
            {
                IJ.error("New Image", "Width and height must be >0");
                return false;
            }
            return true;
        }

        public static void labelHyperstack(ImagePlus imp)
        {
            int width = imp.getWidth();
            int height = imp.getHeight();
            int c = imp.getNChannels();
            int z = imp.getNSlices();
            int t = imp.getNFrames();
            ImageStack stack = imp.getStack();
            Overlay overlay = new Overlay();
            int n = stack.size();
            int channel = 1, slice = 1, frame = 1;
            bool rgb = imp.getBitDepth() == 24;
            bool hyperstack = imp.isHyperStack();
            Color[] chanColors = { Color.Red, Color.Lime, Color.Blue, Color.White, Color.Cyan, Color.Magenta, Color.Yellow };
            for (int i = 1; i <= n; i++)
            {
                string lbl = "\"" + channel + "," + slice + "," + frame + "\"";
                stack.setSliceLabel(lbl, i);
                int yloc = Math.Min(30, height / 2);
                IJ.showProgress(i, n);
                ImageProcessor ip = stack.getProcessor(i);
                ip.setAntialiasedText(true);
                if (height > 60)
                {
                    ip.setColor(Color.Black);
                    ip.setRoi(0, 0, width, yloc);
                    ip.fill();
                    ip.setRoi(0, yloc + 25, width, height - (yloc + 25));
                    ip.fill();
                    ip.resetRoi();
                }
                if (rgb && channel <= chanColors.Length)
                    ip.setColor(chanColors[channel - 1]);
                else
                    ip.setColor(Color.White);
                Font font = new Font("SansSerif", 24f, FontStyle.Regular);
                ip.setFont(font);
                string text = "c=" + IJ.pad(channel, 3) + ", z=" + IJ.pad(slice, 3) + ", t=" + IJ.pad(frame, 3) + ", i=" + IJ.pad(i, 4);
                if (!hyperstack)
                    text = IJ.pad(i, 4);
                TextRoi roi = new TextRoi(5, Math.Max(0, yloc - 28), text, font);
                roi.setStrokeColor(Color.White);
                if (hyperstack || c > 1)
                    roi.setPosition(channel, slice, frame);
                else
                    roi.setPosition(i);
                overlay.add(roi);

                if (!rgb && width >= 180 && height >= 90)
                {
                    int boxY = yloc + 30;
                    int size = 20;
                    ip.setValue(channel); ip.setRoi(size, boxY, size, size); ip.fill();
                    ip.setColor(Color.White); ip.drawRect(size, boxY, size, size);
                    ip.setValue(slice); ip.setRoi(size * 3, boxY, size, size); ip.fill();
                    ip.setColor(Color.White); ip.drawRect(size * 3, boxY, size, size);
                    ip.setValue(frame); ip.setRoi(size * 5, boxY, size, size); ip.fill();
                    ip.setColor(Color.White); ip.drawRect(size * 5, boxY, size, size);
                    ip.setValue(i); ip.setRoi(size * 7, boxY, size, size); ip.fill();
                    ip.setColor(Color.White); ip.drawRect(size * 7, boxY, size, size);
                    ip.resetRoi();
                }

                channel++;
                if (channel > c)
                {
                    channel = 1;
                    slice++;
                    if (slice > z)
                    {
                        slice = 1;
                        frame++;
                        if (frame > t) frame = 1;
                    }
                }
            }
            imp.setOverlay(overlay);
        }
    }
}
