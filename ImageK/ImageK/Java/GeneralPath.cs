using System.Drawing;

namespace ImageK.Java
{
    public class GeneralPath : Shape
    {
        public const int WIND_EVEN_ODD = PathIterator.WIND_EVEN_ODD;
        public const int WIND_NON_ZERO = PathIterator.WIND_NON_ZERO;

        private readonly int windingRule;
        private readonly List<PathSegment> segments = new();

        public GeneralPath() : this(WIND_NON_ZERO)
        {
        }

        public GeneralPath(int rule)
        {
            windingRule = rule;
        }

        public GeneralPath(int rule, int initialCapacity) : this(rule)
        {
        }

        public GeneralPath(GeneralPath source)
        {
            windingRule = source.windingRule;
            segments.AddRange(source.segments);
        }

        public void moveTo(float x, float y)
        {
            segments.Add(new PathSegment(PathIterator.SEG_MOVETO, new[] { x, y }));
        }

        public void lineTo(float x, float y)
        {
            segments.Add(new PathSegment(PathIterator.SEG_LINETO, new[] { x, y }));
        }

        public void quadTo(float x1, float y1, float x2, float y2)
        {
            segments.Add(new PathSegment(PathIterator.SEG_QUADTO, new[] { x1, y1, x2, y2 }));
        }

        public void curveTo(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            segments.Add(new PathSegment(PathIterator.SEG_CUBICTO, new[] { x1, y1, x2, y2, x3, y3 }));
        }

        public void closePath()
        {
            segments.Add(new PathSegment(PathIterator.SEG_CLOSE, Array.Empty<float>()));
        }

        public void append(Polygon p, bool connect)
        {
            if (p == null || p.npoints == 0)
                return;
            if (connect && segments.Count > 0)
                lineTo(p.xpoints[0], p.ypoints[0]);
            else
                moveTo(p.xpoints[0], p.ypoints[0]);
            for (int i = 1; i < p.npoints; i++)
                lineTo(p.xpoints[i], p.ypoints[i]);
            closePath();
        }

        public GeneralPath createTranslated(float dx, float dy)
        {
            GeneralPath translated = new GeneralPath(windingRule, segments.Count);
            foreach (PathSegment segment in segments)
            {
                float[] coords = (float[])segment.Coords.Clone();
                for (int i = 0; i + 1 < coords.Length; i += 2)
                {
                    coords[i] += dx;
                    coords[i + 1] += dy;
                }
                translated.segments.Add(new PathSegment(segment.Type, coords));
            }
            return translated;
        }

        public PathIterator getPathIterator()
        {
            return new GeneralPathIterator(segments);
        }

        public PathIterator getPathIterator(double flatness)
        {
            return new FlatteningPathIterator(getPathIterator(), flatness);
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
            foreach (PathSegment segment in segments)
            {
                for (int i = 0; i + 1 < segment.Coords.Length; i += 2)
                {
                    float x = segment.Coords[i];
                    float y = segment.Coords[i + 1];
                    if (!anyPoint)
                    {
                        minX = maxX = x;
                        minY = maxY = y;
                        anyPoint = true;
                    }
                    else
                    {
                        minX = Math.Min(minX, x);
                        minY = Math.Min(minY, y);
                        maxX = Math.Max(maxX, x);
                        maxY = Math.Max(maxY, y);
                    }
                }
            }
            return anyPoint ? new RectangleF(minX, minY, maxX - minX, maxY - minY) : RectangleF.Empty;
        }

        public bool contains(double x, double y)
        {
            throw new NotImplementedException();
        }

        public bool contains(PointF p)
        {
            return contains(p.X, p.Y);
        }

        public bool intersects(double x, double y, double w, double h)
        {
            throw new NotImplementedException();
        }

        public bool intersects(Rectangle2D r)
        {
            return intersects(r.getX(), r.getY(), r.getWidth(), r.getHeight());
        }

        public bool contains(double x, double y, double w, double h)
        {
            throw new NotImplementedException();
        }

        private readonly struct PathSegment
        {
            public PathSegment(int type, float[] coords)
            {
                Type = type;
                Coords = coords;
            }

            public int Type { get; }
            public float[] Coords { get; }
        }

        private class GeneralPathIterator : PathIterator
        {
            private readonly IReadOnlyList<PathSegment> segments;
            private int index;

            public GeneralPathIterator(IReadOnlyList<PathSegment> segments)
            {
                this.segments = segments;
            }

            public bool isDone()
            {
                return index >= segments.Count;
            }

            public void next()
            {
                index++;
            }

            public int currentSegment(float[] coords)
            {
                PathSegment segment = segments[index];
                Array.Copy(segment.Coords, coords, segment.Coords.Length);
                return segment.Type;
            }
        }
    }
}
