namespace ImageK.Java
{
    /**
     * The {@code RoundRectangle2D} class describes a rectangle with rounded
     * corners defined by a framing rectangle and arc dimensions.
     */
    public abstract class RoundRectangle2D : RectangularShape
    {
        private const double CtrlVal = 0.5522847498307933;

        protected RoundRectangle2D()
        {
        }

        public abstract double getArcWidth();
        public abstract double getArcHeight();
        public abstract void setRoundRect(double x, double y, double w, double h, double arcw, double arch);

        public override void setFrame(double x, double y, double w, double h)
        {
            setRoundRect(x, y, w, h, getArcWidth(), getArcHeight());
        }

        public override bool contains(double x, double y)
        {
            if (isEmpty())
                return false;
            double x0 = getX();
            double y0 = getY();
            double w = getWidth();
            double h = getHeight();
            if (x < x0 || y < y0 || x >= x0 + w || y >= y0 + h)
                return false;

            double aw = Math.Min(w, Math.Abs(getArcWidth())) / 2.0;
            double ah = Math.Min(h, Math.Abs(getArcHeight())) / 2.0;
            double xLeft = x0 + aw;
            double xRight = x0 + w - aw;
            double yTop = y0 + ah;
            double yBottom = y0 + h - ah;
            if (x >= xLeft && x < xRight)
                return true;
            if (y >= yTop && y < yBottom)
                return true;

            double cx = x < xLeft ? xLeft : xRight;
            double cy = y < yTop ? yTop : yBottom;
            double nx = (x - cx) / aw;
            double ny = (y - cy) / ah;
            return nx * nx + ny * ny <= 1.0;
        }

        public override bool intersects(double x, double y, double w, double h)
        {
            if (w <= 0.0 || h <= 0.0 || isEmpty())
                return false;
            return getBounds().IntersectsWith(new Rectangle((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Ceiling(w), (int)Math.Ceiling(h)));
        }

        public override bool contains(double x, double y, double w, double h)
        {
            if (w <= 0.0 || h <= 0.0)
                return false;
            return contains(x, y) &&
                   contains(x + w, y) &&
                   contains(x, y + h) &&
                   contains(x + w, y + h);
        }

        public override PathIterator getPathIterator()
        {
            return new RoundRectIterator(this);
        }

        public override PathIterator getPathIterator(double flatness)
        {
            return new FlatteningPathIterator(getPathIterator(), flatness);
        }

        public class Double : RoundRectangle2D
        {
            public double x;
            public double y;
            public double width;
            public double height;
            public double arcWidth;
            public double arcHeight;

            public Double()
            {
            }

            public Double(double x, double y, double w, double h, double arcw, double arch)
            {
                setRoundRect(x, y, w, h, arcw, arch);
            }

            public override double getX()
            {
                return x;
            }

            public override double getY()
            {
                return y;
            }

            public override double getWidth()
            {
                return width;
            }

            public override double getHeight()
            {
                return height;
            }

            public override double getArcWidth()
            {
                return arcWidth;
            }

            public override double getArcHeight()
            {
                return arcHeight;
            }

            public override bool isEmpty()
            {
                return width <= 0.0 || height <= 0.0;
            }

            public override void setRoundRect(double x, double y, double w, double h, double arcw, double arch)
            {
                this.x = x;
                this.y = y;
                width = w;
                height = h;
                arcWidth = arcw;
                arcHeight = arch;
            }

            public override RectangleF getBounds2D()
            {
                return new RectangleF((float)x, (float)y, (float)width, (float)height);
            }
        }

        private class RoundRectIterator : PathIterator
        {
            private readonly double x;
            private readonly double y;
            private readonly double w;
            private readonly double h;
            private readonly double aw;
            private readonly double ah;
            private int index;

            public RoundRectIterator(RoundRectangle2D rectangle)
            {
                x = rectangle.getX();
                y = rectangle.getY();
                w = rectangle.getWidth();
                h = rectangle.getHeight();
                aw = Math.Min(w, Math.Abs(rectangle.getArcWidth()));
                ah = Math.Min(h, Math.Abs(rectangle.getArcHeight()));
                if (w < 0.0 || h < 0.0 || aw < 0.0 || ah < 0.0)
                    index = 10;
            }

            public bool isDone()
            {
                return index > 9;
            }

            public void next()
            {
                index++;
            }

            public int currentSegment(float[] coords)
            {
                if (isDone())
                    throw new InvalidOperationException("Round rectangle iterator is done.");

                double left = x;
                double top = y;
                double right = x + w;
                double bottom = y + h;
                double arcW = aw / 2.0;
                double arcH = ah / 2.0;
                double ctrlW = arcW * CtrlVal;
                double ctrlH = arcH * CtrlVal;

                switch (index)
                {
                    case 0:
                        coords[0] = (float)left;
                        coords[1] = (float)(top + arcH);
                        return PathIterator.SEG_MOVETO;
                    case 1:
                        coords[0] = (float)left;
                        coords[1] = (float)(bottom - arcH);
                        return PathIterator.SEG_LINETO;
                    case 2:
                        setCubic(coords, left, bottom - arcH + ctrlH, left + arcW - ctrlW, bottom, left + arcW, bottom);
                        return PathIterator.SEG_CUBICTO;
                    case 3:
                        coords[0] = (float)(right - arcW);
                        coords[1] = (float)bottom;
                        return PathIterator.SEG_LINETO;
                    case 4:
                        setCubic(coords, right - arcW + ctrlW, bottom, right, bottom - arcH + ctrlH, right, bottom - arcH);
                        return PathIterator.SEG_CUBICTO;
                    case 5:
                        coords[0] = (float)right;
                        coords[1] = (float)(top + arcH);
                        return PathIterator.SEG_LINETO;
                    case 6:
                        setCubic(coords, right, top + arcH - ctrlH, right - arcW + ctrlW, top, right - arcW, top);
                        return PathIterator.SEG_CUBICTO;
                    case 7:
                        coords[0] = (float)(left + arcW);
                        coords[1] = (float)top;
                        return PathIterator.SEG_LINETO;
                    case 8:
                        setCubic(coords, left + arcW - ctrlW, top, left, top + arcH - ctrlH, left, top + arcH);
                        return PathIterator.SEG_CUBICTO;
                    case 9:
                        return PathIterator.SEG_CLOSE;
                    default:
                        throw new InvalidOperationException("Invalid round rectangle iterator segment.");
                }
            }

            private static void setCubic(float[] coords, double x1, double y1, double x2, double y2, double x3, double y3)
            {
                coords[0] = (float)x1;
                coords[1] = (float)y1;
                coords[2] = (float)x2;
                coords[3] = (float)y2;
                coords[4] = (float)x3;
                coords[5] = (float)y3;
            }
        }
    }
}
