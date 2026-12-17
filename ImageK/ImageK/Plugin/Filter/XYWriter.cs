using System;
using System.IO;
using System.Text;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** Saves the XY coordinates of the current ROI boundary. */
    public class XYWriter : BasePlugInFilter
    {
        ImagePlus imp;

        public override int setup(string arg, ImagePlus imp)
        {
            this.imp = imp;
            return DOES_ALL + ROI_REQUIRED + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            saveXYCoordinates(imp);
        }

        public void saveXYCoordinates(ImagePlus imp)
        {
            Roi roi = imp.getRoi();
            if (roi == null)
                throw new ArgumentException("ROI required");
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
                Calibration cal = imp.getCalibration();
                string ls = Environment.NewLine;
                if (roi.subPixelResolution())
                {
                    FloatPolygon p = roi.getFloatPolygon();
                    for (int i = 0; i < p.npoints; i++)
                        pw.Write(IJ.d2s(p.xpoints[i] * cal.pixelWidth, 4) + "\t" + IJ.d2s(p.ypoints[i] * cal.pixelHeight, 4) + ls);
                }
                else
                {
                    Polygon p = roi.getPolygon();
                    bool scaled = cal.scaled();
                    for (int i = 0; i < p.npoints; i++)
                    {
                        if (scaled)
                            pw.Write(IJ.d2s(p.xpoints[i] * cal.pixelWidth, 4) + "\t" + IJ.d2s(p.ypoints[i] * cal.pixelHeight, 4) + ls);
                        else
                            pw.Write(p.xpoints[i] + "\t" + p.ypoints[i] + ls);
                    }
                }
            }
            catch (IOException e)
            {
                IJ.error("XYWriter", "Unable to save coordinates:\n   " + e.Message);
            }
        }
    }
}
