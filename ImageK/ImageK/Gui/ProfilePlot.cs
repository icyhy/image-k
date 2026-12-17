#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/3/9 9:08:30
 * 版本：V1.0.0
 * 描述：
 *
 * ----------------------------------------------------------------
 * 修改人：
 * 时间：
 * 修改说明：
 *
 * 版本：V1.0.1
 *----------------------------------------------------------------*/
#endregion << 版 本 注 释 >>

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Gui
{
	/** Creates a density profile plot of a rectangular selection or line selection. */
	public class ProfilePlot
	{

		const int MIN_WIDTH = 350;
		const double ASPECT_RATIO = 0.5;
		private double min, max;
		private bool minAndMaxCalculated;
		private static double fixedMin;
		private static double fixedMax;

		protected ImagePlus imp;
		protected double[] profile;
		protected double magnification;
		protected double xInc;
		protected string units;
		protected string yLabel;
		protected float[] xValues;


		public ProfilePlot()
		{
		}

		public ProfilePlot(ImagePlus imp): this(imp, false)
		{
			
		}

		public ProfilePlot(ImagePlus imp, bool averageHorizontally)
		{
			this.imp = imp;
			Roi roi = imp.getRoi();
			if (roi == null)
			{
				IJ.error("Profile Plot", "Selection required.");
				return;
			}
			int roiType = roi.getType();
			bool rotatedRect = roi != null && (roi is RotatedRectRoi);
			if (!(roi.isLine() || roiType == Roi.RECTANGLE || rotatedRect))
			{
				IJ.error("Line or rectangular selection required.");
				return;
			}
			if (rotatedRect)
			{
				double[] p = ((RotatedRectRoi)roi).getParams();
				roi = new Line(p[0], p[1], p[2], p[3]);
				roi.setStrokeWidth(p[4]);
				roi.setImage(imp);
				roiType = Roi.LINE;
			}
			Calibration cal = imp.getCalibration();
			xInc = cal.pixelWidth;
			units = cal.getUnits();
			yLabel = cal.getValueUnit();
			ImageProcessor ip = imp.getProcessor();
			//todo:
			// if (roiType == Roi.LINE)
			// 	profile = getStraightLineProfile(roi, cal, ip);
			// else if (roiType == Roi.POLYLINE || roiType == Roi.FREELINE)
			// {
			// 	int lineWidth = (int)Math.round(roi.getStrokeWidth());
			// 	if (lineWidth <= 1)
			// 		profile = getIrregularProfile(roi, ip, cal);
			// 	else
			// 		profile = getWideLineProfile(imp, lineWidth);
			// }
			if (roiType == Roi.LINE)
				profile = getStraightLineProfile(roi, cal, ip);
			else if (roiType == Roi.POLYLINE || roiType == Roi.FREELINE)
			{
				int lineWidth = (int)Math.Round(roi.getStrokeWidth());
				if (lineWidth <= 1)
					profile = getIrregularProfile(roi, ip, cal);
				else
					profile = getWideLineProfile(imp, lineWidth);
			}
			else if (roiType == Roi.RECTANGLE && averageHorizontally)
				profile = getRowAverageProfile(roi.getBounds(), cal, ip);
			else if (roiType == Roi.RECTANGLE)
				profile = getColumnAverageProfile(roi.getBounds(), ip);
			ip.setCalibrationTable(null);
			ImageCanvas ic = imp.getCanvas();
			if (ic != null)
				magnification = ic.getMagnification();
			else
				magnification = 1.0;
		}
	 
		/** Returns the size of the plot that createWindow() creates. */
		// public Size getPlotSize()
		// {
		// 	if (profile == null) return Size.Empty;
		// 	int width = (int)(profile.Length * magnification);
		// 	int height = (int)(width * ASPECT_RATIO);
		// 	if (width < MIN_WIDTH)
		// 	{
		// 		width = MIN_WIDTH;
		// 		height = (int)(width * ASPECT_RATIO);
		// 	}
		// 	Rectangle screen = GUI.getMaxWindowBounds(imp != null ? imp.getWindow() : IJ.GetInstance());
		// 	int maxWidth = Math.Min(screen.Width - 200, 1000);
		// 	if (width > maxWidth)
		// 	{
		// 		width = maxWidth;
		// 		height = (int)(width * ASPECT_RATIO);
		// 	}
		// 	return new Size(width, height);
		// }
	 
		/** Displays this profile plot in a window. */
		public void createWindow()
		{
			Plot plot = getPlot();
			if (plot != null)
				plot.show();
		}
	 
		public Plot getPlot()
		{
			if (profile == null)
				return null;
			string xLabel = "Distance (" + units + ")";
			int n = profile.Length;
			if (xValues == null)
			{
				xValues = new float[n];
				for (int i = 0; i < n; i++)
					xValues[i] = (float)(i * xInc);
			}
			float[] yValues = new float[n];
			for (int i = 0; i < n; i++)
				yValues[i] = (float)profile[i];
			bool fixedYScale = fixedMin != 0.0 || fixedMax != 0.0;
			Plot plot = new Plot("Plot of " + getShortTitle(imp), xLabel, yLabel, xValues, yValues);
			if (fixedYScale)
			{
				double[] a = Tools.getMinMax(xValues);
				plot.setLimits(a[0], a[1], fixedMin, fixedMax);
			}
			return plot;
		}
	 
		string getShortTitle(ImagePlus imp)
		{
			String title = imp.getTitle();
			int index = title.LastIndexOf('.');
			if (index > 0 && (title.Length - index) <= 5)
				title = title.Substring(0, index);
			return title;
		}
	 
        /** Returns the profile plot data. */
        public double[] getProfile()
        {
	        return profile;
        }
	 
		/** Returns the calculated minimum value. */
		public double getMin()
		{
			if (!minAndMaxCalculated)
				findMinAndMax();
			return min;
		}
	 
		/** Returns the calculated maximum value. */
		public double getMax()
		{
			if (!minAndMaxCalculated)
				findMinAndMax();
			return max;
		}
	 
		/** Sets the y-axis min and max. Specify (0,0) to autoscale. */
		public static void setMinAndMax(double min, double max)
		{
			fixedMin = min;
			fixedMax = max;
			IJ.register(typeof(ProfilePlot));
	    }
	 
        /** Returns the profile plot y-axis min. Auto-scaling is used if min=max=0. */
        public static double getFixedMin()
        {
            return fixedMin;
        }

        /** Returns the profile plot y-axis max. Auto-scaling is used if min=max=0. */
        public static double getFixedMax()
        {
            return fixedMax;
        }
	    double[] getStraightLineProfile(Roi roi, Calibration cal, ImageProcessor ip)
	    {
		    ip.setInterpolate(PlotWindow.interpolate);
		    Line line = (Line)roi;
		    double[] values = line.getPixels();
		    if (values == null) return null;
		    if (cal != null && cal.pixelWidth != cal.pixelHeight)
		    {
			    double dx = line.x2d - line.x1d;
			    double dy = line.y2d - line.y1d;
			    double pixelLength = Math.Sqrt(dx * dx + dy * dy);
			    dx = cal.pixelWidth * dx;
			    dy = cal.pixelHeight * dy;
			    double calibratedLength = Math.Sqrt(dx * dx + dy * dy);
			    xInc = calibratedLength / pixelLength;
		    }
		    return values;
	    }

	    double[] getWideLineProfile(ImagePlus imp, int lineWidth)
	    {
		    Roi roi = imp.getRoi();
		    if (roi == null)
			    return null;
		    if (roi is PolygonRoi polygonRoi && polygonRoi.getState() == Roi.CONSTRUCTING)
			    return null;
		    if (roi is Line line)
			    return line.getPixels();
		    if (!(roi is PolygonRoi source))
			    return null;

		    PolygonRoi path = new PolygonRoi(source.getFloatPolygon(), source.getType());
		    if (path.isSplineFit())
			    path.removeSplineFit();
		    path.fitSplineForStraightening();
		    if (path.getNCoordinates() < 2)
			    return null;

		    FloatPolygon points = path.getFloatPolygon();
		    if (points == null || points.npoints < 2)
			    return null;

		    ImageProcessor ip = imp.getProcessor();
		    double[] profile = new double[points.npoints];
		    double x2 = points.xpoints[0] - (points.xpoints[1] - points.xpoints[0]);
		    double y2 = points.ypoints[0] - (points.ypoints[1] - points.ypoints[0]);

		    for (int i = 0; i < points.npoints; i++)
		    {
			    double x1 = x2;
			    double y1 = y2;
			    x2 = points.xpoints[i];
			    y2 = points.ypoints[i];

			    double dx = x2 - x1;
			    double dy = y1 - y2;
			    double length = Math.Sqrt(dx * dx + dy * dy);
			    if (length == 0.0)
			    {
				    profile[i] = ip.getInterpolatedValue(x2, y2);
				    continue;
			    }
			    dx /= length;
			    dy /= length;

			    double x = x2 - dy * (lineWidth - 1) / 2.0;
			    double y = y2 - dx * (lineWidth - 1) / 2.0;
			    double sum = 0.0;
			    int count = 0;
			    for (int j = 0; j < lineWidth; j++)
			    {
				    double value = ip.getInterpolatedValue(x, y);
				    if (!Double.IsNaN(value))
				    {
					    sum += value;
					    count++;
				    }
				    x += dy;
				    y += dx;
			    }
			    profile[i] = count > 0 ? sum / count : Double.NaN;
		    }

		    return profile;
	    }

	    double[] getRowAverageProfile(Rectangle rect, Calibration cal, ImageProcessor ip)
	    {
		    double[] profile = new double[rect.Height];
		    int[] counts = new int[rect.Height];
		    double[] aLine;
		    ip.setInterpolate(false);
		    for (int x = rect.X; x < rect.X + rect.Width; x++)
		    {
			    aLine = ip.getLine(x, rect.Y, x, rect.Y + rect.Height - 1);
			    for (int i = 0; i < rect.Height; i++)
			    {
				    if (!Double.IsNaN(aLine[i]))
				    {
					    profile[i] += aLine[i];
					    counts[i]++;
				    }
			    }
		    }
		    for (int i = 0; i < rect.Height; i++)
			    profile[i] /= counts[i];
		    if (cal != null)
			    xInc = cal.pixelHeight;
		    return profile;
	    }

        public static double[] getColumnAverageProfile(Rectangle rect, ImageProcessor ip)
        {
	        double[] profile = new double[rect.Width];
	        int[] counts = new int[rect.Width];
	        double[] aLine;
	        ip.setInterpolate(false);
	        for (int y = rect.Y; y < rect.Y + rect.Height; y++)
	        {
		        aLine = ip.getLine(rect.X, y, rect.X + rect.Width - 1, y);
		        for (int i = 0; i < rect.Width; i++)
		        {
			        if (!Double.IsNaN(aLine[i]))
			        {
				        profile[i] += aLine[i];
				        counts[i]++;
			        }
		        }
	        }
	        for (int i = 0; i < rect.Width; i++)
		        profile[i] /= counts[i];
	        return profile;
        }

	    /** Returns the profile for a polyline with single-pixel width. */
	    double[] getIrregularProfile(Roi roi, ImageProcessor ip, Calibration cal)
	    {
		    bool interpolate = PlotWindow.interpolate;
		    FloatPolygon p = roi.getFloatPolygon();
		    int n = p.npoints;
		    float[] xpoints = p.xpoints;
		    float[] ypoints = p.ypoints;
		    List<double> values = new List<double>();
		    double inc = 0.01;
		    double distance = 0.0, distance2 = 0.0, dx = 0.0, dy = 0.0, xinc, yinc;
		    double x, y, lastx = 0.0, lasty = 0.0, x1, y1, x2 = xpoints[0], y2 = ypoints[0];

		    for (int i = 1; i < n; i++)
		    {
			    x1 = x2; y1 = y2;
			    x = x1; y = y1;
			    x2 = xpoints[i]; y2 = ypoints[i];
			    dx = x2 - x1;
			    dy = y2 - y1;
			    distance = Math.Sqrt(dx * dx + dy * dy);
			    if (distance == 0.0)
				    continue;
			    xinc = dx * inc / distance;
			    yinc = dy * inc / distance;
			    int n2 = (int)(distance / inc);
			    if (n == 2) n2++;
			    do
			    {
				    dx = x - lastx;
				    dy = y - lasty;
				    distance2 = Math.Sqrt(dx * dx + dy * dy);
				    if (distance2 >= 1.0 - inc / 2.0)
				    {
					    double value = interpolate ? ip.getInterpolatedValue(x, y) : ip.getPixelValue((int)Math.Round(x), (int)Math.Round(y));
					    values.Add(value);
					    lastx = x; lasty = y;
				    }
				    x += xinc;
				    y += yinc;
			    } while (--n2 > 0);
		    }

		    return values.ToArray();
	    }
	 //
	 //    /*
	 //    double[] getIrregularProfile(Roi roi, ImageProcessor ip, Calibration cal) {
		//     boolean interpolate = PlotWindow.interpolate;
		//     FloatPolygon p = roi.getFloatPolygon();
		//     float[][] xyPoints = ((PolygonRoi)roi).getEquidistantPoints(p.xpoints, p.ypoints, p.npoints, 1.0, imp);
		//     float[] xPoints = xyPoints[0];
		//     float[] yPoints = xyPoints[1];
		//     double[] values = new double[xPoints.length];
		//     for (int i=0; i<xPoints.length; i++)
		// 	    values[i] = interpolate ?
		// 		    ip.getInterpolatedValue(xPoints[i], yPoints[i]) :
		// 		    ip.getPixelValue((int)Math.round(xPoints[i]), (int)Math.round(yPoints[i]));
		//     return values;
	 //    }
	 //    */
	 //
	 //    double[] getWideLineProfile(ImagePlus imp, int lineWidth)
	 //    {
		//     Roi roi = imp.getRoi();
		//     if (roi == null) return null;   //roi may have changed asynchronously
		//     if ((roi instanceof PolygonRoi) && roi.getState() == Roi.CONSTRUCTING)
		// 	    return null;                //don't disturb roi under construction by spline fit
		//     roi = (Roi)roi.clone();
		//     ImageProcessor ip2 = (new Straightener()).straightenLine(imp, lineWidth);
		//     if (ip2 == null)
		// 	    return null;
		//     int width = ip2.getWidth();
		//     int height = ip2.getHeight();
		//     if (ip2 is FloatProcessor)
		// 	    return getColumnAverageProfile(new Rectangle(0, 0, width, height), ip2);
		//     profile = new double[width];
		//     double[] aLine;
		//     ip2.setInterpolate(false);
		//     for (int y = 0; y < height; y++)
		//     {
		// 	    aLine = ip2.getLine(0, y, width - 1, y);
		// 	    for (int i = 0; i < width; i++)
		// 		    profile[i] += aLine[i];
		//     }
		//     for (int i = 0; i < width; i++)
		// 	    profile[i] /= height;
		//     return profile;
	 //    }

	    void findMinAndMax()
	    {
		    if (profile == null) return;
		    double min = profile[0];
		    double max = profile[0];
		    double value;
		    for (int i = 1; i < profile.Length; i++)
		    {
			    value = profile[i];
			    if (value < min)
				    min = value;
			    else if (value > max)
				    max = value;
		    }
		    this.min = min;
		    this.max = max;
	    }


}
}
