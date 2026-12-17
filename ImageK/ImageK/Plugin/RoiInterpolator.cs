using System;
using System.Collections.Generic;
using System.Drawing;
using ImageK.Gui;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This class interpolates between ROIs in the ROI Manager.
     * @author Michael Doube
     * @author Johannes Schindelin
     */
    public class RoiInterpolator : PlugIn
    {
        public void run(string arg)
        {
            RoiManager roiman = RoiManager.getInstance2();
            if (roiman == null || roiman.getCount() < 2)
            {
                IJ.error("RoiInterpolator", "Please populate the ROI Manager with at least two ROIs");
                return;
            }
            Roi[] rois = roiman.getRoisAsArray();
            List<Roi> added = interpolateRois(rois, r =>
            {
                int slice = roiman.getSliceNumber(r.getName());
                if (slice <= 0)
                    slice = r.getZPosition() > 0 ? r.getZPosition() : r.getPosition();
                return slice;
            });
            if (added == null)
                return;
            foreach (Roi roi in added)
                roiman.addRoi(roi);
            roiman.runCommand("sort");
            IJ.ShowStatus("ROIs interpolated");
        }

        /** Interpolates intermediate slice ROIs from template ROIs that have slice positions set. */
        public static List<Roi> interpolateRois(Roi[] rois, Func<Roi, int> sliceResolver = null)
        {
            if (rois == null || rois.Length < 2)
            {
                IJ.error("RoiInterpolator", "Please populate the ROI Manager with at least two ROIs");
                return null;
            }
            sliceResolver ??= (r => r.getZPosition() > 0 ? r.getZPosition() : r.getPosition());

            int xmax = 0;
            int xmin = int.MaxValue;
            int ymax = 0;
            int ymin = int.MaxValue;
            int zmax = 1;
            int zmin = int.MaxValue;
            List<int> templateSlices = new List<int>();
            foreach (Roi roi in rois)
            {
                if (roi == null)
                    continue;
                int slice = sliceResolver(roi);
                if (slice == 0)
                    continue;
                if (!templateSlices.Contains(slice))
                    templateSlices.Add(slice);
                zmin = Math.Min(slice, zmin);
                zmax = Math.Max(slice, zmax);
                Rectangle bounds = roi.getBounds();
                xmin = Math.Min(xmin, bounds.X);
                ymin = Math.Min(ymin, bounds.Y);
                xmax = Math.Max(xmax, bounds.X + bounds.Width);
                ymax = Math.Max(ymax, bounds.Y + bounds.Height);
            }
            if (templateSlices.Count < 2)
            {
                IJ.error("RoiInterpolator", "ROIs are all on the same slice, nothing to interpolate");
                return null;
            }

            int stackW = xmax - xmin + 1;
            int stackH = ymax - ymin + 1;
            int nSlices = zmax - zmin + 1;
            ImageStack stack = new ImageStack(stackW, stackH);
            for (int s = 0; s < nSlices; s++)
            {
                ByteProcessor bp = new ByteProcessor(stackW, stackH);
                bp.setValue(255);
                foreach (Roi roi in rois)
                {
                    if (roi == null)
                        continue;
                    int slice = sliceResolver(roi);
                    if (slice == zmin + s)
                    {
                        Roi copy = (Roi)roi.clone();
                        Rectangle bounds = copy.getBounds();
                        copy.setLocation(bounds.X - xmin, bounds.Y - ymin);
                        bp.setRoi(copy);
                        if (copy.getType() == Roi.RECTANGLE)
                            bp.fill();
                        else
                            bp.fill(copy);
                    }
                }
                stack.addSlice("" + s, bp);
            }

            BinaryInterpolator bi = new BinaryInterpolator();
            bi.run(stack);
            ImagePlus binary = new ImagePlus("interpolated", stack);

            ThresholdToSelection ts = new ThresholdToSelection();
            ts.setup("", binary);
            List<Roi> generated = new List<Roi>();
            for (int s = 0; s < nSlices; s++)
            {
                if (templateSlices.Contains(s + zmin))
                    continue;
                ImageProcessor bp = stack.getProcessor(s + 1);
                int threshold = 255;
                bp.setThreshold(threshold, threshold, ImageProcessor.NO_LUT_UPDATE);
                Roi roi = ts.convert(bp);
                if (roi == null)
                {
                    IJ.error("RoiInterpolator", "Unable to interpolate slice " + (s + 1) + ". More\nintermediate ROIs needed.");
                    return null;
                }
                roi.setPosition(s + zmin);
                Rectangle bounds = roi.getBounds();
                roi.setLocation(bounds.X + xmin, bounds.Y + ymin);
                generated.Add(roi);
            }
            return generated;
        }
    }
}
