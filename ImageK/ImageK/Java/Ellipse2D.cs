namespace ImageK.Java
{
    /**
     * The {@code Ellipse2D} class describes an ellipse that is defined by a
     * framing rectangle.
     */
    public abstract class Ellipse2D : RectangularShape
    {
        private const double CtrlVal = 0.5522847498307933;
        private static readonly double[][] ControlPoints =
        {
            new[] { 1.0, 0.5, 1.0, 0.5 + CtrlVal / 2.0, 0.5 + CtrlVal / 2.0, 1.0, 0.5, 1.0 },
            new[] { 0.5, 1.0, 0.5 - CtrlVal / 2.0, 1.0, 0.0, 0.5 + CtrlVal / 2.0, 0.0, 0.5 },
            new[] { 0.0, 0.5, 0.0, 0.5 - CtrlVal / 2.0, 0.5 - CtrlVal / 2.0, 0.0, 0.5, 0.0 },
            new[] { 0.5, 0.0, 0.5 + CtrlVal / 2.0, 0.0, 1.0, 0.5 - CtrlVal / 2.0, 1.0, 0.5 }
        };

        protected Ellipse2D()
        {
        }

        public override bool contains(double x, double y)
        {
            double width = getWidth();
            if (width <= 0.0)
                return false;
            double normX = (x - getX()) / width - 0.5;
            double height = getHeight();
            if (height <= 0.0)
                return false;
            double normY = (y - getY()) / height - 0.5;
            return normX * normX + normY * normY < 0.25;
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
            return new EllipseIterator(this);
        }

        public override PathIterator getPathIterator(double flatness)
        {
            return new FlatteningPathIterator(getPathIterator(), flatness);
        }

        public class Double : Ellipse2D
        {
            public double x;
            public double y;
            public double width;
            public double height;

            public Double()
            {
            }

            public Double(double x, double y, double w, double h)
            {
                setFrame(x, y, w, h);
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

            public override bool isEmpty()
            {
                return width <= 0.0 || height <= 0.0;
            }

            public override void setFrame(double x, double y, double w, double h)
            {
                this.x = x;
                this.y = y;
                width = w;
                height = h;
            }

            public override RectangleF getBounds2D()
            {
                return new RectangleF((float)x, (float)y, (float)width, (float)height);
            }
        }

        private class EllipseIterator : PathIterator
        {
            private readonly double x;
            private readonly double y;
            private readonly double w;
            private readonly double h;
            private int index;

            public EllipseIterator(Ellipse2D ellipse)
            {
                x = ellipse.getX();
                y = ellipse.getY();
                w = ellipse.getWidth();
                h = ellipse.getHeight();
                if (w < 0.0 || h < 0.0)
                    index = 6;
            }

            public bool isDone()
            {
                return index > 5;
            }

            public void next()
            {
                index++;
            }

            public int currentSegment(float[] coords)
            {
                if (isDone())
                    throw new InvalidOperationException("Ellipse iterator is done.");
                if (index == 5)
                    return PathIterator.SEG_CLOSE;

                if (index == 0)
                {
                    double[] move = ControlPoints[0];
                    coords[0] = (float)(x + move[0] * w);
                    coords[1] = (float)(y + move[1] * h);
                    return PathIterator.SEG_MOVETO;
                }

                double[] ctrl = ControlPoints[index - 1];
                coords[0] = (float)(x + ctrl[2] * w);
                coords[1] = (float)(y + ctrl[3] * h);
                coords[2] = (float)(x + ctrl[4] * w);
                coords[3] = (float)(y + ctrl[5] * h);
                coords[4] = (float)(x + ctrl[6] * w);
                coords[5] = (float)(y + ctrl[7] * h);
                return PathIterator.SEG_CUBICTO;
            }
        }
    }
}
