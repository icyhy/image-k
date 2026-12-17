#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/23 9:49:27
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
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ImageK.Java
{
    public class BasicStroke : Stroke
    {
        public const int JOIN_MITER = 0;
        public const int JOIN_ROUND = 1;
        public const int JOIN_BEVEL = 2;

        public const int CAP_BUTT = 0;
        public const int CAP_ROUND = 1;
        public const int CAP_SQUARE = 2;

        private readonly float width = 1.0f;
        private readonly int cap = CAP_SQUARE;
        private readonly int join = JOIN_MITER;
        private readonly float miterlimit = 10.0f;
        private readonly float[] dash;
        private readonly float dashPhase;

        public BasicStroke()
        {
        }

        public BasicStroke(float width) : this(width, CAP_SQUARE, JOIN_MITER, 10.0f, null, 0.0f)
        {
        }

        public BasicStroke(float width, int cap, int join) : this(width, cap, join, 10.0f, null, 0.0f)
        {
        }

        public BasicStroke(float width, int cap, int join, float miterlimit) : this(width, cap, join, miterlimit, null, 0.0f)
        {
        }

        public BasicStroke(float width, int cap, int join, float miterlimit, float[] dash, float dash_phase)
        {
            this.width = width;
            this.cap = cap;
            this.join = join;
            this.miterlimit = miterlimit;
            this.dash = dash;
            this.dashPhase = dash_phase;
        }

        public float getLineWidth()
        {
            return width;
        }

        public int getEndCap()
        {
            return cap;
        }

        public int getLineJoin()
        {
            return join;
        }

        public float getMiterLimit()
        {
            return miterlimit;
        }

        public float[] getDashArray()
        {
            return dash != null ? (float[])dash.Clone() : null;
        }

        public float getDashPhase()
        {
            return dashPhase;
        }

        public Shape createStrokedShape(Shape p)
        {
            if (p == null)
                return new GeneralPath();

            GeneralPath result = new GeneralPath(GeneralPath.WIND_NON_ZERO);
            float halfW = Math.Max(0.25f, width * 0.5f);
            PathIterator iter = new FlatteningPathIterator(p.getPathIterator(), 0.25);
            float[] coords = new float[6];
            List<PointF> current = null;
            bool currentClosed = false;

            while (!iter.isDone())
            {
                int type = iter.currentSegment(coords);
                if (type == PathIterator.SEG_MOVETO)
                {
                    if (current != null && current.Count > 0)
                        AppendStrokedSubpath(result, current, currentClosed, halfW);
                    current = new List<PointF> { new PointF(coords[0], coords[1]) };
                    currentClosed = false;
                }
                else if (type == PathIterator.SEG_LINETO)
                {
                    current ??= new List<PointF>();
                    PointF pt = new PointF(coords[0], coords[1]);
                    if (current.Count == 0 || Dist(current[current.Count - 1], pt) > 1e-4)
                        current.Add(pt);
                }
                else if (type == PathIterator.SEG_CLOSE)
                {
                    currentClosed = true;
                    if (current != null && current.Count > 0)
                    {
                        AppendStrokedSubpath(result, current, true, halfW);
                        current = null;
                    }
                }
                iter.next();
            }

            if (current != null && current.Count > 0)
                AppendStrokedSubpath(result, current, currentClosed, halfW);

            return result;
        }

        private void AppendStrokedSubpath(GeneralPath result, List<PointF> pts, bool closed, float halfW)
        {
            if (pts.Count == 0) return;
            if (pts.Count == 1)
            {
                PointF c = pts[0];
                result.moveTo(c.X - halfW, c.Y - halfW);
                result.lineTo(c.X + halfW, c.Y - halfW);
                result.lineTo(c.X + halfW, c.Y + halfW);
                result.lineTo(c.X - halfW, c.Y + halfW);
                result.closePath();
                return;
            }

            if (closed && pts.Count >= 3 && Dist(pts[0], pts[pts.Count - 1]) < 1e-4)
                pts.RemoveAt(pts.Count - 1);
            if (pts.Count < 2)
                return;

            if (!closed)
            {
                List<PointF> leftSide = new List<PointF>(pts.Count + 2);
                List<PointF> rightSide = new List<PointF>(pts.Count + 2);
                PointF startDir = UnitDir(pts[0], pts[1]);
                PointF startBase = cap == CAP_SQUARE
                    ? new PointF(pts[0].X - startDir.X * halfW, pts[0].Y - startDir.Y * halfW)
                    : pts[0];
                leftSide.Add(new PointF(startBase.X - startDir.Y * halfW, startBase.Y + startDir.X * halfW));
                rightSide.Add(new PointF(startBase.X + startDir.Y * halfW, startBase.Y - startDir.X * halfW));

                for (int i = 1; i < pts.Count - 1; i++)
                {
                    PointF d0 = UnitDir(pts[i - 1], pts[i]);
                    PointF d1 = UnitDir(pts[i], pts[i + 1]);
                    PointF n0 = new PointF(-d0.Y, d0.X);
                    PointF n1 = new PointF(-d1.Y, d1.X);
                    leftSide.Add(ComputeMiterOffset(pts[i], n0, n1, halfW));
                    rightSide.Add(ComputeMiterOffset(pts[i], new PointF(-n0.X, -n0.Y), new PointF(-n1.X, -n1.Y), halfW));
                }

                PointF endDir = UnitDir(pts[pts.Count - 2], pts[pts.Count - 1]);
                PointF endBase = cap == CAP_SQUARE
                    ? new PointF(pts[pts.Count - 1].X + endDir.X * halfW, pts[pts.Count - 1].Y + endDir.Y * halfW)
                    : pts[pts.Count - 1];
                leftSide.Add(new PointF(endBase.X - endDir.Y * halfW, endBase.Y + endDir.X * halfW));
                rightSide.Add(new PointF(endBase.X + endDir.Y * halfW, endBase.Y - endDir.X * halfW));

                result.moveTo(leftSide[0].X, leftSide[0].Y);
                for (int i = 1; i < leftSide.Count; i++)
                    result.lineTo(leftSide[i].X, leftSide[i].Y);
                for (int i = rightSide.Count - 1; i >= 0; i--)
                    result.lineTo(rightSide[i].X, rightSide[i].Y);
                result.closePath();
            }
            else
            {
                int n = pts.Count;
                List<PointF> outer = new List<PointF>(n);
                List<PointF> inner = new List<PointF>(n);
                for (int i = 0; i < n; i++)
                {
                    PointF prev = pts[(i - 1 + n) % n];
                    PointF curr = pts[i];
                    PointF next = pts[(i + 1) % n];
                    PointF d0 = UnitDir(prev, curr);
                    PointF d1 = UnitDir(curr, next);
                    PointF n0 = new PointF(-d0.Y, d0.X);
                    PointF n1 = new PointF(-d1.Y, d1.X);
                    outer.Add(ComputeMiterOffset(curr, n0, n1, halfW));
                    inner.Add(ComputeMiterOffset(curr, new PointF(-n0.X, -n0.Y), new PointF(-n1.X, -n1.Y), halfW));
                }

                result.moveTo(outer[0].X, outer[0].Y);
                for (int i = 1; i < outer.Count; i++)
                    result.lineTo(outer[i].X, outer[i].Y);
                result.closePath();

                result.moveTo(inner[inner.Count - 1].X, inner[inner.Count - 1].Y);
                for (int i = inner.Count - 2; i >= 0; i--)
                    result.lineTo(inner[i].X, inner[i].Y);
                result.closePath();
            }
        }

        private PointF ComputeMiterOffset(PointF pt, PointF n0, PointF n1, float halfW)
        {
            double nx = n0.X + n1.X;
            double ny = n0.Y + n1.Y;
            double len2 = nx * nx + ny * ny;
            if (len2 < 1e-6)
                return new PointF(pt.X + n0.X * halfW, pt.Y + n0.Y * halfW);
            double scale = 2.0 * halfW / len2;
            double miterRatio = Math.Sqrt(len2) > 1e-6 ? 2.0 / Math.Sqrt(len2) : miterlimit;
            if (join == JOIN_BEVEL || miterRatio > miterlimit)
            {
                double len = Math.Sqrt(len2);
                return new PointF((float)(pt.X + nx / len * halfW), (float)(pt.Y + ny / len * halfW));
            }
            return new PointF((float)(pt.X + nx * scale * 0.5), (float)(pt.Y + ny * scale * 0.5));
        }

        private static PointF UnitDir(PointF a, PointF b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-9) return new PointF(1f, 0f);
            return new PointF((float)(dx / len), (float)(dy / len));
        }

        private static double Dist(PointF a, PointF b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
