using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ImageK.Java;
using ImageK.Process;

namespace ImageK.Gui
{
    /// <summary>
    /// This is an Roi subclass for creating and displaying arrows.
    /// </summary>
    public class Arrow : Line
    {
        public const int FILLED = 0;
        public const int NOTCHED = 1;
        public const int OPEN = 2;
        public const int HEADLESS = 3;
        public const int BAR = 4;

        public static readonly string[] styles = { "Filled", "Notched", "Open", "Headless", "Bar" };

        public const string STYLE_KEY = "arrow.style";
        public const string WIDTH_KEY = "arrow.width";
        public const string SIZE_KEY = "arrow.size";
        public const string DOUBLE_HEADED_KEY = "arrow.double";
        public const string OUTLINE_KEY = "arrow.outline";

        private static int defaultStyle = (int)Prefs.get(STYLE_KEY, FILLED);
        private static float defaultWidth = (float)Prefs.get(WIDTH_KEY, 2.0);
        private static double defaultHeadSize = Prefs.get(SIZE_KEY, 10.0);
        private static bool defaultDoubleHeaded = Prefs.get(DOUBLE_HEADED_KEY, false);
        private static bool defaultOutline = Prefs.get(OUTLINE_KEY, false);

        private int style;
        private double headSize;
        private bool doubleHeaded;
        private bool outline;
        private readonly float[] points = new float[2 * 7];
        private GeneralPath path = new GeneralPath();

        static Arrow()
        {
            defaultStyle = (int)Prefs.get(STYLE_KEY, FILLED);
            if (defaultStyle < FILLED || defaultStyle > BAR)
                defaultStyle = FILLED;
            defaultWidth = (float)Prefs.get(WIDTH_KEY, 2.0);
            if (defaultWidth < 1f) defaultWidth = 1f;
            defaultHeadSize = Prefs.get(SIZE_KEY, 10.0);
            if (defaultHeadSize < 0.0 || defaultHeadSize > 30.0) defaultHeadSize = 10.0;
            defaultDoubleHeaded = Prefs.get(DOUBLE_HEADED_KEY, false);
            defaultOutline = Prefs.get(OUTLINE_KEY, false);
        }

        public Arrow(double ox1, double oy1, double ox2, double oy2) : base(ox1, oy1, ox2, oy2)
        {
            setStrokeWidth(defaultWidth);
            style = defaultStyle;
            headSize = defaultHeadSize;
            doubleHeaded = defaultDoubleHeaded;
            outline = defaultOutline;
            setStrokeColor(ToolBar.getForegroundColor());
        }

        public Arrow(int sx, int sy, ImagePlus imp) : base(sx, sy, imp)
        {
            setStrokeWidth(defaultWidth);
            style = defaultStyle;
            headSize = defaultHeadSize;
            doubleHeaded = defaultDoubleHeaded;
            outline = defaultOutline;
            setStrokeColor(ToolBar.getForegroundColor());
        }

        private void calculatePoints()
        {
            double tip = outline ? Math.Max(1.0, getStrokeWidth()) : 0.0;
            double barb = 1.0;
            double length = Math.Sqrt((x2d - x1d) * (x2d - x1d) + (y2d - y1d) * (y2d - y1d));
            if (length == 0.0)
            {
                for (int i = 0; i < points.Length; i += 2)
                {
                    points[i] = (float)x1d;
                    points[i + 1] = (float)y1d;
                }
                return;
            }
            double ux = (x2d - x1d) / length;
            double uy = (y2d - y1d) / length;
            double px = -uy;
            double py = ux;

            double width = getStrokeWidth();
            if (width < 1.0) width = 1.0;
            double headLength = (headSize / 10.0) * (6.0 + 3.0 * width);
            if (style == BAR)
                headLength *= 0.6;
            double halfBase = headLength * 0.45;
            double notchDepth = style == NOTCHED ? headLength * 0.25 : 0.0;

            double tipX = x2d;
            double tipY = y2d;
            double baseX = tipX - ux * headLength;
            double baseY = tipY - uy * headLength;
            double shaftEndX = (style == FILLED || style == NOTCHED) ? tipX - ux * Math.Max(0.0, headLength - notchDepth) : tipX;
            double shaftEndY = (style == FILLED || style == NOTCHED) ? tipY - uy * Math.Max(0.0, headLength - notchDepth) : tipY;
            if (style == HEADLESS)
            {
                shaftEndX = tipX;
                shaftEndY = tipY;
            }
            double shaftStartX = x1d;
            double shaftStartY = y1d;
            if (doubleHeaded && (style == FILLED || style == NOTCHED))
            {
                shaftStartX = x1d + ux * Math.Max(0.0, headLength - notchDepth);
                shaftStartY = y1d + uy * Math.Max(0.0, headLength - notchDepth);
            }

            // [0]=shaftStart, [1]=shaftEnd, [2]=tip, [3]=leftWing, [4]=notch/baseCenter, [5]=rightWing, [6]=tip
            points[0] = (float)shaftStartX;
            points[1] = (float)shaftStartY;
            points[2] = (float)shaftEndX;
            points[3] = (float)shaftEndY;
            points[4] = (float)tipX;
            points[5] = (float)tipY;
            points[6] = (float)(baseX + px * halfBase * barb);
            points[7] = (float)(baseY + py * halfBase * barb);
            points[8] = (float)(tipX - ux * Math.Max(0.0, headLength - notchDepth));
            points[9] = (float)(tipY - uy * Math.Max(0.0, headLength - notchDepth));
            points[10] = (float)(baseX - px * halfBase * barb);
            points[11] = (float)(baseY - py * halfBase * barb);
            points[12] = (float)(baseX + px * tip * 0);
            points[13] = (float)(baseY + py * tip * 0);
        }

        private void calculateTailPoints(float[] tail)
        {
            double length = Math.Sqrt((x2d - x1d) * (x2d - x1d) + (y2d - y1d) * (y2d - y1d));
            if (length == 0.0)
            {
                for (int i = 0; i < tail.Length; i += 2)
                {
                    tail[i] = (float)x1d;
                    tail[i + 1] = (float)y1d;
                }
                return;
            }
            double ux = (x1d - x2d) / length;
            double uy = (y1d - y2d) / length;
            double px = -uy;
            double py = ux;
            double width = Math.Max(1.0, getStrokeWidth());
            double headLength = (headSize / 10.0) * (6.0 + 3.0 * width);
            if (style == BAR) headLength *= 0.6;
            double halfBase = headLength * 0.45;
            double notchDepth = style == NOTCHED ? headLength * 0.25 : 0.0;
            double baseX = x1d - ux * headLength;
            double baseY = y1d - uy * headLength;

            tail[0] = (float)x1d;
            tail[1] = (float)y1d;
            tail[2] = (float)(baseX + px * halfBase);
            tail[3] = (float)(baseY + py * halfBase);
            tail[4] = (float)(x1d - ux * Math.Max(0.0, headLength - notchDepth));
            tail[5] = (float)(y1d - uy * Math.Max(0.0, headLength - notchDepth));
            tail[6] = (float)(baseX - px * halfBase);
            tail[7] = (float)(baseY - py * halfBase);
        }

        public GeneralPath getPath()
        {
            calculatePoints();
            path = new GeneralPath();
            path.moveTo(points[0], points[1]);
            path.lineTo(points[2], points[3]);
            if (style == FILLED || style == NOTCHED)
            {
                path.moveTo(points[4], points[5]);
                path.lineTo(points[6], points[7]);
                path.lineTo(points[8], points[9]);
                path.lineTo(points[10], points[11]);
                path.closePath();
                if (doubleHeaded)
                {
                    float[] tail = new float[8];
                    calculateTailPoints(tail);
                    path.moveTo(tail[0], tail[1]);
                    path.lineTo(tail[2], tail[3]);
                    path.lineTo(tail[4], tail[5]);
                    path.lineTo(tail[6], tail[7]);
                    path.closePath();
                }
            }
            else if (style == OPEN)
            {
                path.moveTo(points[6], points[7]);
                path.lineTo(points[4], points[5]);
                path.lineTo(points[10], points[11]);
                if (doubleHeaded)
                {
                    float[] tail = new float[8];
                    calculateTailPoints(tail);
                    path.moveTo(tail[2], tail[3]);
                    path.lineTo(tail[0], tail[1]);
                    path.lineTo(tail[6], tail[7]);
                }
            }
            else if (style == BAR)
            {
                double length = Math.Sqrt((x2d - x1d) * (x2d - x1d) + (y2d - y1d) * (y2d - y1d));
                if (length > 0.0)
                {
                    double px = -(y2d - y1d) / length;
                    double py = (x2d - x1d) / length;
                    double width = Math.Max(1.0, getStrokeWidth());
                    double barHalf = (headSize / 10.0) * (6.0 + 3.0 * width) * 0.4;
                    path.moveTo((float)(x2d + px * barHalf), (float)(y2d + py * barHalf));
                    path.lineTo((float)(x2d - px * barHalf), (float)(y2d - py * barHalf));
                    if (doubleHeaded)
                    {
                        path.moveTo((float)(x1d + px * barHalf), (float)(y1d + py * barHalf));
                        path.lineTo((float)(x1d - px * barHalf), (float)(y1d - py * barHalf));
                    }
                }
            }
            return path;
        }

        // shortcut: uses GDI+ GraphicsPath.Widen instead of Java BasicStroke.createStrokedShape; upgrade when BasicStroke.createStrokedShape is ported
        private static void appendWidenedLine(GeneralPath target, PointF p1, PointF p2, float width)
        {
            using GraphicsPath gp = new GraphicsPath();
            gp.AddLine(p1, p2);
            using Pen pen = new Pen(Color.Black, Math.Max(1.0f, width));
            pen.StartCap = LineCap.Flat;
            pen.EndCap = LineCap.Flat;
            pen.LineJoin = LineJoin.Miter;
            gp.Widen(pen);
            appendGraphicsPath(target, gp);
        }

        private static void appendGraphicsPath(GeneralPath target, GraphicsPath gp)
        {
            PointF[] pts = gp.PathPoints;
            byte[] types = gp.PathTypes;
            for (int i = 0; i < pts.Length; i++)
            {
                byte t = (byte)(types[i] & 0x07);
                if (t == 0)
                    target.moveTo(pts[i].X, pts[i].Y);
                else
                    target.lineTo(pts[i].X, pts[i].Y);
                if ((types[i] & (byte)PathPointType.CloseSubpath) != 0)
                    target.closePath();
            }
        }

        public ShapeRoi getShapeRoi()
        {
            calculatePoints();
            float w = Math.Max(1.0f, (float)getStrokeWidth());
            GeneralPath combined = new GeneralPath();
            appendWidenedLine(
                combined,
                new PointF(points[0], points[1]),
                new PointF(points[2], points[3]),
                w);

            if (style == FILLED || style == NOTCHED)
            {
                combined.moveTo(points[4], points[5]);
                combined.lineTo(points[6], points[7]);
                combined.lineTo(points[8], points[9]);
                combined.lineTo(points[10], points[11]);
                combined.closePath();

                if (doubleHeaded)
                {
                    float[] tail = new float[8];
                    calculateTailPoints(tail);
                    combined.moveTo(tail[0], tail[1]);
                    combined.lineTo(tail[2], tail[3]);
                    combined.lineTo(tail[4], tail[5]);
                    combined.lineTo(tail[6], tail[7]);
                    combined.closePath();
                }
            }
            else if (style == OPEN)
            {
                appendWidenedLine(combined, new PointF(points[6], points[7]), new PointF(points[4], points[5]), w);
                appendWidenedLine(combined, new PointF(points[4], points[5]), new PointF(points[10], points[11]), w);
                if (doubleHeaded)
                {
                    float[] tail = new float[8];
                    calculateTailPoints(tail);
                    appendWidenedLine(combined, new PointF(tail[2], tail[3]), new PointF(tail[0], tail[1]), w);
                    appendWidenedLine(combined, new PointF(tail[0], tail[1]), new PointF(tail[6], tail[7]), w);
                }
            }
            else if (style == BAR)
            {
                double length = Math.Sqrt((x2d - x1d) * (x2d - x1d) + (y2d - y1d) * (y2d - y1d));
                if (length > 0.0)
                {
                    double px = -(y2d - y1d) / length;
                    double py = (x2d - x1d) / length;
                    double barHalf = (headSize / 10.0) * (6.0 + 3.0 * w) * 0.4;
                    appendWidenedLine(combined,
                        new PointF((float)(x2d + px * barHalf), (float)(y2d + py * barHalf)),
                        new PointF((float)(x2d - px * barHalf), (float)(y2d - py * barHalf)), w);
                    if (doubleHeaded)
                    {
                        appendWidenedLine(combined,
                            new PointF((float)(x1d + px * barHalf), (float)(y1d + py * barHalf)),
                            new PointF((float)(x1d - px * barHalf), (float)(y1d - py * barHalf)), w);
                    }
                }
            }
            return new ShapeRoi(combined);
        }

        public override void draw(Graphics g)
        {
            if (ic == null) return;
            calculatePoints();
            double mag = ic.getMagnification();
            Color color = strokeColor != Color.Empty ? strokeColor : ROIColor;
            float strokeW = (float)(Math.Max(1.0, getStrokeWidth()) * mag);

            float sx0 = (float)screenXD(points[0]);
            float sy0 = (float)screenYD(points[1]);
            float sx1 = (float)screenXD(points[2]);
            float sy1 = (float)screenYD(points[3]);

            using Pen pen = new Pen(color, strokeW);
            pen.LineJoin = LineJoin.Miter;
            g.DrawLine(pen, sx0, sy0, sx1, sy1);

            if (style == FILLED || style == NOTCHED)
            {
                PointF[] poly = new[]
                {
                    new PointF((float)screenXD(points[4]), (float)screenYD(points[5])),
                    new PointF((float)screenXD(points[6]), (float)screenYD(points[7])),
                    new PointF((float)screenXD(points[8]), (float)screenYD(points[9])),
                    new PointF((float)screenXD(points[10]), (float)screenYD(points[11])),
                };
                using SolidBrush brush = new SolidBrush(color);
                g.FillPolygon(brush, poly);
                if (outline)
                {
                    using Pen outPen = new Pen(Color.Black, 1.0f);
                    g.DrawPolygon(outPen, poly);
                }
                if (doubleHeaded)
                {
                    float[] tail = new float[8];
                    calculateTailPoints(tail);
                    PointF[] tpoly = new[]
                    {
                        new PointF((float)screenXD(tail[0]), (float)screenYD(tail[1])),
                        new PointF((float)screenXD(tail[2]), (float)screenYD(tail[3])),
                        new PointF((float)screenXD(tail[4]), (float)screenYD(tail[5])),
                        new PointF((float)screenXD(tail[6]), (float)screenYD(tail[7])),
                    };
                    g.FillPolygon(brush, tpoly);
                    if (outline)
                    {
                        using Pen outPen = new Pen(Color.Black, 1.0f);
                        g.DrawPolygon(outPen, tpoly);
                    }
                }
            }
            else if (style == OPEN)
            {
                g.DrawLines(pen, new[]
                {
                    new PointF((float)screenXD(points[6]), (float)screenYD(points[7])),
                    new PointF((float)screenXD(points[4]), (float)screenYD(points[5])),
                    new PointF((float)screenXD(points[10]), (float)screenYD(points[11])),
                });
                if (doubleHeaded)
                {
                    float[] tail = new float[8];
                    calculateTailPoints(tail);
                    g.DrawLines(pen, new[]
                    {
                        new PointF((float)screenXD(tail[2]), (float)screenYD(tail[3])),
                        new PointF((float)screenXD(tail[0]), (float)screenYD(tail[1])),
                        new PointF((float)screenXD(tail[6]), (float)screenYD(tail[7])),
                    });
                }
            }
            else if (style == BAR)
            {
                double length = Math.Sqrt((x2d - x1d) * (x2d - x1d) + (y2d - y1d) * (y2d - y1d));
                if (length > 0.0)
                {
                    double px = -(y2d - y1d) / length;
                    double py = (x2d - x1d) / length;
                    double w = Math.Max(1.0, getStrokeWidth());
                    double barHalf = (headSize / 10.0) * (6.0 + 3.0 * w) * 0.4;
                    g.DrawLine(pen,
                        (float)screenXD(x2d + px * barHalf), (float)screenYD(y2d + py * barHalf),
                        (float)screenXD(x2d - px * barHalf), (float)screenYD(y2d - py * barHalf));
                    if (doubleHeaded)
                    {
                        g.DrawLine(pen,
                            (float)screenXD(x1d + px * barHalf), (float)screenYD(y1d + py * barHalf),
                            (float)screenXD(x1d - px * barHalf), (float)screenYD(y1d - py * barHalf));
                    }
                }
            }

            if (state != CONSTRUCTING)
            {
                drawHandle(g, (int)screenXD(x1d), (int)screenYD(y1d));
                drawHandle(g, (int)screenXD(x2d), (int)screenYD(y2d));
            }
        }

        public override void drawPixels(ImageProcessor ip)
        {
            ShapeRoi sroi = getShapeRoi();
            sroi?.drawPixels(ip);
        }

        public override bool contains(int x, int y)
        {
            return getShapeRoi().contains(x, y);
        }

        public override ImageProcessor getMask()
        {
            return getShapeRoi().getMask();
        }

        public static void setDefaultWidth(double width) { defaultWidth = (float)Math.Max(1.0, width); }
        public static double getDefaultWidth() => defaultWidth;
        public static void setDefaultStyle(int style) { if (style >= FILLED && style <= BAR) defaultStyle = style; }
        public static int getDefaultStyle() => defaultStyle;
        public static void setDefaultHeadSize(double size) { defaultHeadSize = Math.Clamp(size, 0.0, 30.0); }
        public static double getDefaultHeadSize() => defaultHeadSize;
        public static void setDefaultDoubleHeaded(bool b) { defaultDoubleHeaded = b; }
        public static bool getDefaultDoubleHeaded() => defaultDoubleHeaded;
        public static void setDefaultOutline(bool b) { defaultOutline = b; }
        public static bool getDefaultOutline() => defaultOutline;

        public void setStyle(int style) { if (style >= FILLED && style <= BAR) this.style = style; }
        public int getStyle() => style;
        public void setHeadSize(double headSize) { this.headSize = Math.Clamp(headSize, 0.0, 30.0); }
        public double getHeadSize() => headSize;
        public void setDoubleHeaded(bool doubleHeaded) { this.doubleHeaded = doubleHeaded; }
        public bool getDoubleHeaded() => doubleHeaded;
        public void setOutline(bool outline) { this.outline = outline; }
        public bool getOutline() => outline;

        public override object clone()
        {
            Arrow copy = new Arrow(x1d, y1d, x2d, y2d);
            copy.setStyle(style);
            copy.setHeadSize(headSize);
            copy.setDoubleHeaded(doubleHeaded);
            copy.setOutline(outline);
            copy.setStrokeWidth(getStrokeWidth());
            copy.setStrokeColor(getStrokeColor());
            return copy;
        }
    }
}
