using System;
using System.Collections.Generic;
using System.Drawing;

namespace ImageK.Java
{
    internal static class ShapeGeometryHelper
    {
        internal enum BooleanOp
        {
            Add,
            Intersect,
            Subtract,
            ExclusiveOr
        }

        private const double Eps = 1e-6;
        private const double SnapGrid = 10000.0; // 1e-4 vertex quantization for planar arrangement

        internal static bool ContainsPoint(IReadOnlyList<List<PointF>> polys, double x, double y, int windingRule)
        {
            if (polys == null || polys.Count == 0)
                return false;

            if (windingRule == PathIterator.WIND_NON_ZERO)
            {
                int winding = 0;
                foreach (List<PointF> poly in polys)
                {
                    if (poly == null || poly.Count < 3) continue;
                    int n = poly.Count;
                    for (int i = 0; i < n; i++)
                    {
                        PointF p1 = poly[i];
                        PointF p2 = poly[(i + 1) % n];
                        if (p1.Y <= y)
                        {
                            if (p2.Y > y && IsLeft(p1.X, p1.Y, p2.X, p2.Y, x, y) > 0)
                                winding++;
                        }
                        else
                        {
                            if (p2.Y <= y && IsLeft(p1.X, p1.Y, p2.X, p2.Y, x, y) < 0)
                                winding--;
                        }
                    }
                }
                return winding != 0;
            }
            else
            {
                bool inside = false;
                foreach (List<PointF> poly in polys)
                {
                    if (poly == null || poly.Count < 3) continue;
                    int n = poly.Count;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        double xi = poly[i].X, yi = poly[i].Y;
                        double xj = poly[j].X, yj = poly[j].Y;
                        if (((yi > y) != (yj > y)) &&
                            (x < (xj - xi) * (y - yi) / (yj - yi) + xi))
                        {
                            inside = !inside;
                        }
                    }
                }
                return inside;
            }
        }

        private static double IsLeft(double x0, double y0, double x1, double y1, double px, double py)
        {
            return (x1 - x0) * (py - y0) - (px - x0) * (y1 - y0);
        }

        internal static bool IntersectsRect(IReadOnlyList<List<PointF>> polys, double x, double y, double w, double h, int windingRule)
        {
            if (w <= 0 || h <= 0 || polys == null || polys.Count == 0)
                return false;

            double x2 = x + w;
            double y2 = y + h;

            if (ContainsPoint(polys, x + w * 0.5, y + h * 0.5, windingRule) ||
                ContainsPoint(polys, x + 1e-6, y + 1e-6, windingRule) ||
                ContainsPoint(polys, x2 - 1e-6, y + 1e-6, windingRule) ||
                ContainsPoint(polys, x + 1e-6, y2 - 1e-6, windingRule) ||
                ContainsPoint(polys, x2 - 1e-6, y2 - 1e-6, windingRule))
            {
                return true;
            }

            foreach (List<PointF> poly in polys)
            {
                if (poly == null || poly.Count < 2) continue;
                int n = poly.Count;
                for (int i = 0; i < n; i++)
                {
                    PointF a = poly[i];
                    if (a.X >= x && a.X <= x2 && a.Y >= y && a.Y <= y2)
                        return true;
                    PointF b = poly[(i + 1) % n];
                    if (SegmentIntersectsRect(a.X, a.Y, b.X, b.Y, x, y, x2, y2))
                        return true;
                }
            }
            return false;
        }

        internal static bool ContainsRect(IReadOnlyList<List<PointF>> polys, double x, double y, double w, double h, int windingRule)
        {
            if (w <= 0 || h <= 0 || polys == null || polys.Count == 0)
                return false;

            double x2 = x + w;
            double y2 = y + h;
            double mx = x + w * 0.5;
            double my = y + h * 0.5;

            if (!ContainsPoint(polys, mx, my, windingRule) ||
                !ContainsPoint(polys, x + 1e-6, y + 1e-6, windingRule) ||
                !ContainsPoint(polys, x2 - 1e-6, y + 1e-6, windingRule) ||
                !ContainsPoint(polys, x + 1e-6, y2 - 1e-6, windingRule) ||
                !ContainsPoint(polys, x2 - 1e-6, y2 - 1e-6, windingRule))
            {
                return false;
            }

            foreach (List<PointF> poly in polys)
            {
                if (poly == null || poly.Count < 2) continue;
                int n = poly.Count;
                for (int i = 0; i < n; i++)
                {
                    PointF a = poly[i];
                    if (a.X > x + Eps && a.X < x2 - Eps && a.Y > y + Eps && a.Y < y2 - Eps)
                        return false;
                    PointF b = poly[(i + 1) % n];
                    if (SegmentStrictlyCrossesRect(a.X, a.Y, b.X, b.Y, x, y, x2, y2))
                        return false;
                }
            }
            return true;
        }

        private static bool SegmentIntersectsRect(double ax, double ay, double bx, double by, double rx1, double ry1, double rx2, double ry2)
        {
            return SegmentsIntersect(ax, ay, bx, by, rx1, ry1, rx2, ry1) ||
                   SegmentsIntersect(ax, ay, bx, by, rx2, ry1, rx2, ry2) ||
                   SegmentsIntersect(ax, ay, bx, by, rx2, ry2, rx1, ry2) ||
                   SegmentsIntersect(ax, ay, bx, by, rx1, ry2, rx1, ry1);
        }

        private static bool SegmentStrictlyCrossesRect(double ax, double ay, double bx, double by, double rx1, double ry1, double rx2, double ry2)
        {
            double t0 = 0.0, t1 = 1.0;
            double dx = bx - ax;
            double dy = by - ay;
            if (!ClipTest(-dx, ax - rx1, ref t0, ref t1)) return false;
            if (!ClipTest(dx, rx2 - ax, ref t0, ref t1)) return false;
            if (!ClipTest(-dy, ay - ry1, ref t0, ref t1)) return false;
            if (!ClipTest(dy, ry2 - ay, ref t0, ref t1)) return false;
            double midT = 0.5 * (t0 + t1);
            double mx = ax + midT * dx;
            double my = ay + midT * dy;
            return t1 - t0 > 1e-6 && mx > rx1 + Eps && mx < rx2 - Eps && my > ry1 + Eps && my < ry2 - Eps;
        }

        private static bool ClipTest(double p, double q, ref double t0, ref double t1)
        {
            if (Math.Abs(p) < 1e-12)
                return q >= 0;
            double r = q / p;
            if (p < 0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
            return true;
        }

        private static bool SegmentsIntersect(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            double rX = bx - ax, rY = by - ay;
            double sX = dx - cx, sY = dy - cy;
            double denom = rX * sY - rY * sX;
            double qpx = cx - ax, qpy = cy - ay;
            if (Math.Abs(denom) < 1e-10)
            {
                if (Math.Abs(qpx * rY - qpy * rX) > 1e-7)
                    return false;
                double rLen2 = rX * rX + rY * rY;
                if (rLen2 < 1e-12)
                    return false;
                double t0 = (qpx * rX + qpy * rY) / rLen2;
                double t1 = t0 + (sX * rX + sY * rY) / rLen2;
                double minT = Math.Min(t0, t1);
                double maxT = Math.Max(t0, t1);
                return maxT >= -1e-6 && minT <= 1.0 + 1e-6;
            }
            double t = (qpx * sY - qpy * sX) / denom;
            double u = (qpx * rY - qpy * rX) / denom;
            return t >= -1e-6 && t <= 1.0 + 1e-6 && u >= -1e-6 && u <= 1.0 + 1e-6;
        }

        private readonly struct DPoint
        {
            public readonly double X, Y;
            public DPoint(double x, double y) { X = x; Y = y; }
        }

        private readonly struct Seg
        {
            public readonly DPoint A, B;
            public Seg(DPoint a, DPoint b) { A = a; B = b; }
        }

        private readonly struct VKey : IEquatable<VKey>
        {
            public readonly long Qx, Qy;
            public VKey(double x, double y)
            {
                Qx = (long)Math.Round(x * SnapGrid);
                Qy = (long)Math.Round(y * SnapGrid);
            }
            public bool Equals(VKey other) => Qx == other.Qx && Qy == other.Qy;
            public override bool Equals(object obj) => obj is VKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Qx, Qy);
        }

        private sealed class DirectedEdge
        {
            public DPoint From, To;
            public VKey FromKey, ToKey;
            public double Angle;
            public bool Used;
        }

        internal static List<List<PointF>> ComputeBooleanPolygons(
            IReadOnlyList<List<PointF>> polysA,
            IReadOnlyList<List<PointF>> polysB,
            BooleanOp op)
        {
            List<Seg> allSegs = new();
            ExtractSegments(polysA, allSegs);
            ExtractSegments(polysB, allSegs);
            if (allSegs.Count == 0)
                return new List<List<PointF>>();

            List<List<double>> splitParams = new(allSegs.Count);
            for (int i = 0; i < allSegs.Count; i++)
                splitParams.Add(new List<double> { 0.0, 1.0 });

            for (int i = 0; i < allSegs.Count; i++)
            {
                Seg s1 = allSegs[i];
                for (int j = i + 1; j < allSegs.Count; j++)
                {
                    Seg s2 = allSegs[j];
                    CollectSegmentSplits(s1, s2, splitParams[i], splitParams[j]);
                }
            }

            List<DirectedEdge> boundaryEdges = new();
            HashSet<(VKey, VKey)> seenUndirected = new();

            for (int i = 0; i < allSegs.Count; i++)
            {
                Seg seg = allSegs[i];
                List<double> ts = splitParams[i];
                ts.Sort();
                double dx = seg.B.X - seg.A.X;
                double dy = seg.B.Y - seg.A.Y;
                double segLen = Math.Sqrt(dx * dx + dy * dy);
                if (segLen < Eps) continue;

                double prevT = 0.0;
                for (int k = 1; k < ts.Count; k++)
                {
                    double t = ts[k];
                    if (t - prevT < 1e-6) continue;
                    DPoint p = new DPoint(seg.A.X + prevT * dx, seg.A.Y + prevT * dy);
                    DPoint q = new DPoint(seg.A.X + t * dx, seg.A.Y + t * dy);
                    prevT = t;

                    double subLen = Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
                    if (subLen < 1e-4) continue;

                    VKey kp = new VKey(p.X, p.Y);
                    VKey kq = new VKey(q.X, q.Y);
                    if (kp.Equals(kq)) continue;

                    var canonicalKey = (kp.Qx < kq.Qx || (kp.Qx == kq.Qx && kp.Qy < kq.Qy)) ? (kp, kq) : (kq, kp);
                    if (!seenUndirected.Add(canonicalKey)) continue;

                    double mx = 0.5 * (p.X + q.X);
                    double my = 0.5 * (p.Y + q.Y);
                    double nx = -(q.Y - p.Y) / subLen;
                    double ny = (q.X - p.X) / subLen;
                    double delta = Math.Min(1e-3, Math.Max(1e-5, subLen * 0.01));

                    bool leftA = ContainsPoint(polysA, mx + delta * nx, my + delta * ny, PathIterator.WIND_EVEN_ODD);
                    bool leftB = ContainsPoint(polysB, mx + delta * nx, my + delta * ny, PathIterator.WIND_EVEN_ODD);
                    bool rightA = ContainsPoint(polysA, mx - delta * nx, my - delta * ny, PathIterator.WIND_EVEN_ODD);
                    bool rightB = ContainsPoint(polysB, mx - delta * nx, my - delta * ny, PathIterator.WIND_EVEN_ODD);

                    bool outLeft = EvalOp(leftA, leftB, op);
                    bool outRight = EvalOp(rightA, rightB, op);
                    if (outLeft == outRight)
                        continue;

                    if (outLeft)
                    {
                        boundaryEdges.Add(new DirectedEdge
                        {
                            From = p,
                            To = q,
                            FromKey = kp,
                            ToKey = kq,
                            Angle = Math.Atan2(q.Y - p.Y, q.X - p.X)
                        });
                    }
                    else
                    {
                        boundaryEdges.Add(new DirectedEdge
                        {
                            From = q,
                            To = p,
                            FromKey = kq,
                            ToKey = kp,
                            Angle = Math.Atan2(p.Y - q.Y, p.X - q.X)
                        });
                    }
                }
            }

            if (boundaryEdges.Count < 3)
                return new List<List<PointF>>();

            Dictionary<VKey, List<DirectedEdge>> adj = new();
            foreach (DirectedEdge edge in boundaryEdges)
            {
                if (!adj.TryGetValue(edge.FromKey, out List<DirectedEdge> list))
                {
                    list = new List<DirectedEdge>();
                    adj[edge.FromKey] = list;
                }
                list.Add(edge);
            }

            List<List<PointF>> loops = new();
            foreach (DirectedEdge start in boundaryEdges)
            {
                if (start.Used) continue;
                List<DPoint> ring = new();
                DirectedEdge curr = start;
                int guard = boundaryEdges.Count + 2;
                bool closed = false;
                while (curr != null && !curr.Used && guard-- > 0)
                {
                    curr.Used = true;
                    ring.Add(curr.From);
                    if (curr.ToKey.Equals(start.FromKey))
                    {
                        closed = true;
                        break;
                    }
                    curr = PickNextEdge(adj, curr);
                }

                if (closed && ring.Count >= 3)
                {
                    List<PointF> simplified = SimplifyCollinear(ring);
                    if (simplified.Count >= 3 && Math.Abs(SignedArea(simplified)) > 1e-4)
                        loops.Add(simplified);
                }
            }

            return loops;
        }

        private static bool EvalOp(bool a, bool b, BooleanOp op)
        {
            return op switch
            {
                BooleanOp.Add => a || b,
                BooleanOp.Intersect => a && b,
                BooleanOp.Subtract => a && !b,
                BooleanOp.ExclusiveOr => a ^ b,
                _ => false
            };
        }

        private static void ExtractSegments(IReadOnlyList<List<PointF>> polys, List<Seg> dest)
        {
            if (polys == null) return;
            foreach (List<PointF> poly in polys)
            {
                if (poly == null || poly.Count < 3) continue;
                int n = poly.Count;
                for (int i = 0; i < n; i++)
                {
                    PointF a = poly[i];
                    PointF b = poly[(i + 1) % n];
                    if (Math.Abs(a.X - b.X) > Eps || Math.Abs(a.Y - b.Y) > Eps)
                        dest.Add(new Seg(new DPoint(a.X, a.Y), new DPoint(b.X, b.Y)));
                }
            }
        }

        private static void CollectSegmentSplits(Seg s1, Seg s2, List<double> t1List, List<double> t2List)
        {
            double minX1 = Math.Min(s1.A.X, s1.B.X) - Eps, maxX1 = Math.Max(s1.A.X, s1.B.X) + Eps;
            double minY1 = Math.Min(s1.A.Y, s1.B.Y) - Eps, maxY1 = Math.Max(s1.A.Y, s1.B.Y) + Eps;
            double minX2 = Math.Min(s2.A.X, s2.B.X) - Eps, maxX2 = Math.Max(s2.A.X, s2.B.X) + Eps;
            double minY2 = Math.Min(s2.A.Y, s2.B.Y) - Eps, maxY2 = Math.Max(s2.A.Y, s2.B.Y) + Eps;
            if (maxX1 < minX2 || maxX2 < minX1 || maxY1 < minY2 || maxY2 < minY1)
                return;

            double rX = s1.B.X - s1.A.X, rY = s1.B.Y - s1.A.Y;
            double sX = s2.B.X - s2.A.X, sY = s2.B.Y - s2.A.Y;
            double denom = rX * sY - rY * sX;
            double qpx = s2.A.X - s1.A.X, qpy = s2.A.Y - s1.A.Y;

            if (Math.Abs(denom) < 1e-9)
            {
                double rLen2 = rX * rX + rY * rY;
                double sLen2 = sX * sX + sY * sY;
                if (rLen2 < 1e-12 || sLen2 < 1e-12) return;
                double cross = Math.Abs(qpx * rY - qpy * rX) / Math.Sqrt(rLen2);
                if (cross > 1e-5) return;

                double tA = ((s2.A.X - s1.A.X) * rX + (s2.A.Y - s1.A.Y) * rY) / rLen2;
                double tB = ((s2.B.X - s1.A.X) * rX + (s2.B.Y - s1.A.Y) * rY) / rLen2;
                if (tA > Eps && tA < 1.0 - Eps) t1List.Add(tA);
                if (tB > Eps && tB < 1.0 - Eps) t1List.Add(tB);

                double uA = ((s1.A.X - s2.A.X) * sX + (s1.A.Y - s2.A.Y) * sY) / sLen2;
                double uB = ((s1.B.X - s2.A.X) * sX + (s1.B.Y - s2.A.Y) * sY) / sLen2;
                if (uA > Eps && uA < 1.0 - Eps) t2List.Add(uA);
                if (uB > Eps && uB < 1.0 - Eps) t2List.Add(uB);
                return;
            }

            double t = (qpx * sY - qpy * sX) / denom;
            double u = (qpx * rY - qpy * rX) / denom;
            if (t >= -1e-6 && t <= 1.0 + 1e-6 && u >= -1e-6 && u <= 1.0 + 1e-6)
            {
                double clampedT = Math.Clamp(t, 0.0, 1.0);
                double clampedU = Math.Clamp(u, 0.0, 1.0);
                if (clampedT > 1e-6 && clampedT < 1.0 - 1e-6) t1List.Add(clampedT);
                if (clampedU > 1e-6 && clampedU < 1.0 - 1e-6) t2List.Add(clampedU);
            }
        }

        private static DirectedEdge PickNextEdge(Dictionary<VKey, List<DirectedEdge>> adj, DirectedEdge curr)
        {
            if (!adj.TryGetValue(curr.ToKey, out List<DirectedEdge> candidates))
                return null;
            DirectedEdge best = null;
            double bestTurn = double.PositiveInfinity;
            double inRevAngle = curr.Angle + Math.PI;
            foreach (DirectedEdge cand in candidates)
            {
                if (cand.Used) continue;
                double diff = NormalizeAngle(inRevAngle - cand.Angle);
                if (diff < bestTurn)
                {
                    bestTurn = diff;
                    best = cand;
                }
            }
            return best;
        }

        private static double NormalizeAngle(double a)
        {
            const double TwoPi = 2.0 * Math.PI;
            a %= TwoPi;
            if (a <= 0) a += TwoPi;
            return a;
        }

        private static List<PointF> SimplifyCollinear(List<DPoint> ring)
        {
            List<PointF> pts = new(ring.Count);
            int n = ring.Count;
            for (int i = 0; i < n; i++)
            {
                DPoint prev = ring[(i - 1 + n) % n];
                DPoint cur = ring[i];
                DPoint next = ring[(i + 1) % n];
                double dx1 = cur.X - prev.X, dy1 = cur.Y - prev.Y;
                double dx2 = next.X - cur.X, dy2 = next.Y - cur.Y;
                double len1 = Math.Sqrt(dx1 * dx1 + dy1 * dy1);
                double len2 = Math.Sqrt(dx2 * dx2 + dy2 * dy2);
                if (len1 < Eps || len2 < Eps)
                    continue;
                double cross = Math.Abs(dx1 * dy2 - dy1 * dx2) / (len1 * len2);
                double dot = (dx1 * dx2 + dy1 * dy2) / (len1 * len2);
                if (cross < 1e-4 && dot > 0)
                    continue;
                pts.Add(new PointF((float)Math.Round(cur.X, 4), (float)Math.Round(cur.Y, 4)));
            }
            return pts;
        }

        private static double SignedArea(List<PointF> poly)
        {
            double sum = 0.0;
            for (int i = 0; i < poly.Count; i++)
            {
                PointF a = poly[i];
                PointF b = poly[(i + 1) % poly.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return 0.5 * sum;
        }
    }
}
