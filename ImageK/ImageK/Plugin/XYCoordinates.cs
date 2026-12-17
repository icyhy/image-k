using System;
using System.Drawing;
using System.IO;
using System.Text;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Writes the XY coordinates and pixel values of all non-background
        pixels to a tab-delimited text file. Background is assumed to be the
        value of the pixel in the upper left corner of the image. */
    public class XYCoordinates : PlugIn
    {
        private static bool processStack;
        private static bool invertY;
        private static bool suppress;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            Roi roi = imp.getRoi();
            string options = Macro.GetOptions();
            bool legacyMacro = IJ.isMacro() && options != null && options.Contains("background=");
            if (roi != null && roi.isArea() && !legacyMacro)
            {
                saveSelectionCoordinates(imp);
                return;
            }
            ImageProcessor ip = imp.getProcessor();
            int width = imp.getWidth();
            int height = imp.getHeight();
            double background = ip.getPixelValue(0, 0);
            bool rgb = imp.getBitDepth() == 24;
            imp.deleteRoi();

            int slices = imp.getStackSize();
            string msg =
                "This plugin writes to a text file the XY coordinates and\n" +
                "pixel value of all non-background pixels. Backround\n" +
                "defaults to be the value of the pixel in the upper\n" +
                "left corner of the image.\n \n" +
                "If there is a selection, this dialog is skipped and the\n" +
                "coordinates and values of pixels in the selection are saved.\n";

            GenericDialog gd = new GenericDialog("Save XY Coordinates");
            gd.setInsets(0, 20, 0);
            gd.addMessage(msg, null, Color.DarkGray);
            int digits = (int)background == background ? 0 : 4;
            if (!rgb)
            {
                gd.setInsets(5, 35, 3);
                gd.addNumericField("Background value:", background, digits);
            }
            gd.setInsets(10, 35, 0);
            gd.addCheckbox("Invert y coordinates off (0 at top of image)", invertY);
            gd.setInsets(0, 35, 0);
            gd.addCheckbox("Suppress Log output", suppress);
            if (slices > 1)
            {
                gd.setInsets(0, 35, 0);
                gd.addCheckbox("Process all " + slices + " images", processStack);
            }
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            if (!rgb)
                background = gd.getNextNumber();
            invertY = gd.getNextBoolean();
            suppress = gd.getNextBoolean();
            processStack = slices > 1 && gd.getNextBoolean();
            if (!processStack) slices = 1;

            SaveDialog sd = new SaveDialog("Save Coordinates as Text...", imp.getTitle(), ".txt");
            string name = sd.getFileName();
            if (name == null)
                return;
            string directory = sd.getDirectory();
            try
            {
                using StreamWriter pw = new StreamWriter(
                    new FileStream(directory + name, FileMode.Create, FileAccess.Write),
                    new UTF8Encoding(false));
                IJ.ShowStatus("Saving coordinates...");
                int count = 0;
                int type = imp.getType();
                ImageStack stack = imp.getStack();
                bool nanBackground = double.IsNaN(background);
                for (int z = 0; z < slices; z++)
                {
                    if (slices > 1) ip = stack.getProcessor(z + 1);
                    string zstr = slices > 1 ? z + "\t" : "";
                    for (int i = 0; i < height; i++)
                    {
                        int y = invertY ? i : height - 1 - i;
                        for (int x = 0; x < width; x++)
                        {
                            float v = ip.getPixelValue(x, y);
                            if (v != background && !(nanBackground && double.IsNaN(v)))
                            {
                                if (type == ImagePlus.GRAY32)
                                    pw.WriteLine(x + "\t" + (invertY ? y : height - 1 - y) + "\t" + zstr + v);
                                else if (rgb)
                                {
                                    int c = ip.getPixel(x, y);
                                    int r = (c & 0xff0000) >> 16;
                                    int g = (c & 0xff00) >> 8;
                                    int b = c & 0xff;
                                    pw.WriteLine(x + "\t" + (invertY ? y : height - 1 - y) + "\t" + zstr + r + "\t" + g + "\t" + b);
                                }
                                else
                                {
                                    pw.WriteLine(x + "\t" + (invertY ? y : height - 1 - y) + "\t" + zstr + (int)v);
                                }
                                count++;
                            }
                        }
                        if (slices == 1 && y % 10 == 0)
                            IJ.showProgress((double)(height - y) / height);
                    }
                    if (slices > 1) IJ.showProgress(z + 1, slices);
                    string img = slices > 1 ? "-" + (z + 1) : "";
                    if (!suppress)
                        IJ.log(imp.getTitle() + img + ": " + count + " pixels (" + IJ.d2s(count * 100.0 / (width * height)) + "%)\n");
                    count = 0;
                }
                IJ.showProgress(1.0);
                IJ.ShowStatus("");
            }
            catch (IOException e)
            {
                IJ.error("Save XY Coordinates", "Error saving coordinates:\n   " + e.Message);
            }
        }

        private void saveSelectionCoordinates(ImagePlus imp)
        {
            SaveDialog sd = new SaveDialog("Save Coordinates as Text...", imp.getTitle(), ".csv");
            string name = sd.getFileName();
            if (name == null)
                return;
            string dir = sd.getDirectory();
            Roi roi = imp.getRoi();
            ImageProcessor ip = imp.getProcessor();
            ImageProcessor mask = roi.getMask();
            Rectangle r = roi.getBounds();
            ResultsTable rt = new ResultsTable();
            bool rgb = imp.getBitDepth() == 24;
            for (int y = 0; y < r.Height; y++)
            {
                for (int x = 0; x < r.Width; x++)
                {
                    if (mask == null || mask.getPixel(x, y) != 0)
                    {
                        rt.incrementCounter();
                        rt.addValue("X", r.X + x);
                        rt.addValue("Y", r.Y + y);
                        if (rgb)
                        {
                            int c = ip.getPixel(r.X + x, r.Y + y);
                            rt.addValue("Red", (c & 0xff0000) >> 16);
                            rt.addValue("Green", (c & 0xff00) >> 8);
                            rt.addValue("Blue", c & 0xff);
                        }
                        else
                        {
                            rt.addValue("Value", ip.getPixelValue(r.X + x, r.Y + y));
                        }
                    }
                }
            }
            rt.save(dir + name);
        }
    }
}
