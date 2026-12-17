using System.Drawing;

namespace ImageK.Java
{
    /**
     * Minimal {@code Area} implementation used by ShapeRoi boolean operations.
     * This migration slice supports rectangular boolean operations and preserves
     * linear closed paths emitted by those operations.
     */
    public class Area : Shape
    {
        private const double Epsilon = 1e-6;

        private readonly List<List<PointF>> figures = new();
        private readonly List<Rectangle2D.Double> holes = new();
        private Rectangle2D.Double rectangle;
        private Rectangle2D.Double outerRectangle;

        public Area(Shape shape)
        {
            if (shape is Area area)
            {
                copyFrom(area);
                return;
            }
            if (shape is Rectangle2D.Double rect)
            {
                setToRectangle(rect);
                return;
            }

            loadLinearPath(shape);
        }

        private Area(Rectangle2D.Double rectangle)
        {
            setToRectangle(rectangle);
        }

        public void add(Area rhs)
        {
            if (isEmpty())
            {
                copyFrom(rhs);
                return;
            }
            if (rhs.isEmpty())
                return;

            Rectangle2D.Double b = rhs.rectangle;
            if (b == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Add);
                return;
            }
            if (outerRectangle != null)
            {
                if (tryFillHole(b))
                    return;
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Add);
                return;
            }

            Rectangle2D.Double a = rectangle;
            if (a == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Add);
                return;
            }
            if (tryMergeRectanglesForUnion(a, b, out Rectangle2D.Double merged))
            {
                setToRectangle(merged);
                return;
            }
            if (!tryIntersection(a, b, out _))
            {
                setToFigures(rectangleFigure(a), rectangleFigure(b));
                return;
            }
            if (contains(a, b))
            {
                setToRectangle(a);
                return;
            }
            if (contains(b, a))
            {
                setToRectangle(b);
                return;
            }
            if (isBottomRightOverlap(a, b))
            {
                setToFigures(unionBottomRight(a, b));
                return;
            }
            if (isBottomRightOverlap(b, a))
            {
                setToFigures(unionBottomRight(b, a));
                return;
            }
            if (isTopRightOverlap(a, b))
            {
                setToFigures(unionTopRight(a, b));
                return;
            }
            if (isTopRightOverlap(b, a))
            {
                setToFigures(unionTopRight(b, a));
                return;
            }

            applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Add);
        }

        public void intersect(Area rhs)
        {
            if (isEmpty() || rhs.isEmpty())
            {
                setToEmpty();
                return;
            }

            Rectangle2D.Double b = rhs.rectangle;
            if (b == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Intersect);
                return;
            }
            if (outerRectangle != null)
            {
                if (!tryIntersection(outerRectangle, b, out Rectangle2D.Double clipped))
                {
                    setToEmpty();
                    return;
                }

                List<Rectangle2D.Double> clippedHoles = new();
                foreach (Rectangle2D.Double hole in holes)
                {
                    if (tryIntersection(hole, clipped, out Rectangle2D.Double clippedHole))
                        clippedHoles.Add(clippedHole);
                }

                if (clippedHoles.Count == 0)
                {
                    setToRectangle(clipped);
                    return;
                }

                foreach (Rectangle2D.Double clippedHole in clippedHoles)
                {
                    if (contains(clippedHole, clipped))
                    {
                        setToEmpty();
                        return;
                    }
                }

                if (allStrictlyInside(clipped, clippedHoles))
                {
                    setToRectangleWithHoles(clipped, clippedHoles);
                    return;
                }

                if (clippedHoles.Count == 1 &&
                    trySubtractTouchingRectangle(clipped, clippedHoles[0], out List<PointF> figure))
                {
                    setToFigures(figure);
                    return;
                }

                if (clippedHoles.Count == 1 &&
                    trySubtractSpanningRectangle(clipped, clippedHoles[0], out List<PointF>[] splitFigures))
                {
                    setToFigures(splitFigures);
                    return;
                }

                if (trySubtractSpanningRectangles(clipped, clippedHoles, out List<PointF>[] multiSplitFigures))
                {
                    setToFigures(multiSplitFigures);
                    return;
                }

                if (trySubtractMixedRectangleHoles(clipped, clippedHoles, out List<PointF>[] mixedFigures))
                {
                    setToFigures(mixedFigures);
                    return;
                }

                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Intersect);
                return;
            }

            Rectangle2D.Double a = rectangle;
            if (a == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Intersect);
                return;
            }
            if (!tryIntersection(a, b, out Rectangle2D.Double intersection))
                setToEmpty();
            else
                setToRectangle(intersection);
        }

        public void exclusiveOr(Area rhs)
        {
            if (isEmpty())
            {
                copyFrom(rhs);
                return;
            }
            if (rhs.isEmpty())
                return;

            Rectangle2D.Double b = rhs.rectangle;
            if (b == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
                return;
            }
            if (outerRectangle != null)
            {
                if (sameRectangle(outerRectangle, b))
                {
                    if (holes.Count == 1)
                    {
                        setToRectangle(holes[0]);
                        return;
                    }
                    applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
                    return;
                }
                if (!tryIntersection(outerRectangle, b, out _))
                {
                    applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
                    return;
                }
                if (!contains(outerRectangle, b))
                {
                    if (tryExclusiveOrCrossingOuterRectangle(b, out List<PointF>[] crossingFigures))
                    {
                        setToFigures(crossingFigures);
                        return;
                    }
                    applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
                    return;
                }
                if (tryFillHole(b))
                    return;
                if (tryExclusiveOrHorizontallyThroughHoles(b, out List<PointF>[] horizontalHoleFigures))
                {
                    setToFigures(horizontalHoleFigures);
                    return;
                }
                if (tryExclusiveOrContainingTwoHolesAsIslands(b, out List<PointF>[] islandHoleFigures))
                {
                    setToFigures(islandHoleFigures);
                    return;
                }
                if (tryExclusiveOrContainingOneHoleAndBandOfOther(b, out List<PointF>[] oneHoleBandFigures))
                {
                    setToFigures(oneHoleBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingUpperHalvesOfTwoHoles(b, out List<PointF>[] upperHalfHoleFigures))
                {
                    setToFigures(upperHalfHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBand(b, out List<PointF>[] leftHoleUpperRightBandFigures))
                {
                    setToFigures(leftHoleUpperRightBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBand(b, out List<PointF>[] rightHoleUpperLeftBandFigures))
                {
                    setToFigures(rightHoleUpperLeftBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingCenterUpperBandOfTwoHoles(b, out List<PointF>[] centerUpperBandHoleFigures))
                {
                    setToFigures(centerUpperBandHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingCenterLowerBandOfTwoHoles(b, out List<PointF>[] centerLowerBandHoleFigures))
                {
                    setToFigures(centerLowerBandHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBand(b, out List<PointF>[] leftHoleLowerRightBandFigures))
                {
                    setToFigures(leftHoleLowerRightBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBand(b, out List<PointF>[] rightHoleLowerLeftBandFigures))
                {
                    setToFigures(rightHoleLowerLeftBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingStaggeredLeftLowerBandAndRightUpperBand(b, out List<PointF>[] staggeredHoleFigures))
                {
                    setToFigures(staggeredHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingStaggeredRightUpperBandAndLeftLowerBand(b, out List<PointF>[] mirroredStaggeredHoleFigures))
                {
                    setToFigures(mirroredStaggeredHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingOffsetDifferentHeightLeftLowerBandAndRightUpperBand(b, out List<PointF>[] offsetDifferentHeightHoleFigures))
                {
                    setToFigures(offsetDifferentHeightHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingMirroredOffsetDifferentHeightRightLowerBandAndLeftUpperBand(b, out List<PointF>[] mirroredOffsetDifferentHeightHoleFigures))
                {
                    setToFigures(mirroredOffsetDifferentHeightHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingPartialOverlapDifferentHeightUpperBandThroughBothHoles(b, out List<PointF>[] partialOverlapDifferentHeightUpperBandFigures))
                {
                    setToFigures(partialOverlapDifferentHeightUpperBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingPartialOverlapDifferentHeightLowerBandThroughBothHoles(b, out List<PointF>[] partialOverlapDifferentHeightLowerBandFigures))
                {
                    setToFigures(partialOverlapDifferentHeightLowerBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightUpperBandThroughBothHoles(b, out List<PointF>[] mirroredPartialOverlapDifferentHeightUpperBandFigures))
                {
                    setToFigures(mirroredPartialOverlapDifferentHeightUpperBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightLowerBandThroughBothHoles(b, out List<PointF>[] mirroredPartialOverlapDifferentHeightLowerBandFigures))
                {
                    setToFigures(mirroredPartialOverlapDifferentHeightLowerBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingPartialOverlapDifferentHeightLeftHoleAndMiddleBand(b, out List<PointF>[] partialOverlapDifferentHeightHoleFigures))
                {
                    setToFigures(partialOverlapDifferentHeightHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingPartialOverlapDifferentHeightLeftHoleAndRightHoleLeftBand(b, out List<PointF>[] partialOverlapDifferentHeightRightBandFigures))
                {
                    setToFigures(partialOverlapDifferentHeightRightBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingPartialOverlapDifferentHeightUpperBandAndRightHoleLeftBand(b, out List<PointF>[] partialOverlapDifferentHeightUpperRightBandFigures))
                {
                    setToFigures(partialOverlapDifferentHeightUpperRightBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingPartialOverlapDifferentHeightLowerBandAndRightHoleLeftBand(b, out List<PointF>[] partialOverlapDifferentHeightLowerRightBandFigures))
                {
                    setToFigures(partialOverlapDifferentHeightLowerRightBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightLeftHoleRightBandAndRightHole(b, out List<PointF>[] mirroredPartialOverlapDifferentHeightLeftBandFigures))
                {
                    setToFigures(mirroredPartialOverlapDifferentHeightLeftBandFigures);
                    return;
                }
                if (tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightRightHoleAndMiddleBand(b, out List<PointF>[] mirroredPartialOverlapDifferentHeightHoleFigures))
                {
                    setToFigures(mirroredPartialOverlapDifferentHeightHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingLowerHalvesOfTwoHoles(b, out List<PointF>[] lowerHalfHoleFigures))
                {
                    setToFigures(lowerHalfHoleFigures);
                    return;
                }
                if (tryExclusiveOrCrossingCenterBandOfTwoHoles(b, out List<PointF>[] centerBandHoleFigures))
                {
                    setToFigures(centerBandHoleFigures);
                    return;
                }
                if (tryExclusiveOrVerticallyThroughHoles(b, out List<PointF>[] verticalHoleFigures))
                {
                    setToFigures(verticalHoleFigures);
                    return;
                }
                if (tryExclusiveOrThroughHole(b, out List<PointF>[] throughHoleFigures))
                {
                    setToFigures(throughHoleFigures);
                    return;
                }
                if (tryExclusiveOrPartiallyCrossingHole(b, out List<PointF>[] partialHoleFigures))
                {
                    setToFigures(partialHoleFigures);
                    return;
                }
                if (intersectsAnyHole(b))
                {
                    applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
                    return;
                }

                addHole(b);
                return;
            }

            Rectangle2D.Double a = rectangle;
            if (a == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
                return;
            }
            if (contains(a, b) && contains(b, a))
            {
                setToEmpty();
                return;
            }
            if (tryMergeTouchingRectangles(a, b, out Rectangle2D.Double merged))
            {
                setToRectangle(merged);
                return;
            }
            if (!tryIntersection(a, b, out _))
            {
                setToFigures(rectangleFigure(a), rectangleFigure(b));
                return;
            }
            if (contains(a, b))
            {
                setToFigures(holeFigure(b), rectangleFigure(a));
                return;
            }
            if (contains(b, a))
            {
                setToFigures(holeFigure(a), rectangleFigure(b));
                return;
            }
            if (isBottomRightOverlap(a, b))
            {
                setToFigures(xorBottomRight(a, b));
                return;
            }
            if (isBottomRightOverlap(b, a))
            {
                setToFigures(xorBottomRight(b, a));
                return;
            }
            if (isTopRightOverlap(a, b))
            {
                setToFigures(xorTopRight(a, b));
                return;
            }
            if (isTopRightOverlap(b, a))
            {
                setToFigures(xorTopRight(b, a));
                return;
            }

            applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.ExclusiveOr);
        }

        public void subtract(Area rhs)
        {
            if (isEmpty() || rhs.isEmpty())
                return;

            Rectangle2D.Double b = rhs.rectangle;
            if (b == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Subtract);
                return;
            }
            if (outerRectangle != null)
            {
                if (!tryIntersection(outerRectangle, b, out _))
                    return;
                if (!contains(outerRectangle, b))
                {
                    applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Subtract);
                    return;
                }
                addHole(b);
                return;
            }

            Rectangle2D.Double a = rectangle;
            if (a == null)
            {
                applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Subtract);
                return;
            }
            if (!tryIntersection(a, b, out _))
                return;
            if (contains(b, a))
            {
                setToEmpty();
                return;
            }
            if (contains(a, b))
            {
                setToFigures(holeFigure(b), rectangleFigure(a));
                return;
            }
            if (isBottomRightOverlap(a, b))
            {
                setToFigures(subtractBottomRight(a, b));
                return;
            }
            if (isBottomRightOverlap(b, a))
            {
                setToFigures(subtractTopLeft(a, b));
                return;
            }
            if (isTopRightOverlap(a, b))
            {
                setToFigures(subtractTopRight(a, b));
                return;
            }
            if (isTopRightOverlap(b, a))
            {
                setToFigures(subtractBottomLeft(a, b));
                return;
            }

            applyGeneralBoolean(rhs, ShapeGeometryHelper.BooleanOp.Subtract);
        }

        public Area createTranslated(double dx, double dy)
        {
            Area translated = new Area((Rectangle2D.Double)null);
            foreach (List<PointF> figure in figures)
            {
                List<PointF> translatedFigure = new List<PointF>(figure.Count);
                foreach (PointF point in figure)
                    translatedFigure.Add(new PointF((float)(point.X + dx), (float)(point.Y + dy)));
                translated.figures.Add(translatedFigure);
            }
            translated.rectangle = rectangle == null
                ? null
                : new Rectangle2D.Double(rectangle.getX() + dx, rectangle.getY() + dy, rectangle.getWidth(), rectangle.getHeight());
            return translated;
        }

        public GeneralPath toGeneralPath()
        {
            GeneralPath path = new GeneralPath(GeneralPath.WIND_EVEN_ODD);
            if (outerRectangle != null)
            {
                foreach (Rectangle2D.Double hole in holes)
                    addFigure(path, holeFigure(hole));
                addFigure(path, rectangleFigure(outerRectangle));
                return path;
            }
            foreach (List<PointF> figure in figures)
                addFigure(path, figure);
            return path;
        }

        public Rectangle getBounds()
        {
            RectangleF bounds = getBounds2D();
            if (bounds == RectangleF.Empty)
                return Rectangle.Empty;
            int x1 = (int)Math.Floor(bounds.X);
            int y1 = (int)Math.Floor(bounds.Y);
            int x2 = (int)Math.Ceiling(bounds.X + bounds.Width);
            int y2 = (int)Math.Ceiling(bounds.Y + bounds.Height);
            return new Rectangle(x1, y1, x2 - x1, y2 - y1);
        }

        public RectangleF getBounds2D()
        {
            bool anyPoint = false;
            float minX = 0f;
            float minY = 0f;
            float maxX = 0f;
            float maxY = 0f;
            foreach (List<PointF> figure in figures)
            {
                foreach (PointF point in figure)
                {
                    if (!anyPoint)
                    {
                        minX = maxX = point.X;
                        minY = maxY = point.Y;
                        anyPoint = true;
                    }
                    else
                    {
                        minX = Math.Min(minX, point.X);
                        minY = Math.Min(minY, point.Y);
                        maxX = Math.Max(maxX, point.X);
                        maxY = Math.Max(maxY, point.Y);
                    }
                }
            }
            return anyPoint ? new RectangleF(minX, minY, maxX - minX, maxY - minY) : RectangleF.Empty;
        }

        public bool contains(double x, double y)
        {
            if (outerRectangle != null)
            {
                if (!outerRectangle.contains(x, y))
                    return false;
                foreach (Rectangle2D.Double hole in holes)
                {
                    if (hole.contains(x, y))
                        return false;
                }
                return true;
            }
            if (rectangle != null)
                return rectangle.contains(x, y);

            bool inside = false;
            foreach (List<PointF> figure in figures)
            {
                if (containsPoint(figure, (float)x, (float)y))
                    inside = !inside;
            }
            return inside;
        }

        public bool contains(PointF p)
        {
            return contains(p.X, p.Y);
        }

        public bool intersects(double x, double y, double w, double h)
        {
            if (isEmpty())
                return false;
            return getBounds().IntersectsWith(new Rectangle((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Ceiling(w), (int)Math.Ceiling(h)));
        }

        public bool intersects(Rectangle2D r)
        {
            return intersects(r.getX(), r.getY(), r.getWidth(), r.getHeight());
        }

        public bool contains(double x, double y, double w, double h)
        {
            if (w <= 0.0 || h <= 0.0)
                return false;
            return contains(x, y) && contains(x + w, y) && contains(x, y + h) && contains(x + w, y + h);
        }

        public PathIterator getPathIterator()
        {
            return toGeneralPath().getPathIterator();
        }

        public PathIterator getPathIterator(double flatness)
        {
            return getPathIterator();
        }

        private void copyFrom(Area source)
        {
            figures.Clear();
            foreach (List<PointF> figure in source.figures)
                figures.Add(new List<PointF>(figure));
            holes.Clear();
            foreach (Rectangle2D.Double hole in source.holes)
                holes.Add(cloneRectangle(hole));
            rectangle = source.rectangle == null
                ? null
                : cloneRectangle(source.rectangle);
            outerRectangle = source.outerRectangle == null ? null : cloneRectangle(source.outerRectangle);
        }

        private void loadLinearPath(Shape shape)
        {
            loadPath(shape, flattenCurves: false);
        }

        private void loadPath(Shape shape, bool flattenCurves)
        {
            figures.Clear();
            PathIterator iterator = flattenCurves
                ? new FlatteningPathIterator(shape.getPathIterator(), 0.25)
                : shape.getPathIterator();
            float[] coords = new float[6];
            List<PointF> current = null;
            while (!iterator.isDone())
            {
                int segmentType = iterator.currentSegment(coords);
                switch (segmentType)
                {
                    case PathIterator.SEG_MOVETO:
                        if (current != null && current.Count > 0)
                            figures.Add(current);
                        current = new List<PointF> { new PointF(coords[0], coords[1]) };
                        break;
                    case PathIterator.SEG_LINETO:
                        if (current == null)
                            current = new List<PointF>();
                        current.Add(new PointF(coords[0], coords[1]));
                        break;
                    case PathIterator.SEG_CLOSE:
                        if (current != null && current.Count > 0)
                            figures.Add(current);
                        current = null;
                        break;
                    case PathIterator.SEG_QUADTO:
                    case PathIterator.SEG_CUBICTO:
                        if (!flattenCurves)
                        {
                            loadPath(shape, flattenCurves: true);
                            return;
                        }
                        throw new ArgumentException($"Unexpected curved segment type {segmentType} after flattening.");
                    default:
                        throw new ArgumentException($"Unsupported path segment type {segmentType}.");
                }
                iterator.next();
            }
            if (current != null && current.Count > 0)
                figures.Add(current);
            rectangle = figures.Count == 1 ? detectRectangle(figures[0]) : null;
            detectRectangleWithHoles();
        }

        private void setToEmpty()
        {
            figures.Clear();
            holes.Clear();
            rectangle = null;
            outerRectangle = null;
        }

        private void setToRectangle(Rectangle2D.Double rect)
        {
            figures.Clear();
            holes.Clear();
            outerRectangle = null;
            if (rect == null || rect.isEmpty())
            {
                rectangle = null;
                return;
            }
            rectangle = cloneRectangle(rect);
            figures.Add(rectangleFigure(rectangle));
        }

        private void setToFigures(params List<PointF>[] sourceFigures)
        {
            figures.Clear();
            holes.Clear();
            outerRectangle = null;
            foreach (List<PointF> figure in sourceFigures)
            {
                if (figure.Count > 0)
                    figures.Add(new List<PointF>(figure));
            }
            rectangle = figures.Count == 1 ? detectRectangle(figures[0]) : null;
            detectRectangleWithHoles();
        }

        private bool isEmpty()
        {
            return figures.Count == 0;
        }

        private void applyGeneralBoolean(Area rhs, ShapeGeometryHelper.BooleanOp op)
        {
            List<List<PointF>> loopsA = extractPolygonLoops();
            List<List<PointF>> loopsB = rhs.extractPolygonLoops();
            List<List<PointF>> result = ShapeGeometryHelper.ComputeBooleanPolygons(loopsA, loopsB, op);
            if (result.Count == 0)
            {
                setToEmpty();
                return;
            }
            setToFigures(result.ToArray());
        }

        private List<List<PointF>> extractPolygonLoops()
        {
            if (outerRectangle != null)
            {
                List<List<PointF>> loops = new(1 + holes.Count) { rectangleFigure(outerRectangle) };
                foreach (Rectangle2D.Double hole in holes)
                    loops.Add(holeFigure(hole));
                return loops;
            }
            if (rectangle != null)
                return new List<List<PointF>> { rectangleFigure(rectangle) };
            List<List<PointF>> copy = new(figures.Count);
            foreach (List<PointF> fig in figures)
            {
                if (fig.Count >= 3)
                    copy.Add(new List<PointF>(fig));
            }
            return copy;
        }

        private void addHole(Rectangle2D.Double hole)
        {
            holes.Add(cloneRectangle(hole));
            rebuildHoleFigures();
        }

        private bool tryFillHole(Rectangle2D.Double rect)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                if (!sameRectangle(holes[i], rect))
                    continue;

                holes.RemoveAt(i);
                if (holes.Count == 0)
                    setToRectangle(outerRectangle);
                else
                    rebuildHoleFigures();
                return true;
            }
            return false;
        }

        private bool intersectsAnyHole(Rectangle2D.Double rect)
        {
            foreach (Rectangle2D.Double hole in holes)
            {
                if (tryIntersection(hole, rect, out _))
                    return true;
            }
            return false;
        }

        private void setToRectangleWithHoles(Rectangle2D.Double outer, IReadOnlyList<Rectangle2D.Double> sourceHoles)
        {
            if (sourceHoles.Count == 0)
            {
                setToRectangle(outer);
                return;
            }

            figures.Clear();
            holes.Clear();
            rectangle = null;
            outerRectangle = cloneRectangle(outer);
            foreach (Rectangle2D.Double hole in sourceHoles)
                holes.Add(cloneRectangle(hole));
            rebuildHoleFigures();
        }

        private static bool allStrictlyInside(Rectangle2D.Double outer, List<Rectangle2D.Double> innerRectangles)
        {
            foreach (Rectangle2D.Double inner in innerRectangles)
            {
                if (!isStrictlyInside(outer, inner))
                    return false;
            }
            return true;
        }

        private static bool isStrictlyInside(Rectangle2D.Double outer, Rectangle2D.Double inner)
        {
            return x1Of(outer) < x1Of(inner) &&
                   y1Of(outer) < y1Of(inner) &&
                   x2Of(inner) < x2Of(outer) &&
                   y2Of(inner) < y2Of(outer);
        }

        private static bool trySubtractTouchingRectangle(
            Rectangle2D.Double rect,
            Rectangle2D.Double cut,
            out List<PointF> figure)
        {
            bool touchesLeft = near(x1Of(cut), x1Of(rect));
            bool touchesTop = near(y1Of(cut), y1Of(rect));
            bool touchesRight = near(x2Of(cut), x2Of(rect));
            bool touchesBottom = near(y2Of(cut), y2Of(rect));

            if (touchesRight && touchesBottom)
            {
                figure = subtractBottomRight(rect, cut);
                return true;
            }
            if (touchesRight && touchesTop)
            {
                figure = subtractTopRight(rect, cut);
                return true;
            }
            if (touchesLeft && touchesTop)
            {
                figure = subtractTopLeft(rect, cut);
                return true;
            }
            if (touchesLeft && touchesBottom)
            {
                figure = subtractBottomLeft(rect, cut);
                return true;
            }

            figure = null;
            return false;
        }

        private static bool trySubtractSpanningRectangle(
            Rectangle2D.Double rect,
            Rectangle2D.Double cut,
            out List<PointF>[] splitFigures)
        {
            bool touchesLeft = near(x1Of(cut), x1Of(rect));
            bool touchesTop = near(y1Of(cut), y1Of(rect));
            bool touchesRight = near(x2Of(cut), x2Of(rect));
            bool touchesBottom = near(y2Of(cut), y2Of(rect));

            if (touchesTop && touchesBottom && x1Of(rect) < x1Of(cut) && x2Of(cut) < x2Of(rect))
            {
                splitFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(
                        x1Of(rect),
                        y1Of(rect),
                        x1Of(cut) - x1Of(rect),
                        y2Of(rect) - y1Of(rect))),
                    rectangleFigure(new Rectangle2D.Double(
                        x2Of(cut),
                        y1Of(rect),
                        x2Of(rect) - x2Of(cut),
                        y2Of(rect) - y1Of(rect)))
                };
                return true;
            }

            if (touchesLeft && touchesRight && y1Of(rect) < y1Of(cut) && y2Of(cut) < y2Of(rect))
            {
                splitFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(
                        x1Of(rect),
                        y1Of(rect),
                        x2Of(rect) - x1Of(rect),
                        y1Of(cut) - y1Of(rect))),
                    rectangleFigure(new Rectangle2D.Double(
                        x1Of(rect),
                        y2Of(cut),
                        x2Of(rect) - x1Of(rect),
                        y2Of(rect) - y2Of(cut)))
                };
                return true;
            }

            splitFigures = null;
            return false;
        }

        private static bool trySubtractSpanningRectangles(
            Rectangle2D.Double rect,
            List<Rectangle2D.Double> cuts,
            out List<PointF>[] splitFigures)
        {
            if (cuts.Count < 2)
            {
                splitFigures = null;
                return false;
            }

            if (allSpanVertically(rect, cuts))
            {
                List<Rectangle2D.Double> sortedCuts = sortedByLeft(cuts);
                return tryBuildColumnFigures(rect, sortedCuts, out splitFigures);
            }

            if (allSpanHorizontally(rect, cuts))
            {
                List<Rectangle2D.Double> sortedCuts = sortedByTop(cuts);
                return tryBuildRowFigures(rect, sortedCuts, out splitFigures);
            }

            splitFigures = null;
            return false;
        }

        private static bool allSpanVertically(Rectangle2D.Double rect, List<Rectangle2D.Double> cuts)
        {
            foreach (Rectangle2D.Double cut in cuts)
            {
                if (!near(y1Of(cut), y1Of(rect)) || !near(y2Of(cut), y2Of(rect)))
                    return false;
                if (!(x1Of(rect) < x1Of(cut) && x2Of(cut) < x2Of(rect)))
                    return false;
            }
            return true;
        }

        private static bool allSpanHorizontally(Rectangle2D.Double rect, List<Rectangle2D.Double> cuts)
        {
            foreach (Rectangle2D.Double cut in cuts)
            {
                if (!near(x1Of(cut), x1Of(rect)) || !near(x2Of(cut), x2Of(rect)))
                    return false;
                if (!(y1Of(rect) < y1Of(cut) && y2Of(cut) < y2Of(rect)))
                    return false;
            }
            return true;
        }

        private static List<Rectangle2D.Double> sortedByLeft(List<Rectangle2D.Double> rects)
        {
            List<Rectangle2D.Double> result = new List<Rectangle2D.Double>(rects);
            result.Sort((a, b) => x1Of(a).CompareTo(x1Of(b)));
            return result;
        }

        private static List<Rectangle2D.Double> sortedByTop(List<Rectangle2D.Double> rects)
        {
            List<Rectangle2D.Double> result = new List<Rectangle2D.Double>(rects);
            result.Sort((a, b) => y1Of(a).CompareTo(y1Of(b)));
            return result;
        }

        private static bool tryBuildColumnFigures(
            Rectangle2D.Double rect,
            List<Rectangle2D.Double> cuts,
            out List<PointF>[] splitFigures)
        {
            List<List<PointF>> figures = new List<List<PointF>>();
            double startX = x1Of(rect);
            foreach (Rectangle2D.Double cut in cuts)
            {
                if (x1Of(cut) <= startX)
                {
                    splitFigures = null;
                    return false;
                }
                figures.Add(rectangleFigure(new Rectangle2D.Double(
                    startX,
                    y1Of(rect),
                    x1Of(cut) - startX,
                    y2Of(rect) - y1Of(rect))));
                startX = x2Of(cut);
            }

            if (x2Of(rect) <= startX)
            {
                splitFigures = null;
                return false;
            }
            figures.Add(rectangleFigure(new Rectangle2D.Double(
                startX,
                y1Of(rect),
                x2Of(rect) - startX,
                y2Of(rect) - y1Of(rect))));
            splitFigures = figures.ToArray();
            return true;
        }

        private static bool tryBuildRowFigures(
            Rectangle2D.Double rect,
            List<Rectangle2D.Double> cuts,
            out List<PointF>[] splitFigures)
        {
            List<List<PointF>> figures = new List<List<PointF>>();
            double startY = y1Of(rect);
            foreach (Rectangle2D.Double cut in cuts)
            {
                if (y1Of(cut) <= startY)
                {
                    splitFigures = null;
                    return false;
                }
                figures.Add(rectangleFigure(new Rectangle2D.Double(
                    x1Of(rect),
                    startY,
                    x2Of(rect) - x1Of(rect),
                    y1Of(cut) - startY)));
                startY = y2Of(cut);
            }

            if (y2Of(rect) <= startY)
            {
                splitFigures = null;
                return false;
            }
            figures.Add(rectangleFigure(new Rectangle2D.Double(
                x1Of(rect),
                startY,
                x2Of(rect) - x1Of(rect),
                y2Of(rect) - startY)));
            splitFigures = figures.ToArray();
            return true;
        }

        private static bool trySubtractMixedRectangleHoles(
            Rectangle2D.Double rect,
            List<Rectangle2D.Double> cuts,
            out List<PointF>[] splitFigures)
        {
            List<Rectangle2D.Double> innerHoles = new List<Rectangle2D.Double>();
            List<Rectangle2D.Double> spanningCuts = new List<Rectangle2D.Double>();
            foreach (Rectangle2D.Double cut in cuts)
            {
                if (isStrictlyInside(rect, cut))
                    innerHoles.Add(cut);
                else
                    spanningCuts.Add(cut);
            }

            if (innerHoles.Count == 0 || spanningCuts.Count == 0)
            {
                splitFigures = null;
                return false;
            }

            List<PointF>[] solidFigures;
            if (allSpanVertically(rect, spanningCuts))
            {
                List<Rectangle2D.Double> sortedCuts = sortedByLeft(spanningCuts);
                if (!tryBuildColumnFigures(rect, sortedCuts, out solidFigures))
                {
                    splitFigures = null;
                    return false;
                }
            }
            else if (allSpanHorizontally(rect, spanningCuts))
            {
                List<Rectangle2D.Double> sortedCuts = sortedByTop(spanningCuts);
                if (!tryBuildRowFigures(rect, sortedCuts, out solidFigures))
                {
                    splitFigures = null;
                    return false;
                }
            }
            else
            {
                splitFigures = null;
                return false;
            }

            List<List<PointF>> figures = new List<List<PointF>>();
            foreach (Rectangle2D.Double hole in innerHoles)
                figures.Add(holeFigure(hole));
            figures.AddRange(solidFigures);
            splitFigures = figures.ToArray();
            return true;
        }

        private bool tryExclusiveOrCrossingOuterRectangle(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null)
                return false;
            if (tryExclusiveOrLeftCrossingOuterRectangleAndEdgesOfTwoHoles(rect, out resultFigures))
                return true;
            if (tryExclusiveOrRightCrossingOuterRectangleAndEdgesOfTwoHoles(rect, out resultFigures))
                return true;
            if (tryExclusiveOrTopCrossingOuterRectangleAndEdgesOfTwoHoles(rect, out resultFigures))
                return true;
            if (tryExclusiveOrBottomCrossingOuterRectangleAndEdgesOfTwoHoles(rect, out resultFigures))
                return true;
            if (tryExclusiveOrCrossingOuterRectangleAndHole(rect, out resultFigures))
                return true;
            if (intersectsAnyHole(rect))
                return false;

            if (!tryExclusiveOrLeftCrossingOuterRectangle(rect, out List<PointF> outsideFigure, out List<PointF> cutOuterFigure))
            {
                if (!tryExclusiveOrRightCrossingOuterRectangle(rect, out outsideFigure, out cutOuterFigure))
                {
                    if (!tryExclusiveOrTopCrossingOuterRectangle(rect, out outsideFigure, out cutOuterFigure))
                    {
                        if (!tryExclusiveOrBottomCrossingOuterRectangle(rect, out outsideFigure, out cutOuterFigure))
                            return false;

                        resultFigures = buildCrossingOuterFigures(outsideFigure, cutOuterFigure, false);
                        return true;
                    }
                }
            }

            resultFigures = buildCrossingOuterFigures(outsideFigure, cutOuterFigure, true);
            return true;
        }

        private bool tryExclusiveOrCrossingOuterRectangleAndHole(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count == 0)
                return false;

            Rectangle2D.Double outer = outerRectangle;
            int crossingHoleIndex = -1;
            Rectangle2D.Double overlap = null;
            for (int i = 0; i < holes.Count; i++)
            {
                if (!tryIntersection(holes[i], rect, out Rectangle2D.Double candidateOverlap))
                    continue;
                if (crossingHoleIndex >= 0)
                    return false;

                crossingHoleIndex = i;
                overlap = candidateOverlap;
            }
            if (crossingHoleIndex < 0)
                return false;

            Rectangle2D.Double hole = holes[crossingHoleIndex];
            double ox1 = x1Of(outer);
            double oy1 = y1Of(outer);
            double ox2 = x2Of(outer);
            double oy2 = y2Of(outer);
            double hx1 = x1Of(hole);
            double hy1 = y1Of(hole);
            double hx2 = x2Of(hole);
            double hy2 = y2Of(hole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (rx1 < ox1 && ox1 < rx2 && rx2 < ox2 &&
                oy1 < ry1 && ry2 < oy2 &&
                rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, ox1 - rx1, ry2 - ry1)),
                        rectangleFigure(overlap)
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, ry1),
                        (rx2, ry1),
                        (rx2, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, ry2),
                        (ox1, ry2),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (rx1 < ox1 && ox1 < rx2 && rx2 < ox2 &&
                oy1 < ry1 && ry2 < oy2 &&
                rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap)
                    },
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, ox1 - rx1, ry2 - ry1))
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, ry1),
                        (hx1, ry1),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (rx2, hy2),
                        (rx2, ry2),
                        (ox1, ry2),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (rx1 < ox1 && ox1 < rx2 && rx2 < ox2 &&
                oy1 < ry1 && ry2 < oy2 &&
                rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                hy1 < ry1 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, ox1 - rx1, ry2 - ry1)),
                        rectangleFigure(overlap)
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, ry1),
                        (hx1, ry1),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, ry2),
                        (ox1, ry2),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx1 < ox2 && ox2 < rx2 &&
                oy1 < ry1 && ry2 < oy2 &&
                hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap),
                        rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1))
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, ry1),
                        (ox2, ry1),
                        (ox2, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx1 < ox2 && ox2 < rx2 &&
                oy1 < ry1 && ry2 < oy2 &&
                hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap),
                        rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1))
                    },
                    true,
                    Array.Empty<List<PointF>>(),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, ry2),
                        (rx1, ry2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, ry1),
                        (ox2, ry1),
                        (ox2, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx1 < ox2 && ox2 < rx2 &&
                oy1 < ry1 && ry2 < oy2 &&
                hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                hy1 < ry1 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap),
                        rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1))
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, ry1),
                        (ox2, ry1),
                        (ox2, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx2 < ox2 &&
                ry1 < oy1 && oy1 < ry2 && ry2 < oy2 &&
                rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                        rectangleFigure(overlap)
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1),
                        (rx2, oy1),
                        (rx2, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, ry2),
                        (rx1, ry2),
                        (rx1, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx2 < ox2 &&
                ry1 < oy1 && oy1 < ry2 && ry2 < oy2 &&
                hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                        rectangleFigure(overlap)
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1),
                        (rx2, oy1),
                        (rx2, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx2 < ox2 &&
                ry1 < oy1 && oy1 < ry2 && ry2 < oy2 &&
                hx1 < rx1 && rx2 < hx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                        rectangleFigure(overlap)
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1),
                        (rx2, oy1),
                        (rx2, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, oy1)),
                    Array.Empty<List<PointF>>());
                return true;
            }

            if (ox1 < rx1 && rx2 < ox2 &&
                oy1 < ry1 && ry1 < oy2 && oy2 < ry2 &&
                rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap)
                    },
                    crossingHoleIndex > 0,
                    Array.Empty<List<PointF>>(),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (rx1, oy2),
                        (rx1, ry1),
                        (hx1, ry1),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (rx2, hy2),
                        (rx2, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
                    });
                return true;
            }

            if (ox1 < rx1 && rx2 < ox2 &&
                oy1 < ry1 && ry1 < oy2 && oy2 < ry2 &&
                hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap)
                    },
                    crossingHoleIndex > 0,
                    Array.Empty<List<PointF>>(),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (rx1, oy2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, ry1),
                        (rx2, ry1),
                        (rx2, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
                    });
                return true;
            }

            if (ox1 < rx1 && rx2 < ox2 &&
                oy1 < ry1 && ry1 < oy2 && oy2 < ry2 &&
                hx1 < rx1 && rx2 < hx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = crossingOuterAndHoleFigures(
                    crossingHoleIndex,
                    new[]
                    {
                        rectangleFigure(overlap)
                    },
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (rx1, oy2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (rx2, hy2),
                        (rx2, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
                    });
                return true;
            }

            return false;
        }

        private List<PointF>[] crossingOuterAndHoleFigures(
            int crossingHoleIndex,
            IReadOnlyList<List<PointF>> beforeRemainingHoles,
            List<PointF> splicedOuterFigure,
            IReadOnlyList<List<PointF>> afterOuter)
        {
            return crossingOuterAndHoleFigures(
                crossingHoleIndex,
                beforeRemainingHoles,
                Array.Empty<List<PointF>>(),
                splicedOuterFigure,
                afterOuter);
        }

        private List<PointF>[] crossingOuterAndHoleFigures(
            int crossingHoleIndex,
            IReadOnlyList<List<PointF>> beforeRemainingHoles,
            IReadOnlyList<List<PointF>> betweenRemainingHolesAndOuter,
            List<PointF> splicedOuterFigure,
            IReadOnlyList<List<PointF>> afterOuter)
        {
            return crossingOuterAndHoleFigures(
                crossingHoleIndex,
                beforeRemainingHoles,
                false,
                betweenRemainingHolesAndOuter,
                splicedOuterFigure,
                afterOuter);
        }

        private List<PointF>[] crossingOuterAndHoleFigures(
            int crossingHoleIndex,
            IReadOnlyList<List<PointF>> beforeRemainingHoles,
            bool remainingHolesFirst,
            IReadOnlyList<List<PointF>> betweenRemainingHolesAndOuter,
            List<PointF> splicedOuterFigure,
            IReadOnlyList<List<PointF>> afterOuter)
        {
            List<List<PointF>> result = new List<List<PointF>>();
            if (!remainingHolesFirst)
                result.AddRange(beforeRemainingHoles);
            for (int i = 0; i < holes.Count; i++)
            {
                if (i == crossingHoleIndex)
                    continue;
                result.Add(holeFigure(holes[i]));
            }
            if (remainingHolesFirst)
                result.AddRange(beforeRemainingHoles);
            result.AddRange(betweenRemainingHolesAndOuter);
            result.Add(splicedOuterFigure);
            result.AddRange(afterOuter);
            return result.ToArray();
        }

        private bool tryExclusiveOrLeftCrossingOuterRectangleAndEdgesOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2)
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            Rectangle2D.Double outer = outerRectangle;
            double ox1 = x1Of(outer);
            double oy1 = y1Of(outer);
            double ox2 = x2Of(outer);
            double oy2 = y2Of(outer);
            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < ox1 && ox1 < rx2 && rx2 < ox2 &&
                  oy1 < ry1 && ry2 < oy2 &&
                  rx1 < hx1 && hx2 < rx2))
                return false;

            bool coversRightHole = tx2 < rx2;
            bool crossesRightHoleLeftEdge = tx1 < rx2 && rx2 < tx2;
            if (!coversRightHole && !crossesRightHoleLeftEdge)
                return false;

            if (ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                if (coversRightHole)
                {
                    resultFigures = new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, ox1 - rx1, ry2 - ry1)),
                        rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                        rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                        figure(
                            (ox1, oy1),
                            (ox1, ry1),
                            (rx2, ry1),
                            (rx2, ry2),
                            (tx2, ry2),
                            (tx2, hy2),
                            (tx1, hy2),
                            (tx1, ry2),
                            (hx2, ry2),
                            (hx2, hy2),
                            (hx1, hy2),
                            (hx1, ry2),
                            (ox1, ry2),
                            (ox1, oy2),
                            (ox2, oy2),
                            (ox2, oy1))
                    };
                    return true;
                }

                resultFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(rx1, ry1, ox1 - rx1, ry2 - ry1)),
                    rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                    rectangleFigure(new Rectangle2D.Double(tx1, hy1, rx2 - tx1, ry2 - hy1)),
                    figure(
                        (ox1, oy1),
                        (ox1, ry1),
                        (rx2, ry1),
                        (rx2, hy1),
                        (tx2, hy1),
                        (tx2, hy2),
                        (tx1, hy2),
                        (tx1, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, ry2),
                        (ox1, ry2),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1))
                };
                return true;
            }

            if (!(coversRightHole &&
                  hy1 < ry1 && ry1 < hy2 && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(rx1, ry1, ox1 - rx1, ry2 - ry1)),
                figure(
                    (ox1, oy1),
                    (ox1, ry1),
                    (hx1, ry1),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1),
                    (tx2, hy1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (ox1, ry2),
                    (ox1, oy2),
                    (ox2, oy2),
                    (ox2, oy1))
            };
            return true;
        }

        private bool tryExclusiveOrRightCrossingOuterRectangleAndEdgesOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2)
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            Rectangle2D.Double outer = outerRectangle;
            double ox1 = x1Of(outer);
            double oy1 = y1Of(outer);
            double ox2 = x2Of(outer);
            double oy2 = y2Of(outer);
            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(ox1 < rx1 && rx1 < ox2 && ox2 < rx2 &&
                  oy1 < ry1 && ry2 < oy2 &&
                  rx1 < tx1 && tx2 < rx2))
                return false;

            bool coversLeftHole = rx1 < hx1;
            bool crossesLeftHoleRightEdge = hx1 < rx1 && rx1 < hx2;
            if (!coversLeftHole && !crossesLeftHoleRightEdge)
                return false;

            if (ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                if (coversLeftHole)
                {
                    resultFigures = new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                        rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                        rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1)),
                        figure(
                            (ox1, oy1),
                            (ox1, oy2),
                            (ox2, oy2),
                            (ox2, ry2),
                            (tx2, ry2),
                            (tx2, hy2),
                            (tx1, hy2),
                            (tx1, ry2),
                            (hx2, ry2),
                            (hx2, hy2),
                            (hx1, hy2),
                            (hx1, ry2),
                            (rx1, ry2),
                            (rx1, ry1),
                            (ox2, ry1),
                            (ox2, oy1))
                    };
                    return true;
                }

                resultFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, ry2 - hy1)),
                    rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                    rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1)),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, ry2),
                        (tx2, ry2),
                        (tx2, hy2),
                        (tx1, hy2),
                        (tx1, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, ry1),
                        (ox2, ry1),
                        (ox2, oy1))
                };
                return true;
            }

            if (!(hy1 < ry1 && ry1 < hy2 && hy2 < ry2))
                return false;

            if (!coversLeftHole)
            {
                resultFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(rx1, ry1, hx2 - rx1, hy2 - ry1)),
                    rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                    rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1)),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, ry2),
                        (rx1, ry2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, ry1),
                        (tx1, ry1),
                        (tx1, hy1),
                        (tx2, hy1),
                        (tx2, ry1),
                        (ox2, ry1),
                        (ox2, oy1))
                };
                return true;
            }

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(ox2, ry1, rx2 - ox2, ry2 - ry1)),
                figure(
                    (ox1, oy1),
                    (ox1, oy2),
                    (ox2, oy2),
                    (ox2, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1),
                    (tx2, hy1),
                    (tx2, ry1),
                    (ox2, ry1),
                    (ox2, oy1))
            };
            return true;
        }

        private bool tryExclusiveOrTopCrossingOuterRectangleAndEdgesOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2)
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            Rectangle2D.Double outer = outerRectangle;
            double ox1 = x1Of(outer);
            double oy1 = y1Of(outer);
            double ox2 = x2Of(outer);
            double oy2 = y2Of(outer);
            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(ox1 < rx1 && rx2 < ox2 &&
                  ry1 < oy1 && oy1 < ry2 && ry2 < oy2 &&
                  rx1 < tx1))
                return false;

            bool coversLeftHole = rx1 < hx1;
            bool crossesLeftHoleRightEdge = hx1 < rx1 && rx1 < hx2;
            bool coversRightHole = tx2 < rx2;
            bool crossesRightHoleLeftEdge = tx1 < rx2 && rx2 < tx2;
            if (!((coversLeftHole && coversRightHole) ||
                  (crossesLeftHoleRightEdge && coversRightHole) ||
                  (coversLeftHole && crossesRightHoleLeftEdge)))
                return false;

            if (ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                if (coversLeftHole && coversRightHole)
                {
                    resultFigures = new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                        rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                        rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                        figure(
                            (ox1, oy1),
                            (ox1, oy2),
                            (ox2, oy2),
                            (ox2, oy1),
                            (rx2, oy1),
                            (rx2, ry2),
                            (tx2, ry2),
                            (tx2, hy2),
                            (tx1, hy2),
                            (tx1, ry2),
                            (hx2, ry2),
                            (hx2, hy2),
                            (hx1, hy2),
                            (hx1, ry2),
                            (rx1, ry2),
                            (rx1, oy1))
                    };
                    return true;
                }

                if (coversLeftHole)
                {
                    resultFigures = new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                        rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                        rectangleFigure(new Rectangle2D.Double(tx1, hy1, rx2 - tx1, ry2 - hy1)),
                        figure(
                            (ox1, oy1),
                            (ox1, oy2),
                            (ox2, oy2),
                            (ox2, oy1),
                            (rx2, oy1),
                            (rx2, hy1),
                            (tx2, hy1),
                            (tx2, hy2),
                            (tx1, hy2),
                            (tx1, ry2),
                            (hx2, ry2),
                            (hx2, hy2),
                            (hx1, hy2),
                            (hx1, ry2),
                            (rx1, ry2),
                            (rx1, oy1))
                    };
                    return true;
                }

                resultFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                    rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, ry2 - hy1)),
                    rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (ox2, oy2),
                        (ox2, oy1),
                        (rx2, oy1),
                        (rx2, ry2),
                        (tx2, ry2),
                        (tx2, hy2),
                        (tx1, hy2),
                        (tx1, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, oy1))
                };
                return true;
            }

            if (!(coversLeftHole && coversRightHole && ry1 < hy1 && near(ry2, hy2)))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, ry1, rx2 - rx1, oy1 - ry1)),
                figure(
                    (ox1, oy1),
                    (ox1, oy2),
                    (ox2, oy2),
                    (ox2, oy1),
                    (rx2, oy1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, hy1),
                    (tx1, hy1),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy1),
                    (hx1, hy1),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, oy1))
            };
            return true;
        }

        private bool tryExclusiveOrBottomCrossingOuterRectangleAndEdgesOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2)
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            Rectangle2D.Double outer = outerRectangle;
            double ox1 = x1Of(outer);
            double oy1 = y1Of(outer);
            double ox2 = x2Of(outer);
            double oy2 = y2Of(outer);
            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(ox1 < rx1 && rx2 < ox2 &&
                  oy1 < ry1 && ry1 < oy2 && oy2 < ry2 &&
                  rx1 < tx1))
                return false;

            bool coversLeftHole = rx1 < hx1;
            bool crossesLeftHoleRightEdge = hx1 < rx1 && rx1 < hx2;
            bool coversRightHole = tx2 < rx2;
            bool crossesRightHoleLeftEdge = tx1 < rx2 && rx2 < tx2;
            if (!((coversLeftHole && coversRightHole) ||
                  (crossesLeftHoleRightEdge && coversRightHole) ||
                  (coversLeftHole && crossesRightHoleLeftEdge)))
                return false;

            if (hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                if (coversLeftHole && coversRightHole)
                {
                    resultFigures = new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                        rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                        figure(
                            (ox1, oy1),
                            (ox1, oy2),
                            (rx1, oy2),
                            (rx1, ry1),
                            (hx1, ry1),
                            (hx1, hy1),
                            (hx2, hy1),
                            (hx2, ry1),
                            (tx1, ry1),
                            (tx1, hy1),
                            (tx2, hy1),
                            (tx2, ry1),
                            (rx2, ry1),
                            (rx2, oy2),
                            (ox2, oy2),
                            (ox2, oy1)),
                        rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
                    };
                    return true;
                }

                if (coversLeftHole)
                {
                    resultFigures = new[]
                    {
                        rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                        rectangleFigure(new Rectangle2D.Double(tx1, ry1, rx2 - tx1, hy2 - ry1)),
                        figure(
                            (ox1, oy1),
                            (ox1, oy2),
                            (rx1, oy2),
                            (rx1, ry1),
                            (hx1, ry1),
                            (hx1, hy1),
                            (hx2, hy1),
                            (hx2, ry1),
                            (tx1, ry1),
                            (tx1, hy1),
                            (tx2, hy1),
                            (tx2, hy2),
                            (rx2, hy2),
                            (rx2, oy2),
                            (ox2, oy2),
                            (ox2, oy1)),
                        rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
                    };
                    return true;
                }

                resultFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(rx1, ry1, hx2 - rx1, hy2 - ry1)),
                    rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                    figure(
                        (ox1, oy1),
                        (ox1, oy2),
                        (rx1, oy2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (hx2, hy1),
                        (hx2, ry1),
                        (tx1, ry1),
                        (tx1, hy1),
                        (tx2, hy1),
                        (tx2, ry1),
                        (rx2, ry1),
                        (rx2, oy2),
                        (ox2, oy2),
                        (ox2, oy1)),
                    rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
                };
                return true;
            }

            if (!(coversLeftHole && coversRightHole && near(ry1, hy1) && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                figure(
                    (ox1, oy1),
                    (ox1, oy2),
                    (rx1, oy2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy2),
                    (hx2, hy2),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy2),
                    (tx2, hy2),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, oy2),
                    (ox2, oy2),
                    (ox2, oy1)),
                rectangleFigure(new Rectangle2D.Double(rx1, oy2, rx2 - rx1, ry2 - oy2))
            };
            return true;
        }

        private bool tryExclusiveOrHorizontallyThroughHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 && hy1 < ry1 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, ry2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ry2 - ry1)),
                figure(
                    (tx2, hy1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, hy2),
                    (tx1, hy2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrContainingTwoHolesAsIslands(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            if (!contains(rect, leftHole) || !contains(rect, rightHole))
                return false;

            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);
            resultFigures = new[]
            {
                rectangleFigure(leftHole),
                rectangleFigure(rightHole),
                figure(
                    (rx2, ry1),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrContainingOneHoleAndBandOfOther(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(ry1 < hy1 && hy2 < ry2))
                return false;

            if (contains(rect, leftHole) &&
                rx1 < hx1 &&
                tx1 < rx2 && rx2 < tx2)
            {
                resultFigures = new[]
                {
                    rectangleFigure(leftHole),
                    rectangleFigure(new Rectangle2D.Double(tx1, hy1, rx2 - tx1, hy2 - hy1)),
                    figure(
                        (rx2, ry1),
                        (rx2, hy1),
                        (tx2, hy1),
                        (tx2, hy2),
                        (rx2, hy2),
                        (rx2, ry2),
                        (rx1, ry2),
                        (rx1, ry1)),
                    rectangleFigure(outerRectangle)
                };
                return true;
            }

            if (contains(rect, rightHole) &&
                hx1 < rx1 && rx1 < hx2 &&
                tx2 < rx2)
            {
                resultFigures = new[]
                {
                    rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, hy2 - hy1)),
                    rectangleFigure(rightHole),
                    figure(
                        (rx2, ry1),
                        (rx2, ry2),
                        (rx1, ry2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, ry1)),
                    rectangleFigure(outerRectangle)
                };
                return true;
            }

            return false;
        }

        private bool tryExclusiveOrCrossingUpperHalvesOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 && ry1 < hy1 && hy1 < ry2 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                figure(
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, hy2),
                    (tx1, hy2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && hx2 < rx2 && tx1 < rx2 && rx2 < tx2 &&
                  ry1 < hy1 && hy1 < ry2 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(tx1, hy1, rx2 - tx1, ry2 - hy1)),
                figure(
                    (rx2, ry1),
                    (rx2, hy1),
                    (tx2, hy1),
                    (tx2, hy2),
                    (tx1, hy2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx1 < hx2 && rx1 < tx1 && tx2 < rx2 &&
                  ry1 < hy1 && hy1 < ry2 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, ry2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(tx1, hy1, tx2 - tx1, ry2 - hy1)),
                figure(
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, hy2),
                    (tx1, hy2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (rx1, hy1),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingCenterUpperBandOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx1 < hx2 &&
                  tx1 < rx2 && rx2 < tx2 &&
                  ry1 < hy1 && hy1 < ry2 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, ry2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(tx1, hy1, rx2 - tx1, ry2 - hy1)),
                figure(
                    (rx2, ry1),
                    (rx2, hy1),
                    (tx2, hy1),
                    (tx2, hy2),
                    (tx1, hy2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (rx1, hy1),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingCenterLowerBandOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx1 < hx2 &&
                  tx1 < rx2 && rx2 < tx2 &&
                  hy1 < ry1 && ry1 < hy2 && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, ry1, hx2 - rx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, rx2 - tx1, hy2 - ry1)),
                figure(
                    (tx2, hy1),
                    (tx2, hy2),
                    (rx2, hy2),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && hx2 < rx2 && tx1 < rx2 && rx2 < tx2 &&
                  hy1 < ry1 && ry1 < hy2 && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, rx2 - tx1, hy2 - ry1)),
                figure(
                    (tx2, hy1),
                    (tx2, hy2),
                    (rx2, hy2),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx1 < hx2 && rx1 < tx1 && tx2 < rx2 &&
                  hy1 < ry1 && ry1 < hy2 && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, ry1, hx2 - rx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                figure(
                    (tx2, hy1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingStaggeredLeftLowerBandAndRightUpperBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  hy1 < ry1 && ry1 < ty1 &&
                  ty1 < hy2 && hy2 < ry2 && ry2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ty1, tx2 - tx1, ry2 - ty1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingStaggeredRightUpperBandAndLeftLowerBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  ty1 < ry1 && ry1 < hy1 &&
                  hy1 < ty2 && ty2 < ry2 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ty2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                figure(
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (tx1, ry1),
                    (tx1, ty1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingOffsetDifferentHeightLeftLowerBandAndRightUpperBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  hy1 < ry1 && ry1 < hy2 &&
                  hy2 < ty1 &&
                  ty1 < ry2 && ry2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ty1, tx2 - tx1, ry2 - ty1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingMirroredOffsetDifferentHeightRightLowerBandAndLeftUpperBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  ty1 < ry1 && ry1 < ty2 &&
                  ty2 < hy1 &&
                  hy1 < ry2 && ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ty2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                figure(
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (tx1, ry1),
                    (tx1, ty1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingPartialOverlapDifferentHeightUpperBandThroughBothHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  hy1 < ry1 && ry1 < ty1 &&
                  ty1 < ry2 && ry2 < hy2 &&
                  hy2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, ry2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ty1, tx2 - tx1, ry2 - ty1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingPartialOverlapDifferentHeightLowerBandThroughBothHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  hy1 < ty1 && ty1 < ry1 &&
                  ry1 < hy2 && hy2 < ry2 &&
                  ry2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ry2 - ry1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, ty1),
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightUpperBandThroughBothHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  ty1 < ry1 && ry1 < hy1 &&
                  hy1 < ry2 && ry2 < ty2 &&
                  ty2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, hy1, hx2 - hx1, ry2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ry2 - ry1)),
                figure(
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (tx2, ry2),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (tx1, ry1),
                    (tx1, ty1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightLowerBandThroughBothHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 &&
                  ty1 < hy1 && hy1 < ry1 &&
                  ry1 < ty2 && ty2 < ry2 &&
                  ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ty2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, ry2 - ry1)),
                figure(
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, ty1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingPartialOverlapDifferentHeightLeftHoleAndMiddleBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && hx2 < rx2 && rx2 < tx1 &&
                  hy1 < ry1 && ry1 < ty1 &&
                  ty1 < hy2 && hy2 < ry2 &&
                  ry2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                holeFigure(rightHole),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingPartialOverlapDifferentHeightLeftHoleAndRightHoleLeftBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && hx2 < tx1 &&
                  tx1 < rx2 && rx2 < tx2 &&
                  hy1 < ry1 && ry1 < ty1 &&
                  ty1 < hy2 && hy2 < ry2 &&
                  ry2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ty1, rx2 - tx1, ry2 - ty1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (rx2, ry1),
                    (rx2, ty1),
                    (tx2, ty1),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingPartialOverlapDifferentHeightUpperBandAndRightHoleLeftBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && hx2 < tx1 &&
                  tx1 < rx2 && rx2 < tx2 &&
                  hy1 < ry1 && ry1 < ty1 &&
                  ty1 < ry2 && ry2 < hy2 &&
                  hy2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, ry2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ty1, rx2 - tx1, ry2 - ty1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (rx2, ry1),
                    (rx2, ty1),
                    (tx2, ty1),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingPartialOverlapDifferentHeightLowerBandAndRightHoleLeftBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && hx2 < tx1 &&
                  tx1 < rx2 && rx2 < tx2 &&
                  hy1 < ty1 && ty1 < ry1 &&
                  ry1 < hy2 && hy2 < ry2 &&
                  ry2 < ty2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, rx2 - tx1, ry2 - ry1)),
                figure(
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, ty1),
                    (tx2, ty1),
                    (tx2, ty2),
                    (tx1, ty2),
                    (tx1, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightLeftHoleRightBandAndRightHole(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx1 < hx2 &&
                  hx2 < tx1 && tx2 < rx2 &&
                  ty1 < ry1 && ry1 < hy1 &&
                  hy1 < ty2 && ty2 < ry2 &&
                  ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ty2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, ry2 - hy1)),
                figure(
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (hx2, ry2),
                    (hx2, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (rx1, hy1),
                    (rx1, ry1),
                    (tx1, ry1),
                    (tx1, ty1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingMirroredPartialOverlapDifferentHeightRightHoleAndMiddleBand(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double ty1 = y1Of(rightHole);
            double ty2 = y2Of(rightHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx2 < rx1 && rx1 < tx1 && tx2 < rx2 &&
                  ty1 < ry1 && ry1 < hy1 &&
                  hy1 < ty2 && ty2 < ry2 &&
                  ry2 < hy2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, ty2 - ry1)),
                figure(
                    (tx2, ty1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (tx1, ry1),
                    (tx1, ty1)),
                holeFigure(leftHole),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingLowerHalvesOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(rx1 < hx1 && tx2 < rx2 && hy1 < ry1 && ry1 < hy2 && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(hx1, ry1, hx2 - hx1, hy2 - ry1)),
                rectangleFigure(new Rectangle2D.Double(tx1, ry1, tx2 - tx1, hy2 - ry1)),
                figure(
                    (tx2, hy1),
                    (tx2, ry1),
                    (rx2, ry1),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, ry1),
                    (hx1, ry1),
                    (hx1, hy1),
                    (hx2, hy1),
                    (hx2, ry1),
                    (tx1, ry1),
                    (tx1, hy1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrCrossingCenterBandOfTwoHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double leftHole = holes[0];
            Rectangle2D.Double rightHole = holes[1];
            if (x1Of(rightHole) < x1Of(leftHole))
            {
                leftHole = holes[1];
                rightHole = holes[0];
            }

            if (!near(y1Of(leftHole), y1Of(rightHole)) ||
                !near(y2Of(leftHole), y2Of(rightHole)) ||
                !(x2Of(leftHole) < x1Of(rightHole)))
                return false;

            double hx1 = x1Of(leftHole);
            double hx2 = x2Of(leftHole);
            double tx1 = x1Of(rightHole);
            double tx2 = x2Of(rightHole);
            double hy1 = y1Of(leftHole);
            double hy2 = y2Of(leftHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx1 < hx2 &&
                  tx1 < rx2 && rx2 < tx2 &&
                  ry1 < hy1 && hy2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, hy1, hx2 - rx1, hy2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(tx1, hy1, rx2 - tx1, hy2 - hy1)),
                figure(
                    (rx2, ry1),
                    (rx2, hy1),
                    (tx2, hy1),
                    (tx2, hy2),
                    (rx2, hy2),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (rx1, hy1),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrVerticallyThroughHoles(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count != 2 || !isStrictlyInside(outerRectangle, rect))
                return false;

            Rectangle2D.Double topHole = holes[0];
            Rectangle2D.Double bottomHole = holes[1];
            if (y1Of(bottomHole) < y1Of(topHole))
            {
                topHole = holes[1];
                bottomHole = holes[0];
            }

            if (!near(x1Of(topHole), x1Of(bottomHole)) ||
                !near(x2Of(topHole), x2Of(bottomHole)) ||
                !(y2Of(topHole) < y1Of(bottomHole)))
                return false;

            double hx1 = x1Of(topHole);
            double hx2 = x2Of(topHole);
            double hy1 = y1Of(topHole);
            double hy2 = y2Of(topHole);
            double ty1 = y1Of(bottomHole);
            double ty2 = y2Of(bottomHole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (!(hx1 < rx1 && rx2 < hx2 && ry1 < hy1 && ty2 < ry2))
                return false;

            resultFigures = new[]
            {
                rectangleFigure(new Rectangle2D.Double(rx1, hy1, rx2 - rx1, hy2 - hy1)),
                rectangleFigure(new Rectangle2D.Double(rx1, ty1, rx2 - rx1, ty2 - ty1)),
                figure(
                    (rx2, ry1),
                    (rx2, hy1),
                    (hx2, hy1),
                    (hx2, hy2),
                    (rx2, hy2),
                    (rx2, ty1),
                    (hx2, ty1),
                    (hx2, ty2),
                    (rx2, ty2),
                    (rx2, ry2),
                    (rx1, ry2),
                    (rx1, ty2),
                    (hx1, ty2),
                    (hx1, ty1),
                    (rx1, ty1),
                    (rx1, hy2),
                    (hx1, hy2),
                    (hx1, hy1),
                    (rx1, hy1),
                    (rx1, ry1)),
                rectangleFigure(outerRectangle)
            };
            return true;
        }

        private bool tryExclusiveOrPartiallyCrossingHole(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (outerRectangle == null || holes.Count == 0)
                return false;

            int crossingHoleIndex = -1;
            Rectangle2D.Double overlap = null;
            for (int i = 0; i < holes.Count; i++)
            {
                if (!tryIntersection(holes[i], rect, out Rectangle2D.Double candidateOverlap))
                    continue;
                if (crossingHoleIndex >= 0)
                    return false;

                crossingHoleIndex = i;
                overlap = candidateOverlap;
            }
            if (crossingHoleIndex < 0)
                return false;

            Rectangle2D.Double hole = holes[crossingHoleIndex];
            double hx1 = x1Of(hole);
            double hy1 = y1Of(hole);
            double hx2 = x2Of(hole);
            double hy2 = y2Of(hole);
            double rx1 = x1Of(rect);
            double ry1 = y1Of(rect);
            double rx2 = x2Of(rect);
            double ry2 = y2Of(rect);

            if (rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (rx2, ry1),
                        (rx2, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, ry2),
                        (rx1, ry2),
                        (rx1, ry1)));
                return true;
            }

            if (hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (rx2, ry1),
                        (rx2, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, ry1)));
                return true;
            }

            if (rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (hx2, hy1),
                        (hx2, hy2),
                        (rx2, hy2),
                        (rx2, ry2),
                        (rx1, ry2),
                        (rx1, ry1),
                        (hx1, ry1),
                        (hx1, hy1)));
                return true;
            }

            if (hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (hx2, hy1),
                        (hx2, ry1),
                        (rx2, ry1),
                        (rx2, ry2),
                        (rx1, ry2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1)));
                return true;
            }

            if (rx1 < hx1 && hx1 < rx2 && rx2 < hx2 &&
                hy1 < ry1 && ry2 < hy2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, ry2),
                        (rx1, ry2),
                        (rx1, ry1),
                        (hx1, ry1),
                        (hx1, hy1)));
                return true;
            }

            if (hx1 < rx1 && rx1 < hx2 && hx2 < rx2 &&
                hy1 < ry1 && ry2 < hy2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (hx2, hy1),
                        (hx2, ry1),
                        (rx2, ry1),
                        (rx2, ry2),
                        (hx2, ry2),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1)));
                return true;
            }

            if (hx1 < rx1 && rx2 < hx2 &&
                ry1 < hy1 && hy1 < ry2 && ry2 < hy2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (rx2, ry1),
                        (rx2, hy1),
                        (hx2, hy1),
                        (hx2, hy2),
                        (hx1, hy2),
                        (hx1, hy1),
                        (rx1, hy1),
                        (rx1, ry1)));
                return true;
            }

            if (hx1 < rx1 && rx2 < hx2 &&
                hy1 < ry1 && ry1 < hy2 && hy2 < ry2)
            {
                resultFigures = partialHoleXorFigures(
                    crossingHoleIndex,
                    overlap,
                    figure(
                        (hx2, hy1),
                        (hx2, hy2),
                        (rx2, hy2),
                        (rx2, ry2),
                        (rx1, ry2),
                        (rx1, hy2),
                        (hx1, hy2),
                        (hx1, hy1)));
                return true;
            }

            return false;
        }

        private List<PointF>[] partialHoleXorFigures(
            int crossingHoleIndex,
            Rectangle2D.Double filledOverlap,
            List<PointF> remainingHoleFigure)
        {
            List<List<PointF>> result = new List<List<PointF>>
            {
                rectangleFigure(filledOverlap)
            };
            for (int i = 0; i < holes.Count; i++)
                result.Add(i == crossingHoleIndex ? remainingHoleFigure : holeFigure(holes[i]));
            result.Add(rectangleFigure(outerRectangle));
            return result.ToArray();
        }

        private bool tryExclusiveOrThroughHole(
            Rectangle2D.Double rect,
            out List<PointF>[] resultFigures)
        {
            resultFigures = null;
            if (holes.Count != 1)
                return false;

            Rectangle2D.Double crossingHole = null;
            foreach (Rectangle2D.Double hole in holes)
            {
                if (!tryIntersection(hole, rect, out _))
                    continue;
                if (crossingHole != null)
                    return false;
                crossingHole = hole;
            }
            if (crossingHole == null || !contains(rect, crossingHole))
                return false;

            if (near(y1Of(rect), y1Of(crossingHole)) &&
                near(y2Of(rect), y2Of(crossingHole)) &&
                x1Of(rect) < x1Of(crossingHole) &&
                x2Of(crossingHole) < x2Of(rect))
            {
                resultFigures = new[]
                {
                    holeFigure(new Rectangle2D.Double(
                        x1Of(rect),
                        y1Of(rect),
                        x1Of(crossingHole) - x1Of(rect),
                        y2Of(rect) - y1Of(rect))),
                    holeFigure(new Rectangle2D.Double(
                        x2Of(crossingHole),
                        y1Of(rect),
                        x2Of(rect) - x2Of(crossingHole),
                        y2Of(rect) - y1Of(rect))),
                    rectangleFigure(outerRectangle)
                };
                return true;
            }

            if (near(x1Of(rect), x1Of(crossingHole)) &&
                near(x2Of(rect), x2Of(crossingHole)) &&
                y1Of(rect) < y1Of(crossingHole) &&
                y2Of(crossingHole) < y2Of(rect))
            {
                resultFigures = new[]
                {
                    holeFigure(new Rectangle2D.Double(
                        x1Of(rect),
                        y1Of(rect),
                        x2Of(rect) - x1Of(rect),
                        y1Of(crossingHole) - y1Of(rect))),
                    holeFigure(new Rectangle2D.Double(
                        x1Of(rect),
                        y2Of(crossingHole),
                        x2Of(rect) - x1Of(rect),
                        y2Of(rect) - y2Of(crossingHole))),
                    rectangleFigure(outerRectangle)
                };
                return true;
            }

            return false;
        }

        private List<PointF>[] buildCrossingOuterFigures(
            List<PointF> outsideFigure,
            List<PointF> cutOuterFigure,
            bool outsideFirst)
        {
            List<List<PointF>> result = new List<List<PointF>>
            ();
            if (outsideFirst)
                result.Add(outsideFigure);
            foreach (Rectangle2D.Double hole in holes)
                result.Add(holeFigure(hole));
            result.Add(cutOuterFigure);
            if (!outsideFirst)
                result.Add(outsideFigure);
            return result.ToArray();
        }

        private bool tryExclusiveOrLeftCrossingOuterRectangle(
            Rectangle2D.Double rect,
            out List<PointF> outsideFigure,
            out List<PointF> cutOuterFigure)
        {
            outsideFigure = null;
            cutOuterFigure = null;
            Rectangle2D.Double outer = outerRectangle;
            if (!(x1Of(rect) < x1Of(outer) &&
                  x1Of(outer) < x2Of(rect) &&
                  x2Of(rect) < x2Of(outer) &&
                  y1Of(outer) < y1Of(rect) &&
                  y2Of(rect) < y2Of(outer)))
                return false;

            outsideFigure = rectangleFigure(new Rectangle2D.Double(
                x1Of(rect),
                y1Of(rect),
                x1Of(outer) - x1Of(rect),
                y2Of(rect) - y1Of(rect)));
            cutOuterFigure = figure(
                (x1Of(outer), y1Of(outer)),
                (x1Of(outer), y1Of(rect)),
                (x2Of(rect), y1Of(rect)),
                (x2Of(rect), y2Of(rect)),
                (x1Of(outer), y2Of(rect)),
                (x1Of(outer), y2Of(outer)),
                (x2Of(outer), y2Of(outer)),
                (x2Of(outer), y1Of(outer)));
            return true;
        }

        private bool tryExclusiveOrRightCrossingOuterRectangle(
            Rectangle2D.Double rect,
            out List<PointF> outsideFigure,
            out List<PointF> cutOuterFigure)
        {
            outsideFigure = null;
            cutOuterFigure = null;
            Rectangle2D.Double outer = outerRectangle;
            if (!(x1Of(outer) < x1Of(rect) &&
                  x1Of(rect) < x2Of(outer) &&
                  x2Of(outer) < x2Of(rect) &&
                  y1Of(outer) < y1Of(rect) &&
                  y2Of(rect) < y2Of(outer)))
                return false;

            outsideFigure = rectangleFigure(new Rectangle2D.Double(
                x2Of(outer),
                y1Of(rect),
                x2Of(rect) - x2Of(outer),
                y2Of(rect) - y1Of(rect)));
            cutOuterFigure = figure(
                (x1Of(outer), y1Of(outer)),
                (x1Of(outer), y2Of(outer)),
                (x2Of(outer), y2Of(outer)),
                (x2Of(outer), y2Of(rect)),
                (x1Of(rect), y2Of(rect)),
                (x1Of(rect), y1Of(rect)),
                (x2Of(outer), y1Of(rect)),
                (x2Of(outer), y1Of(outer)));
            return true;
        }

        private bool tryExclusiveOrTopCrossingOuterRectangle(
            Rectangle2D.Double rect,
            out List<PointF> outsideFigure,
            out List<PointF> cutOuterFigure)
        {
            outsideFigure = null;
            cutOuterFigure = null;
            Rectangle2D.Double outer = outerRectangle;
            if (!(x1Of(outer) < x1Of(rect) &&
                  x2Of(rect) < x2Of(outer) &&
                  y1Of(rect) < y1Of(outer) &&
                  y1Of(outer) < y2Of(rect) &&
                  y2Of(rect) < y2Of(outer)))
                return false;

            outsideFigure = rectangleFigure(new Rectangle2D.Double(
                x1Of(rect),
                y1Of(rect),
                x2Of(rect) - x1Of(rect),
                y1Of(outer) - y1Of(rect)));
            cutOuterFigure = figure(
                (x1Of(outer), y1Of(outer)),
                (x1Of(outer), y2Of(outer)),
                (x2Of(outer), y2Of(outer)),
                (x2Of(outer), y1Of(outer)),
                (x2Of(rect), y1Of(outer)),
                (x2Of(rect), y2Of(rect)),
                (x1Of(rect), y2Of(rect)),
                (x1Of(rect), y1Of(outer)));
            return true;
        }

        private bool tryExclusiveOrBottomCrossingOuterRectangle(
            Rectangle2D.Double rect,
            out List<PointF> outsideFigure,
            out List<PointF> cutOuterFigure)
        {
            outsideFigure = null;
            cutOuterFigure = null;
            Rectangle2D.Double outer = outerRectangle;
            if (!(x1Of(outer) < x1Of(rect) &&
                  x2Of(rect) < x2Of(outer) &&
                  y1Of(outer) < y1Of(rect) &&
                  y1Of(rect) < y2Of(outer) &&
                  y2Of(outer) < y2Of(rect)))
                return false;

            outsideFigure = rectangleFigure(new Rectangle2D.Double(
                x1Of(rect),
                y2Of(outer),
                x2Of(rect) - x1Of(rect),
                y2Of(rect) - y2Of(outer)));
            cutOuterFigure = figure(
                (x1Of(outer), y1Of(outer)),
                (x1Of(outer), y2Of(outer)),
                (x1Of(rect), y2Of(outer)),
                (x1Of(rect), y1Of(rect)),
                (x2Of(rect), y1Of(rect)),
                (x2Of(rect), y2Of(outer)),
                (x2Of(outer), y2Of(outer)),
                (x2Of(outer), y1Of(outer)));
            return true;
        }

        private void rebuildHoleFigures()
        {
            figures.Clear();
            foreach (Rectangle2D.Double hole in holes)
                figures.Add(holeFigure(hole));
            if (outerRectangle != null)
                figures.Add(rectangleFigure(outerRectangle));
            rectangle = null;
        }

        private void detectRectangleWithHoles()
        {
            if (rectangle != null || figures.Count < 2)
                return;

            List<Rectangle2D.Double> detectedHoles = new List<Rectangle2D.Double>();
            Rectangle2D.Double detectedOuter = null;
            foreach (List<PointF> figure in figures)
            {
                Rectangle2D.Double forward = detectRectangle(figure);
                if (forward != null)
                {
                    if (detectedOuter != null)
                        return;
                    detectedOuter = forward;
                    continue;
                }
                Rectangle2D.Double reverse = detectHoleRectangle(figure);
                if (reverse == null)
                    return;
                detectedHoles.Add(reverse);
            }
            if (detectedOuter == null)
                return;
            foreach (Rectangle2D.Double hole in detectedHoles)
            {
                if (!contains(detectedOuter, hole))
                    return;
            }

            holes.Clear();
            foreach (Rectangle2D.Double hole in detectedHoles)
                holes.Add(hole);
            outerRectangle = detectedOuter;
            rectangle = null;
            rebuildHoleFigures();
        }

        // Boolean fast paths fall back to applyGeneralBoolean for general polygons and multi-hole paths.

        private static bool tryIntersection(Rectangle2D.Double a, Rectangle2D.Double b, out Rectangle2D.Double intersection)
        {
            double x1 = Math.Max(x1Of(a), x1Of(b));
            double y1 = Math.Max(y1Of(a), y1Of(b));
            double x2 = Math.Min(x2Of(a), x2Of(b));
            double y2 = Math.Min(y2Of(a), y2Of(b));
            if (x2 <= x1 || y2 <= y1)
            {
                intersection = null;
                return false;
            }
            intersection = new Rectangle2D.Double(x1, y1, x2 - x1, y2 - y1);
            return true;
        }

        private static bool contains(Rectangle2D.Double outer, Rectangle2D.Double inner)
        {
            return x1Of(outer) <= x1Of(inner) &&
                   y1Of(outer) <= y1Of(inner) &&
                   x2Of(inner) <= x2Of(outer) &&
                   y2Of(inner) <= y2Of(outer);
        }

        private static bool isBottomRightOverlap(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return x1Of(a) < x1Of(b) && x1Of(b) < x2Of(a) && x2Of(a) < x2Of(b) &&
                   y1Of(a) < y1Of(b) && y1Of(b) < y2Of(a) && y2Of(a) < y2Of(b);
        }

        private static bool isTopRightOverlap(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return x1Of(a) < x1Of(b) && x1Of(b) < x2Of(a) && x2Of(a) < x2Of(b) &&
                   y1Of(b) < y1Of(a) && y1Of(a) < y2Of(b) && y2Of(b) < y2Of(a);
        }

        private static bool tryMergeRectanglesForUnion(Rectangle2D.Double a, Rectangle2D.Double b, out Rectangle2D.Double merged)
        {
            if (near(y1Of(a), y1Of(b)) && near(y2Of(a), y2Of(b)) &&
                Math.Max(x1Of(a), x1Of(b)) <= Math.Min(x2Of(a), x2Of(b)) + Epsilon)
            {
                merged = new Rectangle2D.Double(
                    Math.Min(x1Of(a), x1Of(b)),
                    y1Of(a),
                    Math.Max(x2Of(a), x2Of(b)) - Math.Min(x1Of(a), x1Of(b)),
                    y2Of(a) - y1Of(a));
                return true;
            }
            if (near(x1Of(a), x1Of(b)) && near(x2Of(a), x2Of(b)) &&
                Math.Max(y1Of(a), y1Of(b)) <= Math.Min(y2Of(a), y2Of(b)) + Epsilon)
            {
                merged = new Rectangle2D.Double(
                    x1Of(a),
                    Math.Min(y1Of(a), y1Of(b)),
                    x2Of(a) - x1Of(a),
                    Math.Max(y2Of(a), y2Of(b)) - Math.Min(y1Of(a), y1Of(b)));
                return true;
            }

            merged = null;
            return false;
        }

        private static bool tryMergeTouchingRectangles(Rectangle2D.Double a, Rectangle2D.Double b, out Rectangle2D.Double merged)
        {
            if (near(y1Of(a), y1Of(b)) && near(y2Of(a), y2Of(b)) &&
                (near(x2Of(a), x1Of(b)) || near(x2Of(b), x1Of(a))))
            {
                merged = new Rectangle2D.Double(
                    Math.Min(x1Of(a), x1Of(b)),
                    y1Of(a),
                    Math.Max(x2Of(a), x2Of(b)) - Math.Min(x1Of(a), x1Of(b)),
                    y2Of(a) - y1Of(a));
                return true;
            }
            if (near(x1Of(a), x1Of(b)) && near(x2Of(a), x2Of(b)) &&
                (near(y2Of(a), y1Of(b)) || near(y2Of(b), y1Of(a))))
            {
                merged = new Rectangle2D.Double(
                    x1Of(a),
                    Math.Min(y1Of(a), y1Of(b)),
                    x2Of(a) - x1Of(a),
                    Math.Max(y2Of(a), y2Of(b)) - Math.Min(y1Of(a), y1Of(b)));
                return true;
            }

            merged = null;
            return false;
        }

        private static List<PointF> rectangleFigure(Rectangle2D.Double rect)
        {
            double x1 = x1Of(rect);
            double y1 = y1Of(rect);
            double x2 = x2Of(rect);
            double y2 = y2Of(rect);
            return figure((x1, y1), (x1, y2), (x2, y2), (x2, y1));
        }

        private static List<PointF> holeFigure(Rectangle2D.Double rect)
        {
            double x1 = x1Of(rect);
            double y1 = y1Of(rect);
            double x2 = x2Of(rect);
            double y2 = y2Of(rect);
            return figure((x2, y1), (x2, y2), (x1, y2), (x1, y1));
        }

        private static void addFigure(GeneralPath path, List<PointF> figure)
        {
            if (figure.Count == 0)
                return;
            path.moveTo(figure[0].X, figure[0].Y);
            for (int i = 1; i < figure.Count; i++)
                path.lineTo(figure[i].X, figure[i].Y);
            path.closePath();
        }

        private static List<PointF> unionBottomRight(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return figure(
                (x1Of(a), y1Of(a)),
                (x1Of(a), y2Of(a)),
                (x1Of(b), y2Of(a)),
                (x1Of(b), y2Of(b)),
                (x2Of(b), y2Of(b)),
                (x2Of(b), y1Of(b)),
                (x2Of(a), y1Of(b)),
                (x2Of(a), y1Of(a)));
        }

        private static List<PointF> unionTopRight(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return figure(
                (x1Of(b), y1Of(b)),
                (x1Of(b), y1Of(a)),
                (x1Of(a), y1Of(a)),
                (x1Of(a), y2Of(a)),
                (x2Of(a), y2Of(a)),
                (x2Of(a), y2Of(b)),
                (x2Of(b), y2Of(b)),
                (x2Of(b), y1Of(b)));
        }

        private static List<PointF>[] xorBottomRight(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return new[]
            {
                figure(
                    (x1Of(a), y1Of(a)),
                    (x1Of(a), y2Of(a)),
                    (x1Of(b), y2Of(a)),
                    (x1Of(b), y1Of(b)),
                    (x2Of(a), y1Of(b)),
                    (x2Of(a), y1Of(a))),
                figure(
                    (x2Of(a), y1Of(b)),
                    (x2Of(a), y2Of(a)),
                    (x1Of(b), y2Of(a)),
                    (x1Of(b), y2Of(b)),
                    (x2Of(b), y2Of(b)),
                    (x2Of(b), y1Of(b)))
            };
        }

        private static List<PointF>[] xorTopRight(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return new[]
            {
                figure(
                    (x1Of(b), y1Of(b)),
                    (x1Of(b), y1Of(a)),
                    (x2Of(a), y1Of(a)),
                    (x2Of(a), y2Of(b)),
                    (x2Of(b), y2Of(b)),
                    (x2Of(b), y1Of(b))),
                figure(
                    (x1Of(a), y1Of(a)),
                    (x1Of(a), y2Of(a)),
                    (x2Of(a), y2Of(a)),
                    (x2Of(a), y2Of(b)),
                    (x1Of(b), y2Of(b)),
                    (x1Of(b), y1Of(a)))
            };
        }

        private static List<PointF> subtractBottomRight(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return figure(
                (x1Of(a), y1Of(a)),
                (x1Of(a), y2Of(a)),
                (x1Of(b), y2Of(a)),
                (x1Of(b), y1Of(b)),
                (x2Of(a), y1Of(b)),
                (x2Of(a), y1Of(a)));
        }

        private static List<PointF> subtractTopRight(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return figure(
                (x1Of(a), y1Of(a)),
                (x1Of(a), y2Of(a)),
                (x2Of(a), y2Of(a)),
                (x2Of(a), y2Of(b)),
                (x1Of(b), y2Of(b)),
                (x1Of(b), y1Of(a)));
        }

        private static List<PointF> subtractTopLeft(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return figure(
                (x2Of(b), y1Of(a)),
                (x2Of(b), y2Of(b)),
                (x1Of(a), y2Of(b)),
                (x1Of(a), y2Of(a)),
                (x2Of(a), y2Of(a)),
                (x2Of(a), y1Of(a)));
        }

        private static List<PointF> subtractBottomLeft(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return figure(
                (x1Of(a), y1Of(a)),
                (x1Of(a), y1Of(b)),
                (x2Of(b), y1Of(b)),
                (x2Of(b), y2Of(a)),
                (x2Of(a), y2Of(a)),
                (x2Of(a), y1Of(a)));
        }

        private static List<PointF> figure(params (double X, double Y)[] points)
        {
            List<PointF> result = new List<PointF>(points.Length);
            foreach ((double x, double y) in points)
                result.Add(new PointF((float)x, (float)y));
            return result;
        }

        private static Rectangle2D.Double detectRectangle(List<PointF> figure)
        {
            if (figure.Count != 4)
                return null;
            float minX = Math.Min(Math.Min(figure[0].X, figure[1].X), Math.Min(figure[2].X, figure[3].X));
            float minY = Math.Min(Math.Min(figure[0].Y, figure[1].Y), Math.Min(figure[2].Y, figure[3].Y));
            float maxX = Math.Max(Math.Max(figure[0].X, figure[1].X), Math.Max(figure[2].X, figure[3].X));
            float maxY = Math.Max(Math.Max(figure[0].Y, figure[1].Y), Math.Max(figure[2].Y, figure[3].Y));
            if (near(figure[0].X, minX) && near(figure[0].Y, minY) &&
                near(figure[1].X, minX) && near(figure[1].Y, maxY) &&
                near(figure[2].X, maxX) && near(figure[2].Y, maxY) &&
                near(figure[3].X, maxX) && near(figure[3].Y, minY) &&
                maxX > minX && maxY > minY)
                return new Rectangle2D.Double(minX, minY, maxX - minX, maxY - minY);
            return null;
        }

        private static Rectangle2D.Double detectHoleRectangle(List<PointF> figure)
        {
            if (figure.Count != 4)
                return null;
            float minX = Math.Min(Math.Min(figure[0].X, figure[1].X), Math.Min(figure[2].X, figure[3].X));
            float minY = Math.Min(Math.Min(figure[0].Y, figure[1].Y), Math.Min(figure[2].Y, figure[3].Y));
            float maxX = Math.Max(Math.Max(figure[0].X, figure[1].X), Math.Max(figure[2].X, figure[3].X));
            float maxY = Math.Max(Math.Max(figure[0].Y, figure[1].Y), Math.Max(figure[2].Y, figure[3].Y));
            if (near(figure[0].X, maxX) && near(figure[0].Y, minY) &&
                near(figure[1].X, maxX) && near(figure[1].Y, maxY) &&
                near(figure[2].X, minX) && near(figure[2].Y, maxY) &&
                near(figure[3].X, minX) && near(figure[3].Y, minY) &&
                maxX > minX && maxY > minY)
                return new Rectangle2D.Double(minX, minY, maxX - minX, maxY - minY);
            return null;
        }

        private static Rectangle2D.Double cloneRectangle(Rectangle2D.Double rect)
        {
            return new Rectangle2D.Double(rect.getX(), rect.getY(), rect.getWidth(), rect.getHeight());
        }

        private static bool containsPoint(List<PointF> figure, float x, float y)
        {
            bool inside = false;
            int j = figure.Count - 1;
            for (int i = 0; i < figure.Count; i++)
            {
                PointF pi = figure[i];
                PointF pj = figure[j];
                if (((pi.Y > y) != (pj.Y > y)) &&
                    x < (pj.X - pi.X) * (y - pi.Y) / (pj.Y - pi.Y) + pi.X)
                    inside = !inside;
                j = i;
            }
            return inside;
        }

        private static bool near(double a, double b)
        {
            return Math.Abs(a - b) < Epsilon;
        }

        private static bool sameRectangle(Rectangle2D.Double a, Rectangle2D.Double b)
        {
            return near(a.getX(), b.getX()) &&
                   near(a.getY(), b.getY()) &&
                   near(a.getWidth(), b.getWidth()) &&
                   near(a.getHeight(), b.getHeight());
        }

        private static double x1Of(Rectangle2D.Double rect)
        {
            return rect.getX();
        }

        private static double y1Of(Rectangle2D.Double rect)
        {
            return rect.getY();
        }

        private static double x2Of(Rectangle2D.Double rect)
        {
            return rect.getX() + rect.getWidth();
        }

        private static double y2Of(Rectangle2D.Double rect)
        {
            return rect.getY() + rect.getHeight();
        }
    }
}
