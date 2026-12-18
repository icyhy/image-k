#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/23 12:04:00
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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using ImageK.Exceptions;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Process;
using ImageK.Util;
using Microsoft.VisualBasic.ApplicationServices;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace ImageK.Gui
{
    /**A subclass of <code>ij.gui.Roi</code> (2D Regions Of Interest) implemented in terms of java.awt.Shape.
     * A ShapeRoi is constructed from a <code>ij.gui.Roi</code> object, or as a result of logical operators
     * (i.e., union, intersection, exclusive or, and subtraction) provided by this class. These operators use the package
     * <code>java.awt.geom</code> as a backend. <br>
     * This code is in the public domain.
     * @author Cezar M.Tigaret <c.tigaret@ucl.ac.uk>
     */
    public class ShapeRoi:Roi
    {
        /***/
        const int NO_TYPE = 128;

        /**The maximum tolerance allowed in calculating the length of the curve segments of this ROI's shape.*/
        const double MAXERROR = 1.0e-3;

        /** Coefficient used to obtain a flattened version of this ROI's shape. A flattened shape is the
        *   closest approximation of the original shape's curve segments with line segments.
        *   The FLATNESS is an indication of the maximum deviation between the flattened and the original shape. */
        const double FLATNESS = 0.1;

        /** Flatness used for filling the shape when creating a mask. Lower values result in higher accuracy
         *  (determining which pixels near the border are filled), but lower speed when filling shapes with
         *  curved borders. */
        const double FILL_FLATNESS = 0.01;

        /**Parsing a shape composed of linear segments less than this value will result in Roi objects of type
         * {@link ij.gui.Roi#POLYLINE} and {@link ij.gui.Roi#POLYGON} for open and closed shapes, respectively.
         * Conversion of shapes open and closed with more than MAXPOLY line segments will result,
         * respectively, in {@link ij.gui.Roi#FREELINE} and {@link ij.gui.Roi#FREEROI} (or
         * {@link ij.gui.Roi#TRACED_ROI} if {@link #forceTrace} flag is <strong><code>true</code></strong>.
         */
        private const int MAXPOLY = 10; // I hate arbitrary values !!!!

        private const int OR = 0, AND = 1, XOR = 2, NOT = 3;

        /**The <code>java.awt.Shape</code> encapsulated by this object.*/
        private Shape shape;

        /**The instance value of the maximum tolerance (MAXERROR) allowed in calculating the 
         * length of the curve segments of this ROI's shape.
         */
        private double maxerror = ShapeRoi.MAXERROR;

        /**The instance value of the coefficient (FLATNESS) used to 
         * obtain a flattened version of this ROI's shape.
         */
        private double flatness = ShapeRoi.FLATNESS;

        /**The instance value of MAXPOLY.*/
        private int maxPoly = ShapeRoi.MAXPOLY;

        /**If <strong></code>true</code></strong> then methods that manipulate this ROI's shape will work on
         * a flattened version of the shape. */
        private bool flatten;

        /**Flag which specifies how Roi objects will be constructed from closed (sub)paths having more than
         * <code>MAXPOLY</code> and composed exclusively of line segments.
         * If <strong><code>true</code></strong> then (sub)path will be parsed into a
         * {@link ij.gui.Roi#TRACED_ROI}; else, into a {@link ij.gui.Roi#FREEROI}. */
        private bool forceTrace = false;

        /**Flag which specifies if Roi objects constructed from open (sub)paths composed of only two line segments
         * will be of type {@link ij.gui.Roi#ANGLE}.
         * If <strong><code>true</code></strong> then (sub)path will be parsed into a {@link ij.gui.Roi#ANGLE};
         * else, into a {@link ij.gui.Roi#POLYLINE}. */
        private bool forceAngle = false;

        private ArrayList savedRois; //not really used any more
        private static Stroke defaultStroke = new BasicStroke();

        /** Constructs a ShapeRoi from an Roi. */
        public ShapeRoi(Roi r):this(r, ShapeRoi.FLATNESS, ShapeRoi.MAXERROR, false, false, false, ShapeRoi.MAXPOLY)
        {
            
        }

        /** Constructs a ShapeRoi from a Shape. */
        public ShapeRoi(Shape s):base(s.getBounds())
        {
            shape = makeShapeRelativeToBounds(s, getBounds());
            type = COMPOSITE;
        }

        /** Constructs a ShapeRoi from a Shape. */
        public ShapeRoi(int x, int y, Shape s):base(x, y, s.getBounds().Width, s.getBounds().Height)
        {
            shape = cloneSupportedShape(s);
            type = COMPOSITE;
        }

        public ShapeRoi(int sx, int sy, ImagePlus imp, int cornerDiameter) : base(sx, sy, imp, cornerDiameter)
        {
        }

        /**Creates a ShapeRoi object from a "classical" ImageJ ROI.
         * @param r An ij.gui.Roi object
         * @param flatness The flatness factor used in convertion of curve segments into line segments.
         * @param maxerror Error correction for calculating length of Bezeir curves.
         * @param forceAngle flag used in the conversion of Shape objects to Roi objects (see {@link #shapeToRois()}.
         * @param forceTrace flag for conversion of Shape objects to Roi objects (see {@link #shapeToRois()}.
         * @param flatten if <strong><code>true</code></strong> then the shape of this ROI will be flattened
         * (i.e., curve segments will be aproximated by line segments).
         * @param maxPoly Roi objects constructed from shapes composed of linear segments fewer than this
         * value will be of type {@link ij.gui.Roi#POLYLINE} or {@link ij.gui.Roi#POLYGON}; conversion of
         * shapes with linear segments more than this value will result in Roi objects of type
         * {@link ij.gui.Roi#FREELINE} or {@link ij.gui.Roi#FREEROI} unless the average side length
         * is large (see {@link #shapeToRois()}).
         */
        ShapeRoi(Roi r, double flatness, double maxerror, bool forceAngle, bool forceTrace, bool flatten, int maxPoly):base(r.startX, r.startY, r.width, r.height)
        {
            this.type = COMPOSITE;
            this.flatness = flatness;
            this.maxerror = maxerror;
            this.forceAngle = forceAngle;
            this.forceTrace = forceTrace;
            this.maxPoly = maxPoly;
            this.flatten = flatten;
            shape = roiToShape(r);
        }

        /** Constructs a ShapeRoi from an array of variable length path segments. Each
        segment consists of the segment type followed by 0-6 coordintes (0-3 end points and control
        points). Depending on the type, a segment uses from 1 to 7 elements of the array. */
        public ShapeRoi(float[] shapeArray): base(0, 0, null)
        {
            Shape absoluteShape = makeShapeFromArray(shapeArray);
            if (absoluteShape == null)
            {
                type = NO_TYPE;
                return;
            }
            Rectangle r = absoluteShape.getBounds();
            x = r.X;
            y = r.Y;
            width = r.Width;
            height = r.Height;
            startX = x;
            startY = y;
            state = NORMAL;
            oldX = x;
            oldY = y;
            oldWidth = width;
            oldHeight = height;
            shape = translateShape(absoluteShape, -x, -y);
            flatness = ShapeRoi.FLATNESS;
            maxerror = ShapeRoi.MAXERROR;
            maxPoly = ShapeRoi.MAXPOLY;
            flatten = false;
            type = COMPOSITE;
        }

        /**Returns a deep copy of this. */
        public override Object clone()
        { // the equivalent of "operator=" ?
            ShapeRoi sr = (ShapeRoi)base.clone();
            sr.type = COMPOSITE;
            sr.flatness = flatness;
            sr.maxerror = maxerror;
            sr.forceAngle = forceAngle;
            sr.forceTrace = forceTrace;
            //todo:
            // sr.setShape(ShapeRoi.cloneShape(shape));
            return sr;
        }

        /** Returns a deep copy of the argument. */
        static Shape cloneShape(Shape rhs)
        {
            if (rhs == null)
                return null;
            return cloneSupportedShape(rhs);
            // if (rhs==null) return null;
            // else if (rhs is RectangleF)
            //     return (Rectangle2D.Double)((Rectangle2D.Double)rhs).clone();
            // else if (rhs is Ellipse2D.Double)
            //     return (Ellipse2D.Double)((Ellipse2D.Double)rhs).clone();
            //
            // else if (rhs is Line2D.Double)
            //     return (Line2D.Double)((Line2D.Double)rhs).clone();
            //
            // else if (rhs is Polygon)
            //     return new Polygon(((Polygon)rhs).xpoints, ((Polygon)rhs).ypoints, ((Polygon)rhs).npoints);
            //
            // else if (rhs is GeneralPath)
            //     return (GeneralPath)((GeneralPath)rhs).clone();
            // else
            //     return makeShapeFromArray(getShapeAsArray(rhs, 0, 0));
        }

        private static Shape makeShapeRelativeToBounds(Shape source, Rectangle bounds)
        {
            if (source is Polygon polygon)
            {
                int[] xpoints = new int[polygon.npoints];
                int[] ypoints = new int[polygon.npoints];
                for (int i = 0; i < polygon.npoints; i++)
                {
                    xpoints[i] = polygon.xpoints[i] - bounds.X;
                    ypoints[i] = polygon.ypoints[i] - bounds.Y;
                }
                return new Polygon(xpoints, ypoints, polygon.npoints);
            }
            if (source is RectangularShape rectangle)
            {
                if (source is RoundRectangle2D roundRectangle)
                {
                    return new RoundRectangle2D.Double(
                        roundRectangle.getX() - bounds.X,
                        roundRectangle.getY() - bounds.Y,
                        roundRectangle.getWidth(),
                        roundRectangle.getHeight(),
                        roundRectangle.getArcWidth(),
                        roundRectangle.getArcHeight());
                }
                if (source is Ellipse2D ellipse)
                {
                    return new Ellipse2D.Double(
                        ellipse.getX() - bounds.X,
                        ellipse.getY() - bounds.Y,
                        ellipse.getWidth(),
                        ellipse.getHeight());
                }
                return new Rectangle2D.Double(
                    rectangle.getX() - bounds.X,
                    rectangle.getY() - bounds.Y,
                    rectangle.getWidth(),
                    rectangle.getHeight());
            }
            if (source is Line2D line)
            {
                return new Line2D.Double(
                    line.getX1() - bounds.X,
                    line.getY1() - bounds.Y,
                    line.getX2() - bounds.X,
                    line.getY2() - bounds.Y);
            }
            if (source is GeneralPath path)
            {
                return path.createTranslated(-bounds.X, -bounds.Y);
            }
            return copyShapeTranslated(source, -bounds.X, -bounds.Y, flatten: false);
        }

        private static Shape cloneSupportedShape(Shape source)
        {
            if (source is Polygon polygon)
                return new Polygon(polygon.xpoints, polygon.ypoints, polygon.npoints);
            if (source is RoundRectangle2D roundRectangle)
                return new RoundRectangle2D.Double(roundRectangle.getX(), roundRectangle.getY(), roundRectangle.getWidth(), roundRectangle.getHeight(), roundRectangle.getArcWidth(), roundRectangle.getArcHeight());
            if (source is Ellipse2D ellipse)
                return new Ellipse2D.Double(ellipse.getX(), ellipse.getY(), ellipse.getWidth(), ellipse.getHeight());
            if (source is RectangularShape rectangle)
                return new Rectangle2D.Double(rectangle.getX(), rectangle.getY(), rectangle.getWidth(), rectangle.getHeight());
            if (source is Line2D line)
                return new Line2D.Double(line.getX1(), line.getY1(), line.getX2(), line.getY2());
            if (source is GeneralPath path)
                return new GeneralPath(path);
            return makeShapeFromArray(getShapeAsArray(source, 0, 0));
        }

        private static Shape translateShape(Shape source, int dx, int dy)
        {
            if (source is Polygon polygon)
            {
                Polygon translated = new Polygon(polygon.xpoints, polygon.ypoints, polygon.npoints);
                translated.translate(dx, dy);
                return translated;
            }
            if (source is RectangularShape rectangle)
            {
                if (source is RoundRectangle2D roundRectangle)
                    return new RoundRectangle2D.Double(roundRectangle.getX() + dx, roundRectangle.getY() + dy, roundRectangle.getWidth(), roundRectangle.getHeight(), roundRectangle.getArcWidth(), roundRectangle.getArcHeight());
                if (source is Ellipse2D ellipse)
                    return new Ellipse2D.Double(ellipse.getX() + dx, ellipse.getY() + dy, ellipse.getWidth(), ellipse.getHeight());
                return new Rectangle2D.Double(rectangle.getX() + dx, rectangle.getY() + dy, rectangle.getWidth(), rectangle.getHeight());
            }
            if (source is Line2D line)
                return new Line2D.Double(line.getX1() + dx, line.getY1() + dy, line.getX2() + dx, line.getY2() + dy);
            if (source is GeneralPath path)
                return path.createTranslated(dx, dy);
            return copyShapeTranslated(source, dx, dy, flatten: false);
        }

        private static GeneralPath copyShapeTranslated(Shape source, float dx, float dy, bool flatten)
        {
            GeneralPath gp = new GeneralPath(GeneralPath.WIND_EVEN_ODD);
            PathIterator pIter = flatten
                ? new FlatteningPathIterator(source.getPathIterator(), FLATNESS)
                : source.getPathIterator();
            float[] coords = new float[6];
            while (!pIter.isDone())
            {
                switch (pIter.currentSegment(coords))
                {
                    case PathIterator.SEG_MOVETO:
                        gp.moveTo(coords[0] + dx, coords[1] + dy);
                        break;
                    case PathIterator.SEG_LINETO:
                        gp.lineTo(coords[0] + dx, coords[1] + dy);
                        break;
                    case PathIterator.SEG_QUADTO:
                        gp.quadTo(coords[0] + dx, coords[1] + dy, coords[2] + dx, coords[3] + dy);
                        break;
                    case PathIterator.SEG_CUBICTO:
                        gp.curveTo(coords[0] + dx, coords[1] + dy, coords[2] + dx, coords[3] + dy, coords[4] + dx, coords[5] + dy);
                        break;
                    case PathIterator.SEG_CLOSE:
                        gp.closePath();
                        break;
                }
                pIter.next();
            }
            return gp;
        }

        /**********************************************************************************/
        /***                  Logical operations on shaped rois                        ****/
        /**********************************************************************************/

        /**Unary union operator.
         * The caller is set to its union with the argument.
         * @return the union of <strong><code>this</code></strong> and <code>sr</code>
         */
        public ShapeRoi or(ShapeRoi sr) { return unaryOp(sr, OR); }

        /**Unary intersection operator.
         * The caller is set to its intersection with the argument (i.e., the overlapping regions between the
         * operands).
         * @return the overlapping regions between <strong><code>this</code></strong> and <code>sr</code>
         */
        public ShapeRoi and(ShapeRoi sr) { return unaryOp(sr, AND); }

        /**Unary exclusive or operator.
         * The caller is set to the non-overlapping regions between the operands.
         * @return the union of the non-overlapping regions of <code>this</code> and <code>sr</code>
         * @see ij.gui.Roi#xor(Roi[])
         * @see ij.gui.Overlay#xor(int[])
         */
        public ShapeRoi xor(ShapeRoi sr) { return unaryOp(sr, XOR); }

        /**Unary subtraction operator.
         * The caller is set to the result of the operation between the operands.
         * @return <strong><code>this</code></strong> subtracted from <code>sr</code>
         */
        public ShapeRoi not(ShapeRoi sr) { return unaryOp(sr, NOT); }

        ShapeRoi unaryOp(ShapeRoi sr, int op)
        {
            Area a1 = new Area(translateShape(getShape(), x, y));
            Area a2 = new Area(translateShape(sr.getShape(), sr.x, sr.y));
            switch (op)
            {
                case AND:
                    a1.intersect(a2);
                    break;
                case OR:
                    a1.add(a2);
                    break;
                case XOR:
                    a1.exclusiveOr(a2);
                    break;
                case NOT:
                    a1.subtract(a2);
                    break;
                default:
                    throw new ArgumentException("Invalid ShapeRoi operator: " + op);
            }
            Rectangle r = a1.getBounds();
            setShape(a1.createTranslated(-r.X, -r.Y).toGeneralPath());
            x = r.X;
            y = r.Y;
            startX = x;
            startY = y;
            oldX = x;
            oldY = y;
            oldWidth = width;
            oldHeight = height;
            bounds = RectangleF.Empty;
            cachedMask = null;
            return this;
            // AffineTransform at = new AffineTransform();
            // at.translate(x, y);
            // Area a1 = new Area(at.createTransformedShape(getShape()));
            // at = new AffineTransform();
            // at.translate(sr.x, sr.y);
            // Area a2 = new Area(at.createTransformedShape(sr.getShape()));
            // try
            // {
            //     switch (op)
            //     {
            //         case OR: a1.add(a2); break;
            //         case AND: a1.intersect(a2); break;
            //         case XOR: a1.exclusiveOr(a2); break;
            //         case NOT: a1.subtract(a2); break;
            //     }
            // }
            // catch (Exception e) { }
            // Rectangle r = a1.getBounds();
            // at = new AffineTransform();
            // at.translate(-r.x, -r.y);
            // setShape(new GeneralPath(at.createTransformedShape(a1)));
            // x = r.x;
            // y = r.y;
            // cachedMask = null;
            // return this;
        }

        /**********************************************************************************/
        /***         Interconversions between "regular" rois and shaped rois           ****/
        /**********************************************************************************/

        /**Converts the Roi argument to an instance of java.awt.Shape.
		 * Currently, the following conversions are supported:<br>
			<table><col><col><col><col><col><col><col>
				<thead>
					<tr><th scope=col> Roi class </th><th scope=col> Roi type </th><th scope=col> Shape </th><</tr>
				</thead>
				<tbody>
					<tr><td> ij.gui.Roi </td>       <td> Roi.RECTANGLE </td><td> java.awt.geom.Rectangle2D.Double </td></tr>
					<tr><td> ij.gui.OvalRoi </td>   <td> Roi.OVAL </td>     <td> java.awt.Polygon of the corresponding traced roi </td></tr>
					<tr><td> ij.gui.Line </td>      <td> Roi.LINE </td>     <td> java.awt.geom.Line2D.Double </td></tr>
					<tr><td> ij.gui.PolygonRoi </td><td> Roi.POLYGON </td>  <td> java.awt.Polygon or (if subpixel resolution) closed java.awt.geom.GeneralPath </td></tr>
					<tr><td> ij.gui.PolygonRoi </td><td> Roi.FREEROI </td>  <td> java.awt.Polygon or (if subpixel resolution) closed java.awt.geom.GeneralPath </td></tr>
					<tr><td> ij.gui.PolygonRoi </td><td> Roi.TRACED_ROI</td><td> java.awt.Polygon or (if subpixel resolution) closed java.awt.geom.GeneralPath </td></tr>
					<tr><td> ij.gui.PolygonRoi </td><td> Roi.POLYLINE </td> <td> open java.awt.geom.GeneralPath  </td></tr>
					<tr><td> ij.gui.PolygonRoi </td><td> Roi.FREELINE </td> <td> open java.awt.geom.GeneralPath  </td></tr>
					<tr><td> ij.gui.PolygonRoi </td><td> Roi.ANGLE </td>    <td> open java.awt.geom.GeneralPath  </td></tr>
					<tr><td> ij.gui.ShapeRoi </td>  <td> Roi.COMPOSITE </td><td> shape of argument  </td></tr>
					<tr><td> ij.gui.ShapeRoi </td>  <td> ShapeRoi.NO_TYPE</td><td> null </td></tr>
				</tbody>
			</table>
		 *
		 * @return A java.awt.geom.* object that inherits from java.awt.Shape interface.
		 *
		 */
        private Shape roiToShape(Roi roi)
        {
            if (roi.isLine())
            	roi = Roi.convertLineToArea(roi);
            Shape shape = null;
            Rectangle r = roi.getBounds();
            bool closeShape = true;
            int roiType = roi.getType();
            switch (roiType)
            {
            	case Roi.LINE:
                    Line line = (Line)roi;
            		shape = new Line2D.Double((double)(line.x1 - r.X), (double)(line.y1 - r.Y), (double)(line.x2 - r.X), (double)(line.y2 - r.Y));
            		break;
            	case Roi.RECTANGLE:
            		int arcSize = roi.getCornerDiameter();
            		if (arcSize > 0)
            			shape = new RoundRectangle2D.Double(0.0, 0.0, r.Width, r.Height, arcSize, arcSize);
            		else
            			shape = new Rectangle2D.Double(0.0, 0.0, r.Width, r.Height);
            		break;
            	case Roi.POLYLINE:
            	case Roi.FREELINE:
            	case Roi.ANGLE:
            		closeShape = false;
                    break;
            	case Roi.POLYGON:
            	case Roi.FREEROI:
            	case Roi.TRACED_ROI:
                    if (closeShape && !roi.subPixelResolution())
                    {
                        int nPoints = ((PolygonRoi)roi).getNCoordinates();
                        int[] xCoords = ((PolygonRoi)roi).getXCoordinates();
                        int[] yCoords = ((PolygonRoi)roi).getYCoordinates();
                        shape = new Polygon(xCoords, yCoords, nPoints);
                    }
                    break;
                case Roi.OVAL:
                    shape = ((OvalRoi)roi).getPolygon(false);
                    break;
            	// case Roi.OVAL:
            	// 	if (roiType == Roi.OVAL)
            	// 	{
            	// 		//shape = new Ellipse2D.Double(-0.001, -0.001, r.width+0.002, r.height+0.002); //inaccurate (though better with increased diameter) 
            	// 		shape = ((OvalRoi)roi).getPolygon(false);
            	// 	}
            	// 	else if (closeShape && !roi.subPixelResolution())
            	// 	{
            	// 		int nPoints = ((PolygonRoi)roi).getNCoordinates();
            	// 		int[] xCoords = ((PolygonRoi)roi).getXCoordinates();
            	// 		int[] yCoords = ((PolygonRoi)roi).getYCoordinates();
            	// 		shape = new Polygon(xCoords, yCoords, nPoints);
            	// 	}
            	// 	else
            	// 	{
            	// 		FloatPolygon floatPoly = roi.getFloatPolygon();
            	// 		if (floatPoly.npoints <= 1) break;
            	// 		shape = new GeneralPath(closeShape ? GeneralPath.WIND_EVEN_ODD : GeneralPath.WIND_NON_ZERO, floatPoly.npoints);
            	// 		((GeneralPath)shape).moveTo(floatPoly.xpoints[0] - r.x, floatPoly.ypoints[0] - r.y);
            	// 		for (int i = 1; i < floatPoly.npoints; i++)
            	// 			((GeneralPath)shape).lineTo(floatPoly.xpoints[i] - r.x, floatPoly.ypoints[i] - r.y);
            	// 		if (closeShape)
            	// 			((GeneralPath)shape).closePath();
            	// 	}
            	// 	break;
            	// case Roi.POINT:
            	// 	ImageProcessor mask = roi.getMask();
            	// 	byte[] maskPixels = (byte[])mask.getPixels();
            	// 	int maskWidth = mask.getWidth();
            	// 	Area area = new Area();
            	// 	for (int y = 0; y < mask.getHeight(); y++)
            	// 	{
            	// 		int yOffset = y * maskWidth;
            	// 		for (int x = 0; x < maskWidth; x++)
            	// 		{
            	// 			if (maskPixels[x + yOffset] != 0)
            	// 				area.add(new Area(new Rectangle(x, y, 1, 1)));
            	// 		}
            	// 	}
            	// 	shape = area;
            	// 	break;
            	case Roi.COMPOSITE:
            		shape = ShapeRoi.cloneShape(((ShapeRoi)roi).getShape());
            		break;
            	default:
            		throw new ArgumentException("Roi type not supported");
            }
            
            if (shape != null)
            {
            	setLocation(r.X, r.Y);
            	RectangleF shapeBounds = shape.getBounds2D();
            	Rectangle2D.Double sBounds = null;
            	// if (shapeBounds is Rectangle2D.Double)
            	//     sBounds = (Rectangle2D.Double)shapeBounds;
             //    else
            	{
            		sBounds = new Rectangle2D.Double();
            		sBounds.setRect(shapeBounds.X, shapeBounds.Y, shapeBounds.Width, shapeBounds.Height);  //convert to Rectangle2D.Double
            	}
            	this.width = (int)(Math.Max(sBounds.x, 0) + sBounds.width + 0.5);
            	this.height = (int)(Math.Max(sBounds.y, 0) + sBounds.height + 0.5);
            	if (bounds != null)
            	{
            		bounds.Width = width;
            		bounds.Height = height;
            	}
            	this.startX = x;
            	this.startY = y;
            	//IJ.log("RoiToShape: "+x+" "+y+" "+width+" "+height+" "+bounds);
            }
            return shape;
        }

        /** Constructs a GeneralPath from a float array of segment type+coordinates for each segment. 
        *  The resulting GeneralPath has winding rule WIND_EVEN_ODD, which is appropriate for closed shapes */
        static GeneralPath makeShapeFromArray(float[] array)
        {
            if (array==null) return null;
            GeneralPath s = new GeneralPath(GeneralPath.WIND_EVEN_ODD);
            int index = 0;
            float[] seg = new float[7];
            while (true)
            {
                index = getSegment(array, seg, index);
                if (index<0) break;
                int type = (int)seg[0];
                switch (type)
                {
                    case PathIterator.SEG_MOVETO:
                        s.moveTo(seg[1], seg[2]);
                        break;
                    case PathIterator.SEG_LINETO:
                        s.lineTo(seg[1], seg[2]);
                        break;
                    case PathIterator.SEG_QUADTO:
                        s.quadTo(seg[1], seg[2], seg[3], seg[4]);
                        break;
                    case PathIterator.SEG_CUBICTO:
                        s.curveTo(seg[1], seg[2], seg[3], seg[4], seg[5], seg[6]);
                        break;
                    case PathIterator.SEG_CLOSE:
                        s.closePath();
                        break;
                    default: break;
                }
            }
            return s;
        }

        /** Reads the data of a segment from an array describing the shape at as in a PathIterator. Reading starts at 'index'.
         *  The position in the array for the next segment is returned, -1 if the array ends.
         *  The segment type and coordinates of the segment are stored into 'seg' (which must have a length of at least 7) */
        private static int getSegment(float[] array, float[] seg, int index)
        {
            int len = array.Length;
            if (index>=len) return -1;
            seg[0] = array[index++];
            int type = (int)seg[0];
            int coordinateCount = nCoords(type);
            if (index+coordinateCount > len) return -1;
            for (int i = 1; i<=coordinateCount; i++)
                seg[i] = array[index++];
            return index;
        }

        /** Returns the number of coordinates for the given PathIterator segment type */
        private static int nCoords(int segmentType)
        {
            switch (segmentType)
            {
                case PathIterator.SEG_MOVETO:
                case PathIterator.SEG_LINETO:
                    return 2;
                case PathIterator.SEG_QUADTO:
                    return 4;
                case PathIterator.SEG_CUBICTO:
                    return 6;
                case PathIterator.SEG_CLOSE:
                    return 0;
                default:
                    throw new ArgumentException("Invalid Segment Type: "+segmentType);
            }
        }

        /** Saves an Roi so it can be retrieved later using getRois(). Not compatible with the other functions of this class.
         * @deprecated  Use ShapeRoi(Roi) creator and merge with <code>or(ShapeRoi)</code>. */
        void saveRoi(Roi roi)
        {
            if (savedRois==null)
                savedRois = new ArrayList();
            savedRois.Add(roi);
        }

        /**Converts a Shape into Roi object(s).
         * <br>This method parses the shape into (possibly more than one) Roi objects 
         * and returns them in an array.
         * <br>A simple, &quot;regular&quot; path results in a single Roi following these simple rules:
            <table><col><col><col>
                <thead><tr><th scope=col> Shape type </th><th scope=col> Roi class </th><th scope=col> Roi type </th></tr></thead>
                <tbody>
                    <tr><td> java.awt.geom.Rectangle2D.Double </td><td> ij.gui.Roi </td><td> Roi.RECTANGLE </td></tr>
                    <tr><td> java.awt.geom.Ellipse2D.Double </td><td> ij.gui.OvalRoi</td><td> Roi.OVAL </td></tr>
                    <tr><td> java.awt.geom.Line2D.Double </td><td> ij.gui.Line </td><td> Roi.LINE </td></tr>
                    <tr><td> java.awt.Polygon </td>	<td> ij.gui.PolygonRoi </td><td> Roi.POLYGON </td></tr>
                </tbody>
            </table>
         * <br><br>Each subpath of a <code>java.awt.geom.GeneralPath</code> is converted following these rules:
            <table frame="border"><col><col><col><col><col><col>
                <thead>
                    <tr><th rowspan="2" scope=col> Segment<br> types </th><th rowspan="2" scope=col> Number of<br> segments </th>
                        <th rowspan="2" scope=col> Closed<br> path </th><th rowspan="2" scope=col> Value of<br> forceAngle </th>
                        <th rowspan="2" scope=col> Value of<br> forceTrace </th><th rowspan="2" scope=col> Roi type </th></tr>
                </thead>
                <tbody>
                    <tr><td> lines only: </td><td align="center"> 0 </td><td>  </td><td>  </td><td>  </td><td> ShapeRoi.NO_TYPE </td></tr>
                    <tr><td>  </td><td align="center"> 1 </td><td>  </td><td>  </td><td>  </td>	<td> ShapeRoi.NO_TYPE </td></tr>
                    <tr><td>  </td><td align="center"> 2 </td><td align="center"> Y </td><td>  </td><td>  </td><td> ShapeRoi.NO_TYPE </td></tr>
                    <tr><td>  </td><td>  </td><td align="center"> N </td><td>  </td><td>  </td><td> Roi.LINE </td></tr>
                    <tr><td>  </td><td align="center"> 3 </td><td align="center"> Y </td><td align="center"> N </td><td>  </td><td> Roi.POLYGON </td></tr>
                    <tr><td>  </td><td>  </td><td align="center"> N </td><td align="center"> Y </td><td>  </td><td> Roi.ANGLE </td></tr>
                    <tr><td>  </td><td>  </td><td align="center"> N </td><td align="center"> N </td><td>  </td><td> Roi.POLYLINE </td></tr>
                    <tr><td>  </td><td align="center"> 4 </td><td align="center"> Y </td><td>  </td<td>  </td><td> Roi.RECTANGLE </td></tr>
                    <tr><td>  </td><td>  </td><td align="center"> N </td><td>  </td><td>  </td><td> Roi.POLYLINE </td></tr>
                    <tr><td>  </td><td align="center"> &lt;= MAXPOLY </td>	<td align="center"> Y </td><td>  </td><td>  </td><td> Roi.POLYGON </td></tr>
                    <tr><td>  </td><td>  </td><td align="center"> N </td><td>  </td><td>  </td><td> Roi.POLYLINE </td></tr>
                    <tr><td>  </td><td align="center"> &gt; MAXPOLY </td><td align="center"> Y </td><td>  </td>	<td align="center"> Y </td><td> Roi.TRACED_ROI </td></tr>
                    <tr><td>  </td><td>  </td><td>  </td><td>  </td><td align="center"> N </td><td> Roi.FREEROI </td></tr>
                    <tr><td>  </td><td>  </td><td align="center"> N </td><td>  </td><td>  </td><td> Roi.FREELINE </td></tr>
                    <tr><td> anything<br>else: </td><td align="center"> &lt;= 2 </td><td>  </td><td>  </td><td>  </td><td> ShapeRoi.NO_TYPE </td></tr>
                    <tr><td>  </td><td align="center"> &gt; 2 </td><td>  </td><td>  </td><td>  </td><td> ShapeRoi.SHAPE_ROI </td></tr>
                </tbody>
            </table>
         * @return an array of ij.gui.Roi objects.
         */
        public Roi[] getRois()
        {
            if (shape == null)
                return Array.Empty<Roi>();
            if (savedRois != null)
            {
                Roi[] rois = new Roi[savedRois.Count];
                for (int i = 0; i < savedRois.Count; i++)
                    rois[i] = (Roi)savedRois[i];
                return rois;
            }

            if (shape is RectangularShape rectangle)
            {
                if (shape is Ellipse2D ellipse)
                    return new Roi[] { createOvalRoi(ellipse) };
                return new Roi[] { createRectangleRoi(rectangle) };
            }
            if (shape is Line2D line)
                return new Roi[] { createLineRoi(line) };
            if (shape is Polygon polygon)
                return new Roi[] { new PolygonRoi(getFloatPolygon(polygon, false, false, true), Roi.POLYGON) };
            if (shape is GeneralPath path)
            {
                PathIterator pIter = flatten
                    ? getFlatteningPathIterator(path, flatness)
                    : path.getPathIterator();
                return parseLinearPathRois(pIter).ToArray();
            }

            PathIterator fallbackIter = flatten
                ? new FlatteningPathIterator(shape.getPathIterator(), flatness)
                : shape.getPathIterator();
            return parseLinearPathRois(fallbackIter).ToArray();
        }

        private Roi createRectangleRoi(RectangularShape rectangle)
        {
            return new Roi(
                (int)(getXBase() + rectangle.getX()),
                (int)(getYBase() + rectangle.getY()),
                (int)rectangle.getWidth(),
                (int)rectangle.getHeight());
        }

        private Roi createOvalRoi(Ellipse2D ellipse)
        {
            return new OvalRoi(
                (int)(getXBase() + ellipse.getX()),
                (int)(getYBase() + ellipse.getY()),
                (int)ellipse.getWidth(),
                (int)ellipse.getHeight());
        }

        private Roi createLineRoi(Line2D line)
        {
            return new Line(
                getXBase() + line.getX1(),
                getYBase() + line.getY1(),
                getXBase() + line.getX2(),
                getYBase() + line.getY2());
        }

        private List<Roi> parseLinearPathRois(PathIterator pIter)
        {
            List<Roi> rois = new List<Roi>();
            List<float> xPoints = new List<float>();
            List<float> yPoints = new List<float>();
            bool closed = false;
            float[] coords = new float[6];

            void FlushSubpath()
            {
                if (xPoints.Count > 0)
                {
                    float[] xpf = xPoints.ToArray();
                    float[] ypf = yPoints.ToArray();
                    int roiType = guessType(
                        xpf.Length,
                        getSubpathLength(xpf, ypf, closed),
                        isHorizontalVerticalIntOnly(xpf, ypf, closed),
                        false,
                        closed);
                    Roi roi = createRoi(xpf, ypf, roiType);
                    if (roi != null)
                        rois.Add(roi);
                }
                xPoints.Clear();
                yPoints.Clear();
                closed = false;
            }

            while (!pIter.isDone())
            {
                int segType = pIter.currentSegment(coords);
                switch (segType)
                {
                    case PathIterator.SEG_MOVETO:
                        FlushSubpath();
                        xPoints.Add(coords[0]);
                        yPoints.Add(coords[1]);
                        break;
                    case PathIterator.SEG_LINETO:
                        xPoints.Add(coords[0]);
                        yPoints.Add(coords[1]);
                        break;
                    case PathIterator.SEG_CLOSE:
                        closed = true;
                        break;
                    case PathIterator.SEG_QUADTO:
                        if (xPoints.Count > 0)
                        {
                            float x0 = xPoints[xPoints.Count - 1];
                            float y0 = yPoints[yPoints.Count - 1];
                            const int steps = 16;
                            for (int s = 1; s <= steps; s++)
                            {
                                float t = s / (float)steps;
                                float u = 1f - t;
                                xPoints.Add(u * u * x0 + 2f * u * t * coords[0] + t * t * coords[2]);
                                yPoints.Add(u * u * y0 + 2f * u * t * coords[1] + t * t * coords[3]);
                            }
                        }
                        break;
                    case PathIterator.SEG_CUBICTO:
                        if (xPoints.Count > 0)
                        {
                            float x0 = xPoints[xPoints.Count - 1];
                            float y0 = yPoints[yPoints.Count - 1];
                            const int steps = 16;
                            for (int s = 1; s <= steps; s++)
                            {
                                float t = s / (float)steps;
                                float u = 1f - t;
                                float u2 = u * u, t2 = t * t;
                                xPoints.Add(u2 * u * x0 + 3f * u2 * t * coords[0] + 3f * u * t2 * coords[2] + t2 * t * coords[4]);
                                yPoints.Add(u2 * u * y0 + 3f * u2 * t * coords[1] + 3f * u * t2 * coords[3] + t2 * t * coords[5]);
                            }
                        }
                        break;
                    default:
                        throw new ArgumentException("Invalid Segment Type: " + segType);
                }
                pIter.next();
            }

            FlushSubpath();
            return rois;
        }

        private int guessType(int nSegments, double polygonLength, bool horizontalVerticalIntOnly, bool forceTrace, bool closed)
        {
            int roiType;
            if (Double.IsNaN(polygonLength))
                roiType = Roi.COMPOSITE;
            else
            {
                bool longEdges = polygonLength / (nSegments * Math.Sqrt(nSegments)) >= 2.0;
                if (nSegments < 2)
                    roiType = NO_TYPE;
                else if (nSegments == 2)
                    roiType = closed ? NO_TYPE : Roi.LINE;
                else if (nSegments == 3 && !closed && forceAngle)
                    roiType = Roi.ANGLE;
                else if (nSegments == 4 && closed && horizontalVerticalIntOnly && longEdges && !forceTrace && !this.forceTrace)
                    roiType = Roi.RECTANGLE;
                else if (closed && horizontalVerticalIntOnly && (!longEdges || forceTrace || this.forceTrace))
                    roiType = Roi.TRACED_ROI;
                else if (nSegments <= maxPoly || longEdges)
                    roiType = closed ? Roi.POLYGON : Roi.POLYLINE;
                else
                    roiType = closed ? Roi.FREEROI : Roi.FREELINE;
            }
            return roiType;
        }

        private Roi createRoi(float[] xPoints, float[] yPoints, int roiType)
        {
            if (roiType == NO_TYPE || roiType == Roi.COMPOSITE)
                return null;
            if (xPoints == null || yPoints == null || xPoints.Length != yPoints.Length || xPoints.Length == 0)
                return null;

            float[] xpf = (float[])xPoints.Clone();
            float[] ypf = (float[])yPoints.Clone();
            float xBase = (float)getXBase();
            float yBase = (float)getYBase();
            for (int i = 0; i < xpf.Length; i++)
            {
                xpf[i] += xBase;
                ypf[i] += yBase;
            }

            switch (roiType)
            {
                case Roi.LINE:
                    return new Line(xpf[0], ypf[0], xpf[1], ypf[1]);
                case Roi.RECTANGLE:
                    double[] xMinMax = getMinMax(xpf);
                    double[] yMinMax = getMinMax(ypf);
                    return new Roi(
                        (int)xMinMax[0],
                        (int)yMinMax[0],
                        (int)xMinMax[1] - (int)xMinMax[0],
                        (int)yMinMax[1] - (int)yMinMax[0]);
                case Roi.TRACED_ROI:
                    return new PolygonRoi(toIntR(xpf), toIntR(ypf), xpf.Length, roiType);
                default:
                    return new PolygonRoi(xpf, ypf, xpf.Length, roiType);
            }
        }

        private static double[] getMinMax(float[] values)
        {
            double min = values[0];
            double max = values[0];
            for (int i = 1; i < values.Length; i++)
            {
                if (values[i] < min)
                    min = values[i];
                if (values[i] > max)
                    max = values[i];
            }
            return new[] { min, max };
        }

        private static double getSubpathLength(float[] xPoints, float[] yPoints, bool closed)
        {
            if (xPoints.Length < 2)
                return 0.0;
            double length = 0.0;
            for (int i = 1; i < xPoints.Length; i++)
                length += distance(xPoints[i - 1], yPoints[i - 1], xPoints[i], yPoints[i]);
            if (closed)
                length += distance(xPoints[xPoints.Length - 1], yPoints[yPoints.Length - 1], xPoints[0], yPoints[0]);
            return length;
        }

        private bool isHorizontalVerticalIntOnly(float[] xPoints, float[] yPoints, bool closed)
        {
            if (!allInteger(xPoints) || !allInteger(yPoints))
                return false;
            for (int i = 1; i < xPoints.Length; i++)
            {
                if (xPoints[i] != xPoints[i - 1] && yPoints[i] != yPoints[i - 1])
                    return false;
            }
            if (closed && xPoints.Length > 1 &&
                xPoints[xPoints.Length - 1] != xPoints[0] &&
                yPoints[yPoints.Length - 1] != yPoints[0])
                return false;
            return true;
        }


        /**Attempts to convert this ShapeRoi into a single non-composite Roi.
         * @return an ij.gui.Roi object or null if it cannot be simplified to become a non-composite roi.
         */
        public Roi shapeToRoi()
        {
            if (shape == null || !(shape is GeneralPath path))
                return null;
            List<Roi> rois = parseLinearPathRois(path.getPathIterator());
            return rois.Count == 1 ? rois[0] : null;
        }

        /**Attempts to convert this ShapeRoi into a single non-composite Roi.
         * For showing as a Roi, one should apply copyAttributes
         * @return an ij.gui.Roi object, which is either the non-composite roi,
         * or this ShapeRoi (if such a conversion is not possible) or null if
         * this is an empty roi.
         */
        public Roi trySimplify()
        {
            Roi roi = shapeToRoi();
            return roi == null ? this : roi;
        }

        /**Implements the rules of conversion from <code>java.awt.geom.GeneralPath</code> to <code>ij.gui.Roi</code>.
         * @param nSegments The number of segments that compose the path (= number of vertices for a polygon)
         * @param polygonLength length of polygon in pixels, or NaN if curved segments
         * @param horizontalVerticalIntOnly Indicates whether the GeneralPath is composed of only vertical and horizontal lines with integer coordinates
         * @param forceTrace Indicates that closed shapes with <code>horizontalVerticalIntOnly=true</code> should become TRACED_ROIs
         * @param closed Indicates a closed GeneralPath
         * @see #shapeToRois()
         * @return a type flag like Roi.RECTANGLE or NO_TYPE if the type cannot be determined
         */
        // private int guessType(int nSegments, double polygonLength, boolean horizontalVerticalIntOnly, boolean forceTrace, boolean closed)
        // {
        //     int roiType = Roi.RECTANGLE;
        //     if (Double.isNaN(polygonLength))
        //     {
        //         roiType = Roi.COMPOSITE;
        //     }
        //     else
        //     {
        //         // For more segments, they should be longer to qualify for a polygon with handles:
        //         // The threshold for the average segment length is 4.0 for 4 segments, 16.0 for 64 segments, 32.0 for 256 segments
        //         boolean longEdges = polygonLength/(nSegments*Math.sqrt(nSegments)) >= 2;
        //         if (nSegments < 2)
        //             roiType = NO_TYPE;
        //         else if (nSegments == 2)
        //             roiType = closed ? NO_TYPE : Roi.LINE;
        //         else if (nSegments == 3 && !closed && forceAngle)
        //             roiType = Roi.ANGLE;
        //         else if (nSegments == 4 && closed && horizontalVerticalIntOnly && longEdges && !forceTrace && !this.forceTrace)
        //             roiType = Roi.RECTANGLE;
        //         else if (closed && horizontalVerticalIntOnly && (!longEdges || forceTrace || this.forceTrace))
        //             roiType = Roi.TRACED_ROI;
        //         else if (nSegments <= MAXPOLY || longEdges)
        //             roiType = closed ? Roi.POLYGON : Roi.POLYLINE;
        //         else
        //             roiType = closed ? Roi.FREEROI : Roi.FREELINE;
        //     }
        //     //IJ.log("guessType n= "+nSegments+" len="+polygonLength+" longE="+(polygonLength/(nSegments*Math.sqrt(nSegments)) >= 2)+" hvert="+horizontalVerticalIntOnly+" clos="+closed+" -> "+roiType);
        //     return roiType;
        // }

        /**Creates a 'classical' (non-Shape) Roi object based on the arguments.
         * @see #shapeToRois()
         * @param xPoints the x coordinates
         * @param yPoints the y coordinates
         * @param type the type flag
         * @return a ij.gui.Roi object or null
         */
        // private Roi createRoi(float[] xPoints, float[] yPoints, int roiType)
        // {
        //     if (roiType == NO_TYPE || roiType == Roi.COMPOSITE) return null;
        //     Roi roi = null;
        //     if (xPoints == null || yPoints == null || xPoints.length != yPoints.length || xPoints.length==0) return null;
        //
        //     Tools.addToArray(xPoints, (float)getXBase());
        //     Tools.addToArray(yPoints, (float)getYBase());
        //
        //     switch (roiType)
        //     {
        //         case Roi.LINE: roi = new ij.gui.Line(xPoints[0], yPoints[0], xPoints[1], yPoints[1]); break;
        //         case Roi.RECTANGLE:
        //             double[] xMinMax = Tools.getMinMax(xPoints);
        //             double[] yMinMax = Tools.getMinMax(yPoints);
        //             roi = new Roi((int)xMinMax[0], (int)yMinMax[0],
        //                     (int)xMinMax[1] - (int)xMinMax[0], (int)yMinMax[1] - (int)yMinMax[0]);
        //             break;
        //         case TRACED_ROI:
        //             roi = new PolygonRoi(toIntR(xPoints), toIntR(yPoints), xPoints.length, roiType);
        //             break;
        //         default:
        //             roi = new PolygonRoi(xPoints, yPoints, xPoints.length, roiType);
        //             break;
        //     }
        //     return roi;
        // }


        /**********************************************************************************/
        /***                                   Geometry                                ****/
        /**********************************************************************************/

        /** Checks whether the center of the specified pixel inside of this ROI's shape boundaries.
         *  Note the ImageJ convention of 0.5 pixel shift between outline and pixel center,
         *  i.e., pixel (0,0) is enclosed by the rectangle spanned between (0,0) and (1,1).
         *  The value slightly below 0.5 is for rounding according to the ImageJ convention
         *  (which is opposite to that of the java.awt.Shape class):
         *  In ImageJ, points exactly at the left (right) border are considered outside (inside);
         *  points exactly on horizontal borders, are considered outside (inside) at the border
         *  with the lower (higher) y.
         */
        // public boolean contains(int x, int y)
        // {
        //     if (shape==null) return false;
        //     return shape.contains(x-this.x+0.494, y-this.y+0.49994);
        // }
        //
        // /** Returns whether coordinate (x,y) is contained in the Roi.
        //  *  Note that the coordinate (0,0) is the top-left corner of pixel (0,0).
        //  *  Use contains(int, int) to determine whether a given pixel is contained in the Roi. */
        // public boolean containsPoint(double x, double y)
        // {
        //     if (!super.containsPoint(x, y))
        //         return false;
        //     return shape.contains(x-this.x+1e-3, y-this.y+1e-6); //adding a bit to reduce the likelyhood of numerical errors at integers
        // }
        //
        public override bool contains(int x, int y)
        {
            if (shape == null) return false;
            return shape.contains(x - this.x + 0.494, y - this.y + 0.49994);
        }

        public override bool containsPoint(double x, double y)
        {
            if (!base.containsPoint(x, y))
                return false;
            if (shape == null) return false;
            return shape.contains(x - this.x + 1e-3, y - this.y + 1e-6);
        }

        /** Returns the perimeter of this ShapeRoi. */
        public override double getLength()
        {
            if (width == 0 && height == 0)
                return 0.0;
            if (shape == null)
                return 0.0;
            if (shape is Polygon polygon)
                return getPolygonLength(polygon, getPixelWidth(), getPixelHeight());
            if (shape is RectangularShape rectangle)
                return getRectangleLength(rectangle);
            if (shape is GeneralPath path)
                return getLinearPathLength(path.getPathIterator(), getPixelWidth(), getPixelHeight());
            return getLinearPathLength(new FlatteningPathIterator(shape.getPathIterator(), flatness), getPixelWidth(), getPixelHeight());
        }
        //
        // /** Returns a path iterator for this ROI's shape containing no curved (only straight) segments */
        // PathIterator getFlatteningPathIterator(Shape s, double fl)
        // {
        //     return s.getPathIterator(new AffineTransform(), fl);
        // }
        //
        // /**Length of the control polygon of the cubic B&eacute;zier curve argument, in double precision.*/
        // double cplength(CubicCurve2D.Double c)
        // {
        //     return Math.sqrt(sqr(c.ctrlx1-c.x1) + sqr(c.ctrly1-c.y1)) +
        //             Math.sqrt(sqr(c.ctrlx2-c.ctrlx1) + sqr(c.ctrly2-c.ctrly1)) +
        //             Math.sqrt(sqr(c.x2-c.ctrlx2) + sqr(c.y2-c.ctrly2));
        // }
        //
        // /**Length of the control polygon of the quadratic B&eacute;zier curve argument, in double precision.*/
        // double qplength(QuadCurve2D.Double c)
        // {
        //     return Math.sqrt(sqr(c.ctrlx-c.x1) + sqr(c.ctrly-c.y1)) +
        //             Math.sqrt(sqr(c.x2-c.ctrlx) + sqr(c.y2-c.ctrly));
        // }
        //
        // /**Length of the chord between the end points of the cubic B&eacute;zier curve argument, in double precision.*/
        // double cclength(CubicCurve2D.Double c)
        // {
        //     return Math.sqrt(sqr(c.x2-c.x1) + sqr(c.y2-c.y1));
        // }
        //
        // /**Length of the chord between the end points of the quadratic B&eacute;zier curve argument, in double precision.*/
        // double qclength(QuadCurve2D.Double c)
        // {
        //     return Math.sqrt(sqr(c.x2-c.x1) + sqr(c.y2-c.y1));
        // }
        //
        // /**Calculates the length of a cubic B&eacute;zier curve specified in double precision.
        //  * The algorithm is based on the theory presented in paper <br>
        //  * &quot;Jens Gravesen. Adaptive subdivision and the length and energy of B&eacute;zier curves. Computational Geometry <strong>8:</strong><em>13-31</em> (1997)&quot;
        //  * implemented using <code>java.awt.geom.CubicCurve2D.Double</code>.
        //  * Please visit {@link <a href="http://www.graphicsgems.org/gems.html#gemsiv">Graphics Gems IV</a>} for
        //  * examples of other possible implementations in C and C++.
        //  */
        // double cBezLength(CubicCurve2D.Double c)
        // {
        //     double l = 0.0;
        //     double cl = cclength(c);
        //     double pl = cplength(c);
        //     if ((pl-cl)/2.0 > maxerror)
        //     {
        //         CubicCurve2D.Double[] cc = cBezSplit(c);
        //         for (int i = 0; i<2; i++) l+=cBezLength(cc[i]);
        //         return l;
        //     }
        //     l = 0.5*pl+0.5*cl;
        //     return l;
        // }
        //
        // /**Calculates the length of a quadratic B&eacute;zier curve specified in double precision.
        //  * The algorithm is based on the theory presented in paper <br>
        //  * &quot;Jens Gravesen. Adaptive subdivision and the length and energy of B&eacute;zier curves. Computational Geometry <strong>8:</strong><em>13-31</em> (1997)&quot;
        //  * implemented using <code>java.awt.geom.CubicCurve2D.Double</code>.
        //  * Please visit {@link <a href="http://www.graphicsgems.org/gems.html#gemsiv">Graphics Gems IV</a>} for
        //  * examples of other possible implementations in C and C++.
        //  */
        // double qBezLength(QuadCurve2D.Double c)
        // {
        //     double l = 0.0;
        //     double cl = qclength(c);
        //     double pl = qplength(c);
        //     if ((pl-cl)/2.0 > maxerror)
        //     {
        //         QuadCurve2D.Double[] cc = qBezSplit(c);
        //         for (int i = 0; i<2; i++) l+=qBezLength(cc[i]);
        //         return l;
        //     }
        //     l = (2.0*pl+cl)/3.0;
        //     return l;
        // }
        //
        // /**Splits a cubic B&eacute;zier curve in half.
        //  * @param c A cubic B&eacute;zier curve to be divided
        //  * @return an array with the left and right cubic B&eacute;zier subcurves
        //  *
        //    */
        // CubicCurve2D.Double[] cBezSplit(CubicCurve2D.Double c)
        // {
        //     CubicCurve2D.Double[] cc = new CubicCurve2D.Double[2];
        //     for (int i = 0; i<2; i++) cc[i] = new CubicCurve2D.Double();
        //     c.subdivide(cc[0], cc[1]);
        //     return cc;
        // }
        //
        // /**Splits a quadratic B&eacute;zier curve in half.
        //  * @param c A quadratic B&eacute;zier curve to be divided
        //  * @return an array with the left and right quadratic B&eacute;zier subcurves
        //  *
        //    */
        // QuadCurve2D.Double[] qBezSplit(QuadCurve2D.Double c)
        // {
        //     QuadCurve2D.Double[] cc = new QuadCurve2D.Double[2];
        //     for (int i = 0; i<2; i++) cc[i] = new QuadCurve2D.Double();
        //     c.subdivide(cc[0], cc[1]);
        //     return cc;
        // }

        // c is an array of even length with x0, y0, x1, y1, ... ,xn, yn coordinate pairs
        /**Scales a coordinate array with the size calibration of a 2D image.
         * The array is modified in place.
         * @param c Array of coordinates in double precision with a <strong>fixed</strong> structure:<br>
         * <code>x0,y0,x1,y1,....,xn,yn</code> and with even length of <code>2*(n+1)</code>.
         * @param pw The x-scale of the image.
         * @param ph The y-scale of the image.
         * @param n  number of values in <code>c</code> that should be modified (must be less or equal to the size of <code>c</code>
         *
         */
        void scaleCoords(double[] c, int n, double pw, double ph)
        {
            for (int i = 0; i<n;)
            {
                c[i++]*=pw;
                c[i++]*=ph;
            }
        }

        /** Applies an offset xBase, yBase to the n coordinates, which are supposed to be in x, y, x, y ... sequence */
        static void addOffset(float[] c, int n, float xBase, float yBase)
        {
            for (int i = 0; i<n;)
            {
                c[i++] += xBase;
                c[i++] += yBase;
            }
        }

        private static double getPolygonLength(Polygon polygon, double pixelWidth, double pixelHeight)
        {
            if (polygon.npoints < 2)
                return 0.0;
            double length = 0.0;
            for (int i = 1; i < polygon.npoints; i++)
                length += distance(
                    scaleX(polygon.xpoints[i - 1], pixelWidth),
                    scaleY(polygon.ypoints[i - 1], pixelHeight),
                    scaleX(polygon.xpoints[i], pixelWidth),
                    scaleY(polygon.ypoints[i], pixelHeight));
            length += distance(
                scaleX(polygon.xpoints[polygon.npoints - 1], pixelWidth),
                scaleY(polygon.ypoints[polygon.npoints - 1], pixelHeight),
                scaleX(polygon.xpoints[0], pixelWidth),
                scaleY(polygon.ypoints[0], pixelHeight));
            return length;
        }

        private double getRectangleLength(RectangularShape rectangle)
        {
            return 2.0 * rectangle.getWidth() * getPixelWidth() + 2.0 * rectangle.getHeight() * getPixelHeight();
        }

        private double getPixelWidth()
        {
            return imp != null ? imp.getCalibration().pixelWidth : 1.0;
        }

        private double getPixelHeight()
        {
            return imp != null ? imp.getCalibration().pixelHeight : 1.0;
        }

        private static double getLinearPathLength(PathIterator iterator, double pixelWidth, double pixelHeight)
        {
            double length = 0.0;
            bool hasCurrentPoint = false;
            double startX = 0.0;
            double startY = 0.0;
            double lastX = 0.0;
            double lastY = 0.0;
            float[] coords = new float[6];
            while (!iterator.isDone())
            {
                int segType = iterator.currentSegment(coords);
                switch (segType)
                {
                    case PathIterator.SEG_MOVETO:
                        startX = lastX = scaleX(coords[0], pixelWidth);
                        startY = lastY = scaleY(coords[1], pixelHeight);
                        hasCurrentPoint = true;
                        break;
                    case PathIterator.SEG_LINETO:
                        double lineX = scaleX(coords[0], pixelWidth);
                        double lineY = scaleY(coords[1], pixelHeight);
                        if (hasCurrentPoint)
                            length += distance(lastX, lastY, lineX, lineY);
                        lastX = lineX;
                        lastY = lineY;
                        hasCurrentPoint = true;
                        break;
                    case PathIterator.SEG_CLOSE:
                        if (hasCurrentPoint)
                        {
                            length += distance(lastX, lastY, startX, startY);
                            lastX = startX;
                            lastY = startY;
                        }
                        break;
                    case PathIterator.SEG_QUADTO:
                        double quadCtrlX = scaleX(coords[0], pixelWidth);
                        double quadCtrlY = scaleY(coords[1], pixelHeight);
                        double quadEndX = scaleX(coords[2], pixelWidth);
                        double quadEndY = scaleY(coords[3], pixelHeight);
                        if (hasCurrentPoint)
                            length += qBezLength(lastX, lastY, quadCtrlX, quadCtrlY, quadEndX, quadEndY, MAXERROR);
                        lastX = quadEndX;
                        lastY = quadEndY;
                        hasCurrentPoint = true;
                        break;
                    case PathIterator.SEG_CUBICTO:
                        double cubicCtrlX1 = scaleX(coords[0], pixelWidth);
                        double cubicCtrlY1 = scaleY(coords[1], pixelHeight);
                        double cubicCtrlX2 = scaleX(coords[2], pixelWidth);
                        double cubicCtrlY2 = scaleY(coords[3], pixelHeight);
                        double cubicEndX = scaleX(coords[4], pixelWidth);
                        double cubicEndY = scaleY(coords[5], pixelHeight);
                        if (hasCurrentPoint)
                            length += cBezLength(lastX, lastY, cubicCtrlX1, cubicCtrlY1, cubicCtrlX2, cubicCtrlY2, cubicEndX, cubicEndY, MAXERROR);
                        lastX = cubicEndX;
                        lastY = cubicEndY;
                        hasCurrentPoint = true;
                        break;
                    default:
                        throw new ArgumentException("Invalid Segment Type: " + segType);
                }
                iterator.next();
            }
            return length;
        }

        private static double scaleX(double x, double pixelWidth)
        {
            return x * pixelWidth;
        }

        private static double scaleY(double y, double pixelHeight)
        {
            return y * pixelHeight;
        }

        private static double qBezLength(double x1, double y1, double ctrlX, double ctrlY, double x2, double y2, double maxerror)
        {
            double chordLength = distance(x1, y1, x2, y2);
            double polygonLength = distance(x1, y1, ctrlX, ctrlY) + distance(ctrlX, ctrlY, x2, y2);
            if ((polygonLength - chordLength) / 2.0 > maxerror)
            {
                double x12 = (x1 + ctrlX) / 2.0;
                double y12 = (y1 + ctrlY) / 2.0;
                double x23 = (ctrlX + x2) / 2.0;
                double y23 = (ctrlY + y2) / 2.0;
                double x123 = (x12 + x23) / 2.0;
                double y123 = (y12 + y23) / 2.0;
                return qBezLength(x1, y1, x12, y12, x123, y123, maxerror) +
                       qBezLength(x123, y123, x23, y23, x2, y2, maxerror);
            }
            return (2.0 * polygonLength + chordLength) / 3.0;
        }

        private static double cBezLength(double x1, double y1, double ctrlX1, double ctrlY1, double ctrlX2, double ctrlY2, double x2, double y2, double maxerror)
        {
            double chordLength = distance(x1, y1, x2, y2);
            double polygonLength = distance(x1, y1, ctrlX1, ctrlY1) +
                                   distance(ctrlX1, ctrlY1, ctrlX2, ctrlY2) +
                                   distance(ctrlX2, ctrlY2, x2, y2);
            if ((polygonLength - chordLength) / 2.0 > maxerror)
            {
                double x12 = (x1 + ctrlX1) / 2.0;
                double y12 = (y1 + ctrlY1) / 2.0;
                double x23 = (ctrlX1 + ctrlX2) / 2.0;
                double y23 = (ctrlY1 + ctrlY2) / 2.0;
                double x34 = (ctrlX2 + x2) / 2.0;
                double y34 = (ctrlY2 + y2) / 2.0;
                double x123 = (x12 + x23) / 2.0;
                double y123 = (y12 + y23) / 2.0;
                double x234 = (x23 + x34) / 2.0;
                double y234 = (y23 + y34) / 2.0;
                double x1234 = (x123 + x234) / 2.0;
                double y1234 = (y123 + y234) / 2.0;
                return cBezLength(x1, y1, x12, y12, x123, y123, x1234, y1234, maxerror) +
                       cBezLength(x1234, y1234, x234, y234, x34, y34, x2, y2, maxerror);
            }
            return 0.5 * polygonLength + 0.5 * chordLength;
        }

        private static double distance(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /** Retrieves the end points and control points of the path as a float array. The array 
         *  contains a sequence of variable length segments that use from from one to seven array elements.
         *  The first element of a segment is the type as defined in the PathIterator interface. SEG_MOVETO 
         *  and SEG_LINETO segments also include two coordinates (one end point), SEG_QUADTO segments include four 
         *  coordinates and SEG_CUBICTO segments include six coordinates (three points).
         *  Coordinates are with respect to the image bounds, not the Roi bounds. */
        public float[] getShapeAsArray()
        {
            return getShapeAsArray(shape, (float)getXBase(), (float)getYBase());
        }

        /** Converts a java.awt.Shape to an array of segment types and coordinates.
         *  'xBase' and 'yBase' are added to the x and y coordinates, respectively. */
        static float[] getShapeAsArray(Shape shape, float xBase, float yBase)
        {
            if (shape==null) return null;
            PathIterator pIt = shape.getPathIterator();
            List<float> shapeArray = new List<float>();
            float[] coords = new float[6];
            while (!pIt.isDone())
            {
                int segType = pIt.currentSegment(coords);
                shapeArray.Add(segType);
                int coordinateCount = nCoords(segType);
                if (coordinateCount > 0)
                {
                    float[] segmentCoords = new float[coordinateCount];
                    Array.Copy(coords, segmentCoords, coordinateCount);
                    addOffset(segmentCoords, coordinateCount, xBase, yBase);
                    shapeArray.AddRange(segmentCoords);
                }
                pIt.next();
            }
            return shapeArray.ToArray();
        }

        static int ALL_ROIS = 0, ONE_ROI = 1, GET_LENGTH = 2; //task types
        static int NO_SEGMENT_ANY_MORE = -1; //pseudo segment type when closed
        /**Parses the geometry of this ROI's shape by means of the shape's PathIterator;
         * Depending on the <code>task</code> and <code>rois</code> argument it will:
         * <br>- create a single non-Shape Roi and add it to <code>rois</code> in case
         *       there is only one subpath, otherwise add this Roi unchanged to <code>rois</code>
         *       (task = ONE_ROI and rois non-null)
         * <br>- add each subpath as a Roi to rois; curved subpaths will be flattened, i.e. converted to a
         *       polygon approximation (task != ONE_ROI and rois non-null)
         * <br>- measure the combined length of all subpaths/Rois and return it (task = GET_LENGTH, rois may be null)
         * @param pIter the PathIterator to be parsed.
         * @param params an array with one element that will hold the calculated total length of the rois if its initial value is 0.
         *        If params holds the value SHAPE_TO_ROI, it will be tried to convert this ShapeRoi to a non-composite Roi. If this
         *        is not possible and this ShapeRoi is not empty, a reference to this ShapeRoi will be returned.
         * @param rois an ArrayList that will hold ij.gui.Roi objects constructed from subpaths of this path;
         *        may be null only when <code>task = GET_LENGTH</code>
         * (see @link #shapeToRois()} for details;
         * @return Total length if task = GET_LENGTH.*/
        // double parsePath(PathIterator pIter, int task, ArrayList rois)
        // {
        //     if (pIter==null || pIter.isDone())
        //         return 0.0;
        //     double pw = 1.0, ph = 1.0;
        //     if (imp!=null)
        //     {
        //         Calibration cal = imp.getCalibration();
        //         pw = cal.pixelWidth;
        //         ph = cal.pixelHeight;
        //     }
        //     float xbase = (float)getXBase();
        //     float ybase = (float)getYBase();
        //
        //     FloatArray xPoints = new FloatArray();    //vertex coordinates of current subpath
        //     FloatArray yPoints = new FloatArray();
        //     FloatArray shapeArray = new FloatArray(); //values for creating a GeneralPath for the current subpath
        //     boolean getLength = task == GET_LENGTH;
        //     int nSubPaths = 0;           // the number of subpaths
        //     boolean horVertOnly = true; // subpath has only horizontal or vertical lines
        //     boolean closed = false;
        //     //boolean success = false;
        //     float[] fcoords = new float[6];  // unscaled float coordinates of the path segment
        //     double[] coords = new double[6]; // scaled (calibrated) coordinates of the path segment
        //     double startCalX = 0.0;   // start x of subpath (scaled)
        //     double startCalY = 0.0;   // start y of subpath (scaled)
        //     double lastCalX = 0.0;    // x of previous point in the subpath (scaled)
        //     double lastCalY = 0.0;    // y of previous point in the subpath (scaled)
        //     double pathLength = 0.0;  // calibrated pathLength/perimeter of current curve
        //     double totalLength = 0.0; // sum of all calibrated path lengths/perimeters
        //     double uncalLength = 0.0; // uncalibrated length of polygon, NaN in case of curves
        //     boolean done = false;
        //     while (true)
        //     {
        //         int segType = done ? NO_SEGMENT_ANY_MORE : pIter.currentSegment(fcoords);  //read segment (if there is one more)
        //         int nCoords = 0;               //will be number of coordinates supplied with the segment
        //         if (!done)
        //         {
        //             nCoords = nCoords(segType);
        //             if (getLength)
        //             {           //make scaled coodinates to calculate the length
        //                 pIter.currentSegment(coords);
        //                 scaleCoords(coords, nCoords, pw, ph);
        //             }
        //             pIter.next();
        //             done = pIter.isDone();
        //         }
        //
        //         //IJ.log("segType="+segType+" nCoord="+nCoords+" done="+done+" nPoi="+nPoints+" len="+pathLength);
        //         if (segType == NO_SEGMENT_ANY_MORE || (segType == PathIterator.SEG_MOVETO && xPoints.size()>0))
        //         {
        //             // subpath finished: analyze it & create roi if appropriate
        //             closed = closed || (xPoints.size()>0 && xPoints.get(0) == xPoints.getLast() && yPoints.get(0) == yPoints.getLast());
        //             float[] xpf = xPoints.toArray();
        //             float[] ypf = yPoints.toArray();
        //             if (Double.isNaN(uncalLength) || !allInteger(xpf) || !allInteger(ypf))
        //                 horVertOnly = false;         //allow conversion to rectangle or traced roi only for integer coordinates
        //             boolean forceTrace = getLength && (!done || nSubPaths>0);  //when calculating the length for >1 subpath, assume traced rois if it can be such
        //             int roiType = guessType(xPoints.size(), uncalLength, horVertOnly, forceTrace, closed);
        //             Roi roi = null;
        //             if (roiType == COMPOSITE && rois != null)
        //             { //for ShapeRois with curves, we have the length from the path already, make roi only if needed
        //                 Shape shape = makeShapeFromArray(shapeArray.toArray());  //the curved subpath (image pixel coordinates)
        //                 FloatPolygon fp = getFloatPolygon(shape, FLATNESS, /*separateSubpaths=*/ false, /*addPointForClose=*/ false, /*absoluteCoord=*/ false);
        //                 roi = new PolygonRoi(fp, FREEROI);
        //             }
        //             else if (roiType != NO_TYPE)
        //             { //NO_TYPE looks like an empty roi; only return non-empty rois
        //                 roi = createRoi(xpf, ypf, roiType);
        //             }
        //             if (rois != null && roi != null)
        //                 rois.add(roi);
        //             if (task == ONE_ROI)
        //             {
        //                 if (rois.size() > 1)
        //                 {       //we can't make a single roi from this; so we can only keep the roi as it is
        //                     rois.clear();
        //                     rois.add(this);
        //                     return 0.0;
        //                 }
        //             }
        //             if (getLength && roi != null && !Double.isNaN(uncalLength))
        //             {
        //                 roi.setImage(imp);           //calibration
        //                 pathLength = roi.getLength();//we don't use the path length of the Shape; e.g. for traced rois ImageJ has a better algorithm
        //                 roi.setImage(null);
        //             }
        //             totalLength += pathLength;
        //         }
        //         if (segType == NO_SEGMENT_ANY_MORE)  // b r e a k   t h e   l o o p
        //             return getLength ? totalLength : 0;
        //
        //         closed = false;
        //         switch (segType)
        //         {
        //             case PathIterator.SEG_MOVETO:    //we start a new subpath
        //                 xPoints.clear();
        //                 yPoints.clear();
        //                 shapeArray.clear();
        //                 nSubPaths++;
        //                 pathLength = 0;
        //                 startCalX = coords[0];
        //                 startCalY = coords[1];
        //                 closed = false;
        //                 horVertOnly = true;
        //                 break;
        //             case PathIterator.SEG_LINETO:
        //                 pathLength += Math.sqrt(sqr(lastCalY-coords[1])+sqr(lastCalX-coords[0]));
        //                 break;
        //             case PathIterator.SEG_QUADTO:
        //                 if (getLength)
        //                 {
        //                     QuadCurve2D.Double curve = new QuadCurve2D.Double(lastCalX, lastCalY, coords[0], coords[2], coords[2], coords[3]);
        //                     pathLength += qBezLength(curve);
        //                 }
        //                 uncalLength = Double.NaN;    // not a polygon
        //                 break;
        //             case PathIterator.SEG_CUBICTO:
        //                 if (getLength)
        //                 {
        //                     CubicCurve2D.Double curve = new CubicCurve2D.Double(lastCalX, lastCalY, coords[0], coords[1], coords[2], coords[3], coords[4], coords[5]);
        //                     pathLength += cBezLength(curve);
        //                 }
        //                 uncalLength = Double.NaN;    // not a polygon
        //                 break;
        //             case PathIterator.SEG_CLOSE:
        //                 pathLength += Math.sqrt(sqr(lastCalX-startCalX) + sqr(lastCalY-startCalY));
        //                 fcoords[0] = xPoints.get(0); //destination coordinates; with these we can handle it as SEG_LINETO
        //                 fcoords[1] = yPoints.get(0);
        //                 closed = true;
        //                 break;
        //             default:
        //                 break;
        //         }
        //         if (xPoints.size()>0 && (segType == PathIterator.SEG_LINETO || segType == PathIterator.SEG_CLOSE))
        //         {
        //             float dx = fcoords[0] - xPoints.getLast();
        //             float dy = fcoords[1] - yPoints.getLast();
        //             uncalLength += Math.sqrt(sqr(dx) + sqr(dy));
        //             if (dx != 0f && dy != 0f) horVertOnly = false;
        //         }
        //
        //         if (nCoords > 0)
        //         {
        //             xPoints.add(fcoords[nCoords - 2]); // the last coordinates are the end point of the segment
        //             yPoints.add(fcoords[nCoords - 1]);
        //             lastCalX = coords[nCoords - 2];
        //             lastCalY = coords[nCoords - 1];
        //         }
        //         shapeArray.add(segType);
        //         addOffset(fcoords, nCoords, xbase, ybase); // shift the shape to image origin
        //         shapeArray.add(fcoords, nCoords(segType));
        //     }
        // }

        /** Non-destructively draws the shape of this object on the associated ImagePlus. */
        public override void draw(Graphics g)
        {
            if (g == null || shape == null) return;
            FloatPolygon fp = getFloatPolygon(FLATNESS, true, true, true);
            if (fp == null || fp.npoints == 0) return;
            Color color = strokeColor != Color.Empty ? strokeColor : ROIColor;
            bool activeOverlay = !overlay && isActiveOverlayRoi();
            if (activeOverlay)
                color = color == Color.Cyan ? Color.Magenta : Color.Cyan;
            mag = getMagnification();
            using var gp = new GraphicsPath(FillMode.Alternate);
            var pts = new List<PointF>();
            for (int i = 0; i < fp.npoints; i++)
            {
                float px = fp.xpoints[i];
                float py = fp.ypoints[i];
                if (float.IsNaN(px) || float.IsNaN(py))
                {
                    if (pts.Count >= 2)
                        gp.AddLines(pts.ToArray());
                    pts.Clear();
                    continue;
                }
                pts.Add(new PointF((float)screenXD(px), (float)screenYD(py)));
            }
            if (pts.Count >= 2)
                gp.AddLines(pts.ToArray());

            if (fillColor != Color.Empty)
            {
                using var brush = new SolidBrush(fillColor);
                g.FillPath(brush, gp);
                if (activeOverlay)
                {
                    using var pen = new Pen(Color.Cyan, Math.Max(1f, (float)(getStrokeWidth() * mag)));
                    g.DrawPath(pen, gp);
                }
            }
            else
            {
                float pw = (ic != null && ic.getCustomRoi()) || isCursor()
                    ? Math.Max(1f, getStrokeWidth())
                    : Math.Max(1f, (float)(getStrokeWidth() * mag));
                using var pen = new Pen(color, pw);
                g.DrawPath(pen, gp);
            }
            if (state != NORMAL && imp != null && imp.getRoi() != null)
                showStatus();
            if (updateFullWindow)
            {
                updateFullWindow = false;
                imp?.draw();
            }
        }

        public void drawRoiBrush(Graphics g)
        {
            //todo:
            // g.setColor(ROIColor);
            // int size = Toolbar.getBrushSize();
            // if (size==0 || ic==null)
            //     return;
            // int flags = ic.getModifiers();
            // if ((flags&16)==0) return; // exit if mouse button up
            // int osize = size;
            // size = (int)(size*mag);
            // Point p = ic.getCursorLoc();
            // int sx = ic.screenX(p.x);
            // int sy = ic.screenY(p.y);
            // int offset = (int)Math.round(ic.getMagnification()/2.0);
            // if ((osize&1)==0)
            //     offset=0; // not needed when brush width even
            // g.drawOval(sx-size/2+offset, sy-size/2+offset, size, size);
        }

        /**Draws the shape of this object onto the specified ImageProcessor.
         * <br> This method will always draw a flattened version of the actual shape
         * (i.e., all curve segments will be approximated by line segments).
         */
        public override void drawPixels(ImageProcessor ip)
        {
            FloatPolygon points = getFloatPolygon(flatness, false, true, true);
            if (points == null || points.npoints == 0)
                return;
            bool hasCurrentPoint = false;
            for (int i = 0; i < points.npoints; i++)
            {
                float xpoint = points.xpoints[i];
                float ypoint = points.ypoints[i];
                if (float.IsNaN(xpoint) || float.IsNaN(ypoint))
                {
                    hasCurrentPoint = false;
                    continue;
                }
                int ix = (int)xpoint;
                int iy = (int)ypoint;
                if (!hasCurrentPoint)
                {
                    ip.moveTo(ix, iy);
                    hasCurrentPoint = true;
                }
                else
                {
                    ip.lineTo(ix, iy);
                }
            }
        }

        /** Returns this ROI's mask pixels as a ByteProcessor with pixels "in" the mask
         *  set to white (255) and pixels "outside" the mask set to black (0).
         *  Takes into account the usual ImageJ convention of 0.5 pxl shift between the outline and pixel
         *  coordinates; e.g., pixel (0,0) is surrounded by the rectangle spanned between (0,0) and (1,1).
         *  Note that apart from the 0.5 pixel shift, ImageJ has different convention for the border points
         *  than the java.awt.Shape class:
         *  In ImageJ, points exactly at the left (right) border are considered outside (inside);
         *  points exactly on horizontal borders, are considered outside (inside) at the border
         *  with the lower (higher) y.
         *  */
        public override ImageProcessor getMask()
        {
            if (shape==null)
                return null;
            ImageProcessor mask = cachedMask;
            if (mask!=null && mask.getPixels()!=null && mask.getWidth()==width && mask.getHeight()==height)
                return mask;
            /* The following code using Graphics2D.fill would in principle work, but is very inaccurate
             * at least with Oracle Java 8 or OpenJDK Java 10.
             * For near-vertical polgon edges of 1000 pixels length, the deviation can be >0.8 pixels in x.
             * Thus, approximating the shape by a polygon and using the PolygonFiller is more accurate
             * (and roughly equally fast). --ms Jan 2018 */
            /*BufferedImage bi = new BufferedImage(width, height, BufferedImage.TYPE_BYTE_GRAY);
            Graphics2D g2d = bi.createGraphics();
            g2d.setColor(Color.white);
            g2d.transform(AffineTransform.getTranslateInstance(-0.48, -0.49994)); //very inaccurate, only reasonable with "-0.48"
            g2d.fill(shape);
            Raster raster = bi.getRaster();
            DataBufferByte buffer = (DataBufferByte)raster.getDataBuffer();		
            byte[] mask = buffer.getData();
            cachedMask = new ByteProcessor(width, height, mask, null);
            cachedMask.setThreshold(255,255,ImageProcessor.NO_LUT_UPDATE);*/
            FloatPolygon fpoly = getFloatPolygon(FILL_FLATNESS, true, false, false);
            PolygonFiller pf = new PolygonFiller(fpoly.xpoints, fpoly.ypoints, fpoly.npoints, (float)(getXBase()-x), (float)(getYBase()-y));
            mask = pf.getMask(width, height);
            cachedMask = mask;
            return mask;
        }

        /**Returns a reference to the Shape object encapsulated by this ShapeRoi. */
        public Shape getShape()
        {
            return shape;
        }

        public GraphicsPath getShapeAsGraphicsPath()
        {
            return new GraphicsPath();
        }

        public Shape parseGraphicsPathAsShape(GraphicsPath path)
        {
            return shape;
        }

        /**Sets the <code>java.awt.Shape</code> object encapsulated by <strong><code>this</code></strong>
         * to the argument.
         * <br>This object will hold a (shallow) copy of the shape argument. If a deep copy
         * of the shape argumnt is required, then a clone of the argument should be passed
         * in; a possible example is <code>setShape(ShapeRoi.cloneShape(shape))</code>.
         * @return <strong><code>false</code></strong> if the argument is null.
         */
        bool setShape(Shape rhs)
        {
            bool result = true;
            if (rhs==null) return false;
            if (shape.Equals(rhs)) return false;
            shape = rhs;
            type = Roi.COMPOSITE;
            Rectangle rect = shape.getBounds();
            width = rect.Width;
            height = rect.Height;
            return true;
        }

        /**Returns the element with the smallest value in the array argument.*/
        private int min(int[] array)
        {
            int val = array[0];
            for (int i = 1; i<array.Length; i++) val = Math.Min(val, array[i]);
            return val;
        }

        /**Returns the element with the largest value in the array argument.*/
        private int max(int[] array)
        {
            int val = array[0];
            for (int i = 1; i<array.Length; i++) val = Math.Max(val, array[i]);
            return val;
        }

        static ShapeRoi getCircularRoi(int x, int y, int width)
        {
            return new ShapeRoi(new OvalRoi(x - width / 2, y - width / 2, width, width));
        }

        /** Always returns -1 since ShapeRois do not have handles. */
        public override int isHandle(int sx, int sy)
        {
            return -1;
        }

        /** Used by the getSelectionCoordinates macro function */
        public FloatPolygon getSelectionCoordinates()
        {
            return getFloatPolygon(FLATNESS, true, false, true);
        }

        /** Returns a FloatPolygon with all vertices of the flattened shape, i.e., the shape approximated by
         *  straight line segments. This method is for listing the coordinates and creating the convex hull.
         *  @param flatness Roughly the maximum allowable distance between the shape and the approximate polygon
         *  @param separateSubpaths whether individual subpaths should be separated by NaN coordinates
         *  @param addPointForClose whether the starting point of a closed subpath should be repeated at its end.
         *   Note that with <code>addPointForClose = false</code>, there is no distinction between open and closed subpaths.
         *  @param absoluteCoord specifies whether the coordinates should be with respect to image bounds, not Roi bounds. */
        public FloatPolygon getFloatPolygon(double flatness, bool separateSubpaths, bool addPointForClose, bool absoluteCoord)
        {
            return getFloatPolygon(shape, flatness, separateSubpaths, addPointForClose, absoluteCoord);
        }

        public FloatPolygon getFloatPolygon(Shape shape, double flatness, bool separateSubpaths, bool addPointForClose, bool absoluteCoord)
        {
            if (shape == null)
                return null;
            if (shape is Line2D line)
                return getFloatPolygon(line, absoluteCoord);
            return getFloatPolygon(shape.getPathIterator(flatness), separateSubpaths, addPointForClose, absoluteCoord);
            // if (shape == null) return null;
            // PathIterator pIter = getFlatteningPathIterator(shape, flatness);
            // FloatArray xp = new FloatArray();
            // FloatArray yp = new FloatArray();
            // float[] coords = new float[6];
            // int subPathStart = 0;
            // while (!pIter.isDone())
            // {
            //     int segType = pIter.currentSegment(coords);
            //     switch (segType)
            //     {
            //         case PathIterator.SEG_MOVETO:
            //             if (separateSubpaths && xp.size()>0 && !Float.isNaN(xp.get(xp.size()-1)))
            //             {
            //                 xp.add(Float.NaN);
            //                 yp.add(Float.NaN);
            //             }
            //             subPathStart = xp.size();
            //         case PathIterator.SEG_LINETO:
            //             xp.add(coords[0]);
            //             yp.add(coords[1]);
            //             break;
            //         case PathIterator.SEG_CLOSE:
            //             boolean isClosed = xp.getLast() == xp.get(subPathStart) && yp.getLast() == yp.get(subPathStart);
            //             if (addPointForClose && !isClosed)
            //             {
            //                 xp.add(xp.get(subPathStart));
            //                 yp.add(yp.get(subPathStart));
            //             }
            //             else if (isClosed)
            //             {
            //                 xp.removeLast(1);  //remove duplicate point if we should not add point to close the shape
            //                 yp.removeLast(1);
            //             }
            //             if (separateSubpaths && xp.size()>0 && !Float.isNaN(xp.get(xp.size()-1)))
            //             {
            //                 xp.add(Float.NaN);
            //                 yp.add(Float.NaN);
            //             }
            //             break;
            //         default:
            //             throw new RuntimeException("Invalid Segment Type: "+segType);
            //     }
            //     pIter.next();
            // }
            // float[] xpf = xp.toArray();
            // float[] ypf = yp.toArray();
            // if (absoluteCoord)
            // {
            //     Tools.addToArray(xpf, (float)getXBase());
            //     Tools.addToArray(ypf, (float)getYBase());
            // }
            // int n = xpf.length;
            // if (n>0 && Float.isNaN(xpf[n-1])) n--; //omit NaN at the end
            // return new FloatPolygon(xpf, ypf, n);
        }

        public override FloatPolygon getFloatConvexHull()
        {
            FloatPolygon fp = getFloatPolygon(FLATNESS, /*separateSubpaths=*/ false, /*addPointForClose=*/ false, /*absoluteCoord=*/ true);
            return fp == null ? null : fp.getConvexHull();
        }

        public override Polygon getPolygon()
        {
            FloatPolygon fp = getFloatPolygon();
            return new Polygon(toIntR(fp.xpoints), toIntR(fp.ypoints), fp.npoints);
        }

        /** Returns all vertex points of the shape as approximated by polygons,
         *  in image pixel coordinates */
        public override FloatPolygon getFloatPolygon()
        {
            return getFloatPolygon(FLATNESS, /*separateSubpaths=*/ false, /*addPointForClose=*/ false, /*absoluteCoord=*/ true);
        }

        /** Returns all vertex points of the shape as approximated by polygons,
         *  where options may include "close" to add points to close each subpath, and
         *  "separate" to insert NaN values between subpaths (= individual polygons) */
        public override FloatPolygon getFloatPolygon(String options)
        {
            options = options.ToLower();
            bool separateSubpaths = options.IndexOf("separate") >= 0;
            bool addPointForClose = options.IndexOf("close") >= 0;
            return getFloatPolygon(FLATNESS, separateSubpaths, addPointForClose, /*absoluteCoord=*/ true);
        }

        /** Retuns the number of vertices, of this shape as approximated by straight lines.
         *  Note that points might be counted twice where the shape gets closed. */
        public override int size()
        {
            return getPolygon().npoints;
        }

        private FloatPolygon getFloatPolygon(Polygon polygon, bool separateSubpaths, bool addPointForClose, bool absoluteCoord)
        {
            int extra = addPointForClose && polygon.npoints > 0 ? 1 : 0;
            int separator = separateSubpaths ? 1 : 0;
            int n = polygon.npoints + extra + separator;
            float[] xpoints = new float[n];
            float[] ypoints = new float[n];
            float xbase = absoluteCoord ? (float)getXBase() : 0f;
            float ybase = absoluteCoord ? (float)getYBase() : 0f;
            for (int i = 0; i < polygon.npoints; i++)
            {
                xpoints[i] = polygon.xpoints[i] + xbase;
                ypoints[i] = polygon.ypoints[i] + ybase;
            }
            int index = polygon.npoints;
            if (addPointForClose && polygon.npoints > 0)
            {
                xpoints[index] = polygon.xpoints[0] + xbase;
                ypoints[index] = polygon.ypoints[0] + ybase;
                index++;
            }
            if (separateSubpaths)
            {
                xpoints[index] = float.NaN;
                ypoints[index] = float.NaN;
            }
            return new FloatPolygon(xpoints, ypoints, n);
        }

        private FloatPolygon getFloatPolygon(RectangularShape rectangle, bool absoluteCoord)
        {
            float x0 = (float)rectangle.getX();
            float y0 = (float)rectangle.getY();
            float x1 = (float)(rectangle.getX() + rectangle.getWidth());
            float y1 = (float)(rectangle.getY() + rectangle.getHeight());
            if (absoluteCoord)
            {
                float xbase = (float)getXBase();
                float ybase = (float)getYBase();
                x0 += xbase;
                x1 += xbase;
                y0 += ybase;
                y1 += ybase;
            }
            return new FloatPolygon(
                new[] { x0, x1, x1, x0 },
                new[] { y0, y0, y1, y1 },
                4);
        }

        private FloatPolygon getFloatPolygon(Line2D line, bool absoluteCoord)
        {
            float x0 = (float)line.getX1();
            float y0 = (float)line.getY1();
            float x1 = (float)line.getX2();
            float y1 = (float)line.getY2();
            if (absoluteCoord)
            {
                float xbase = (float)getXBase();
                float ybase = (float)getYBase();
                x0 += xbase;
                x1 += xbase;
                y0 += ybase;
                y1 += ybase;
            }
            return new FloatPolygon(
                new[] { x0, x1 },
                new[] { y0, y1 },
                2);
        }

        private FloatPolygon getFloatPolygon(GeneralPath path, double flatness, bool separateSubpaths, bool addPointForClose, bool absoluteCoord)
        {
            return getFloatPolygon(getFlatteningPathIterator(path, flatness), separateSubpaths, addPointForClose, absoluteCoord);
        }

        private FloatPolygon getFloatPolygon(PathIterator pIter, bool separateSubpaths, bool addPointForClose, bool absoluteCoord)
        {
            List<float> xp = new List<float>();
            List<float> yp = new List<float>();
            float[] coords = new float[6];
            int subPathStart = 0;
            while (!pIter.isDone())
            {
                int segType = pIter.currentSegment(coords);
                switch (segType)
                {
                    case PathIterator.SEG_MOVETO:
                        if (separateSubpaths && xp.Count > 0 && !float.IsNaN(xp[xp.Count - 1]))
                        {
                            xp.Add(float.NaN);
                            yp.Add(float.NaN);
                        }
                        subPathStart = xp.Count;
                        xp.Add(coords[0]);
                        yp.Add(coords[1]);
                        break;
                    case PathIterator.SEG_LINETO:
                        xp.Add(coords[0]);
                        yp.Add(coords[1]);
                        break;
                    case PathIterator.SEG_CLOSE:
                        if (xp.Count > subPathStart)
                        {
                            bool isClosed = xp[xp.Count - 1] == xp[subPathStart] && yp[yp.Count - 1] == yp[subPathStart];
                            if (addPointForClose && !isClosed)
                            {
                                xp.Add(xp[subPathStart]);
                                yp.Add(yp[subPathStart]);
                            }
                            else if (isClosed)
                            {
                                xp.RemoveAt(xp.Count - 1);
                                yp.RemoveAt(yp.Count - 1);
                            }
                        }
                        if (separateSubpaths && xp.Count > 0 && !float.IsNaN(xp[xp.Count - 1]))
                        {
                            xp.Add(float.NaN);
                            yp.Add(float.NaN);
                        }
                        break;
                    case PathIterator.SEG_QUADTO:
                        if (xp.Count > subPathStart)
                        {
                            float x0 = xp[xp.Count - 1];
                            float y0 = yp[yp.Count - 1];
                            const int steps = 16;
                            for (int s = 1; s <= steps; s++)
                            {
                                float t = s / (float)steps;
                                float u = 1f - t;
                                xp.Add(u * u * x0 + 2f * u * t * coords[0] + t * t * coords[2]);
                                yp.Add(u * u * y0 + 2f * u * t * coords[1] + t * t * coords[3]);
                            }
                        }
                        break;
                    case PathIterator.SEG_CUBICTO:
                        if (xp.Count > subPathStart)
                        {
                            float x0 = xp[xp.Count - 1];
                            float y0 = yp[yp.Count - 1];
                            const int steps = 16;
                            for (int s = 1; s <= steps; s++)
                            {
                                float t = s / (float)steps;
                                float u = 1f - t;
                                float u2 = u * u, t2 = t * t;
                                xp.Add(u2 * u * x0 + 3f * u2 * t * coords[0] + 3f * u * t2 * coords[2] + t2 * t * coords[4]);
                                yp.Add(u2 * u * y0 + 3f * u2 * t * coords[1] + 3f * u * t2 * coords[3] + t2 * t * coords[5]);
                            }
                        }
                        break;
                    default:
                        throw new ArgumentException("Invalid Segment Type: " + segType);
                }
                pIter.next();
            }
            float[] xpf = xp.ToArray();
            float[] ypf = yp.ToArray();
            if (absoluteCoord)
            {
                float xbase = (float)getXBase();
                float ybase = (float)getYBase();
                for (int i = 0; i < xpf.Length; i++)
                {
                    if (!float.IsNaN(xpf[i]))
                        xpf[i] += xbase;
                    if (!float.IsNaN(ypf[i]))
                        ypf[i] += ybase;
                }
            }
            int n = xpf.Length;
            if (n > 0 && float.IsNaN(xpf[n - 1])) n--;
            return new FloatPolygon(xpf, ypf, n);
        }

        private static PathIterator getFlatteningPathIterator(GeneralPath path, double flatness)
        {
            return new FlatteningPathIterator(path.getPathIterator(), flatness);
        }

        bool allInteger(float[] a)
        {
            for (int i = 0; i<a.Length; i++)
                if (a[i] != (int)a[i]) return false;
            return true;
        }
    }
}
