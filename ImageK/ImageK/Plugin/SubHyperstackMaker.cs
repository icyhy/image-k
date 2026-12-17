using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Creates substacks of hyperstacks (C, Z, T ranges or lists). */
    public class SubHyperstackMaker : PlugIn
    {
        public void run(string arg)
        {
            ImagePlus input = WindowManager.getCurrentImage();
            if (input == null)
            {
                IJ.error("SubHyperstackMaker", "No image open.");
                return;
            }
            if (input.getStackSize() == 1)
            {
                IJ.error("SubHyperstackMaker", "Image is not a stack.");
                return;
            }
            int cCount = input.getNChannels();
            int zCount = input.getNSlices();
            int tCount = input.getNFrames();
            bool hasC = cCount > 1;
            bool hasZ = zCount > 1;
            bool hasT = tCount > 1;

            GenericDialog gd = new GenericDialog("Subhyperstack Maker");
            gd.addMessage("Enter a range (e.g. 2-14), a range with increment\n(e.g. 1-100-2) or a list (e.g. 7,9,25,27)", null, Color.DarkGray);
            if (hasC) gd.addStringField("Channels:", "1-" + cCount, 40);
            if (hasZ) gd.addStringField("Slices:", "1-" + zCount, 40);
            if (hasT) gd.addStringField("Frames:", "1-" + tCount, 40);
            gd.showDialog();
            if (gd.wasCanceled()) return;
            string cString = hasC ? gd.getNextString() : "1";
            string zString = hasZ ? gd.getNextString() : "1";
            string tString = hasT ? gd.getNextString() : "1";

            ImagePlus output = makeSubhyperstack(input, cString, zString, tString);
            output?.Show();
        }

        public static ImagePlus makeSubhyperstack(ImagePlus input, string cString, string zString, string tString)
        {
            List<int> cList = parseList(cString, input.getNChannels());
            List<int> zList = parseList(zString, input.getNSlices());
            List<int> tList = parseList(tString, input.getNFrames());
            return makeSubhyperstack(input, cList, zList, tList);
        }

        public static ImagePlus makeSubhyperstack(ImagePlus input, List<int> cList, List<int> zList, List<int> tList)
        {
            if (cList == null || cList.Count == 0)
                throw new ArgumentException("Must specify at least one channel");
            if (zList == null || zList.Count == 0)
                throw new ArgumentException("Must specify at least one slice");
            if (tList == null || tList.Count == 0)
                throw new ArgumentException("Must specify at least one frame");

            ImageStack inputStack = input.getImageStack();
            int cCount = input.getNChannels();
            int zCount = input.getNSlices();
            int tCount = input.getNFrames();

            foreach (int c in cList) check("C", c, cCount);
            foreach (int z in zList) check("Z", z, zCount);
            foreach (int t in tList) check("T", t, tCount);

            string title = WindowManager.getUniqueName(input.getTitle());
            ImagePlus output = IJ.createHyperStack(title, input.getWidth(), input.getHeight(), cList.Count, zList.Count, tList.Count, input.getBitDepth());
            ImageStack outputStack = output.getImageStack();

            int oc = 0;
            foreach (int c in cList)
            {
                oc++;
                int oz = 0;
                foreach (int z in zList)
                {
                    oz++;
                    int ot = 0;
                    foreach (int t in tList)
                    {
                        ot++;
                        int i = input.getStackIndex(c, z, t);
                        int oi = output.getStackIndex(oc, oz, ot);
                        string label = inputStack.getSliceLabel(i);
                        ImageProcessor ip = inputStack.getProcessor(i);
                        outputStack.setSliceLabel(label, oi);
                        ImageProcessor ip2 = outputStack.getProcessor(oi);
                        ip2.insert(ip, 0, 0);
                    }
                }
            }
            output.setStack(outputStack, cList.Count, zList.Count, tList.Count);
            output.setCalibration(input.getCalibration());
            return output;
        }

        private static void check(string name, int index, int count)
        {
            if (index < 1 || index > count)
                throw new ArgumentException("Invalid " + name + " index: " + index);
        }

        private static List<int> parseList(string planeString, int count)
        {
            var list = new List<int>();
            foreach (string rawToken in Regex.Split(planeString ?? "", "\\s*,\\s*"))
            {
                string token = rawToken.Trim();
                if (string.IsNullOrEmpty(token)) continue;
                int dash1 = token.IndexOf('-');
                int dash2 = token.LastIndexOf('-');
                if (dash1 < 0)
                {
                    if (!int.TryParse(token, out int index) || index < 1 || index > count)
                        throw new ArgumentException("Invalid number: " + token);
                    list.Add(index);
                }
                else
                {
                    int min, max, step;
                    if (!int.TryParse(token.Substring(0, dash1), out min))
                        throw new ArgumentException("Invalid range: " + token);
                    if (dash1 == dash2)
                    {
                        if (!int.TryParse(token.Substring(dash1 + 1), out max))
                            throw new ArgumentException("Invalid range: " + token);
                        step = 1;
                    }
                    else
                    {
                        if (!int.TryParse(token.Substring(dash1 + 1, dash2 - dash1 - 1), out max) ||
                            !int.TryParse(token.Substring(dash2 + 1), out step))
                            throw new ArgumentException("Invalid range: " + token);
                    }
                    if (min < 1 || min > max || max > count || step < 1)
                        throw new ArgumentException("Invalid range: " + token);
                    for (int index = min; index <= max; index += step)
                        list.Add(index);
                }
            }
            return list;
        }
    }
}
