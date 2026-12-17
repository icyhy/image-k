namespace ImageK.Java
{
    public class FlatteningPathIterator : PathIterator
    {
        private readonly List<PathSegment> segments = new();
        private int index;

        public FlatteningPathIterator(PathIterator source, double flatness)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            Flatten(source, Math.Max(flatness, 0.001));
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

        private void Flatten(PathIterator source, double flatness)
        {
            float[] coords = new float[6];
            float currentX = 0f;
            float currentY = 0f;
            float moveX = 0f;
            float moveY = 0f;
            bool hasCurrentPoint = false;
            while (!source.isDone())
            {
                int type = source.currentSegment(coords);
                switch (type)
                {
                    case PathIterator.SEG_MOVETO:
                        AddSegment(type, coords, 2);
                        currentX = moveX = coords[0];
                        currentY = moveY = coords[1];
                        hasCurrentPoint = true;
                        break;
                    case PathIterator.SEG_LINETO:
                        AddSegment(type, coords, 2);
                        currentX = coords[0];
                        currentY = coords[1];
                        hasCurrentPoint = true;
                        break;
                    case PathIterator.SEG_QUADTO:
                        if (!hasCurrentPoint)
                            throw new InvalidOperationException("SEG_QUADTO requires a current point.");
                        FlattenQuadratic(
                            currentX,
                            currentY,
                            coords[0],
                            coords[1],
                            coords[2],
                            coords[3],
                            flatness);
                        currentX = coords[2];
                        currentY = coords[3];
                        break;
                    case PathIterator.SEG_CUBICTO:
                        if (!hasCurrentPoint)
                            throw new InvalidOperationException("SEG_CUBICTO requires a current point.");
                        FlattenCubic(
                            currentX,
                            currentY,
                            coords[0],
                            coords[1],
                            coords[2],
                            coords[3],
                            coords[4],
                            coords[5],
                            flatness);
                        currentX = coords[4];
                        currentY = coords[5];
                        break;
                    case PathIterator.SEG_CLOSE:
                        segments.Add(new PathSegment(type, Array.Empty<float>()));
                        currentX = moveX;
                        currentY = moveY;
                        hasCurrentPoint = false;
                        break;
                    default:
                        throw new InvalidOperationException($"Invalid segment type: {type}");
                }
                source.next();
            }
        }

        private void AddSegment(int type, float[] coords, int coordinateCount)
        {
            float[] segmentCoords = new float[coordinateCount];
            Array.Copy(coords, segmentCoords, coordinateCount);
            segments.Add(new PathSegment(type, segmentCoords));
        }

        private void FlattenQuadratic(
            float x0,
            float y0,
            float cx,
            float cy,
            float x1,
            float y1,
            double flatness)
        {
            double deviation = DistancePointToSegment(cx, cy, x0, y0, x1, y1);
            if (deviation <= flatness)
            {
                segments.Add(new PathSegment(PathIterator.SEG_LINETO, new[] { x1, y1 }));
                return;
            }

            float x01 = (x0 + cx) / 2f;
            float y01 = (y0 + cy) / 2f;
            float x12 = (cx + x1) / 2f;
            float y12 = (cy + y1) / 2f;
            float x012 = (x01 + x12) / 2f;
            float y012 = (y01 + y12) / 2f;
            FlattenQuadratic(x0, y0, x01, y01, x012, y012, flatness);
            FlattenQuadratic(x012, y012, x12, y12, x1, y1, flatness);
        }

        private void FlattenCubic(
            float x0,
            float y0,
            float cx1,
            float cy1,
            float cx2,
            float cy2,
            float x1,
            float y1,
            double flatness)
        {
            double deviation = Math.Max(
                DistancePointToSegment(cx1, cy1, x0, y0, x1, y1),
                DistancePointToSegment(cx2, cy2, x0, y0, x1, y1));
            if (deviation <= flatness)
            {
                segments.Add(new PathSegment(PathIterator.SEG_LINETO, new[] { x1, y1 }));
                return;
            }

            float x01 = (x0 + cx1) / 2f;
            float y01 = (y0 + cy1) / 2f;
            float x12 = (cx1 + cx2) / 2f;
            float y12 = (cy1 + cy2) / 2f;
            float x23 = (cx2 + x1) / 2f;
            float y23 = (cy2 + y1) / 2f;
            float x012 = (x01 + x12) / 2f;
            float y012 = (y01 + y12) / 2f;
            float x123 = (x12 + x23) / 2f;
            float y123 = (y12 + y23) / 2f;
            float x0123 = (x012 + x123) / 2f;
            float y0123 = (y012 + y123) / 2f;

            FlattenCubic(x0, y0, x01, y01, x012, y012, x0123, y0123, flatness);
            FlattenCubic(x0123, y0123, x123, y123, x23, y23, x1, y1, flatness);
        }

        private static double DistancePointToSegment(float px, float py, float x0, float y0, float x1, float y1)
        {
            double dx = x1 - x0;
            double dy = y1 - y0;
            if (dx == 0.0 && dy == 0.0)
            {
                double pointDx = px - x0;
                double pointDy = py - y0;
                return Math.Sqrt(pointDx * pointDx + pointDy * pointDy);
            }
            double t = ((px - x0) * dx + (py - y0) * dy) / (dx * dx + dy * dy);
            t = Math.Max(0.0, Math.Min(1.0, t));
            double closestX = x0 + t * dx;
            double closestY = y0 + t * dy;
            double distanceX = px - closestX;
            double distanceY = py - closestY;
            return Math.Sqrt(distanceX * distanceX + distanceY * distanceY);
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
    }
}
