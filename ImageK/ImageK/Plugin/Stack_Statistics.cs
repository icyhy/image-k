using System.Drawing;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Stacks/Statistics command. */
    public class Stack_Statistics : PlugIn
    {
        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            int measurements = Analyzer.getMeasurements();
            Analyzer.setMeasurements(measurements | Measurements.LIMIT);
            ImageStatistics stats = new StackStatistics(imp);
            Analyzer.setMeasurements(measurements);
            ResultsTable rt = Analyzer.getResultsTable();
            rt.incrementCounter();
            Roi roi = imp.getRoi();
            if (roi != null && !roi.isArea())
            {
                imp.deleteRoi();
                roi = null;
            }
            double stackVoxels;
            double images = imp.getStackSize();
            if (roi == null)
            {
                stackVoxels = imp.getWidth() * imp.getHeight() * images;
            }
            else if (roi.getType() == Roi.RECTANGLE)
            {
                Rectangle r = roi.getBounds();
                stackVoxels = r.Width * r.Height * images;
            }
            else
            {
                Analyzer.setMeasurements(measurements & ~Measurements.LIMIT);
                ImageStatistics stats2 = new StackStatistics(imp);
                Analyzer.setMeasurements(measurements);
                stackVoxels = stats2.longPixelCount;
            }
            Calibration cal = imp.getCalibration();
            string units = cal.getUnits();
            double scale = cal.pixelWidth * cal.pixelHeight * cal.pixelDepth;
            rt.addValue("Voxels", stats.longPixelCount);
            if (scale != 1.0)
                rt.addValue("Volume(" + units + "^3)", stats.longPixelCount * scale);
            rt.addValue("%Volume", stats.longPixelCount * 100.0 / stackVoxels);
            rt.addValue("Mean", stats.mean);
            rt.addValue("StdDev", stats.stdDev);
            rt.addValue("Min", stats.min);
            rt.addValue("Max", stats.max);
            rt.addValue("Mode", stats.dmode);
            rt.addValue("Median", stats.median);
            if (IJ.GetInstance() != null)
                rt.show("Results");
        }
    }
}
