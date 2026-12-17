using System;
using System.Drawing;

namespace ImageK.Process
{
    /** This class fits an ellipse to an ROI. */
    public class EllipseFitter
    {
        static readonly double HALFPI = 1.5707963267949;

        /** X centroid */
        public double xCenter;

        /** Y centroid */
        public double yCenter;

        /** Length of major axis */
        public double major;

        /** Length of minor axis */
        public double minor;

        /** Angle in degrees */
        public double angle;

        /** Angle in radians */
        public double theta;

        /** Initialized by makeRoi() */
        public int[] xCoordinates;
        /** Initialized by makeRoi() */
        public int[] yCoordinates;
        /** Initialized by makeRoi() */
        public int nCoordinates = 0;

        private int bitCount;
        private double xsum, ysum, x2sum, y2sum, xysum;
        private byte[] mask;
        private int left, top, width, height;
        private double n;
        private double xm, ym;   // mean values
        private double u20, u02, u11;  // central moments
        private ImageProcessor ip;
        private bool record;

        /** Fits an ellipse to the current ROI. The 'stats' argument, currently not used,
            can be null. The fit parameters are returned in public fields. */
        public void fit(ImageProcessor ip, ImageStatistics stats)
        {
            this.ip = ip;
            mask = ip.getMaskArray();
            Rectangle r = ip.getRoi();
            left = r.X;
            top = r.Y;
            width = r.Width;
            height = r.Height;
            getEllipseParam();
        }

        void getEllipseParam()
        {
            double sqrtPi = 1.772453851;
            double a11, a12, a22, m4, z, scale, tmp, xoffset, yoffset;

            if (mask == null)
            {
                major = (width * 2) / sqrtPi;
                minor = (height * 2) / sqrtPi;
                angle = 0.0;
                theta = 0.0;
                if (major < minor)
                {
                    tmp = major;
                    major = minor;
                    minor = tmp;
                    angle = 90.0;
                    theta = Math.PI / 2.0;
                }
                xCenter = left + width / 2.0;
                yCenter = top + height / 2.0;
                return;
            }

            computeSums();
            getMoments();
            m4 = 4.0 * Math.Abs(u02 * u20 - u11 * u11);
            if (m4 < 0.000001)
                m4 = 0.000001;
            a11 = u02 / m4;
            a12 = u11 / m4;
            a22 = u20 / m4;
            xoffset = xm;
            yoffset = ym;

            tmp = a11 - a22;
            if (tmp == 0.0)
                tmp = 0.000001;
            theta = 0.5 * Math.Atan(2.0 * a12 / tmp);
            if (theta < 0.0)
                theta += HALFPI;
            if (a12 > 0.0)
                theta += HALFPI;
            else if (a12 == 0.0)
            {
                if (a22 > a11)
                {
                    theta = 0.0;
                    tmp = a22;
                    a22 = a11;
                    a11 = tmp;
                }
                else if (a11 != a22)
                    theta = HALFPI;
            }
            tmp = Math.Sin(theta);
            if (tmp == 0.0)
                tmp = 0.000001;
            z = a12 * Math.Cos(theta) / tmp;
            major = Math.Sqrt(1.0 / Math.Abs(a22 + z));
            minor = Math.Sqrt(1.0 / Math.Abs(a11 - z));
            scale = Math.Sqrt(bitCount / (Math.PI * major * minor)); // equalize areas
            major = major * scale * 2.0;
            minor = minor * scale * 2.0;
            angle = 180.0 * theta / Math.PI;
            if (angle == 180.0)
                angle = 0.0;
            if (major < minor)
            {
                tmp = major;
                major = minor;
                minor = tmp;
            }
            xCenter = left + xoffset + 0.5;
            yCenter = top + yoffset + 0.5;
        }

        void computeSums()
        {
            xsum = 0.0;
            ysum = 0.0;
            x2sum = 0.0;
            y2sum = 0.0;
            xysum = 0.0;
            bitCount = 0;
            int bitcountOfLine;
            double xe, ye;
            int xSumOfLine;
            for (int y = 0; y < height; y++)
            {
                bitcountOfLine = 0;
                xSumOfLine = 0;
                int offset = y * width;
                for (int x = 0; x < width; x++)
                {
                    if (mask[offset + x] != 0)
                    {
                        bitcountOfLine++;
                        xSumOfLine += x;
                        x2sum += x * x;
                    }
                }
                xsum += xSumOfLine;
                ysum += bitcountOfLine * y;
                ye = y;
                xe = xSumOfLine;
                xysum += xe * ye;
                y2sum += ye * ye * bitcountOfLine;
                bitCount += bitcountOfLine;
            }
        }

        void getMoments()
        {
            double x1, y1, x2, y2, xy;

            if (bitCount == 0)
                return;

            x2sum += 0.08333333 * bitCount;
            y2sum += 0.08333333 * bitCount;
            n = bitCount;
            x1 = xsum / n;
            y1 = ysum / n;
            x2 = x2sum / n;
            y2 = y2sum / n;
            xy = xysum / n;
            xm = x1;
            ym = y1;
            u20 = x2 - (x1 * x1);
            u02 = y2 - (y1 * y1);
            u11 = xy - x1 * y1;
        }

        /** Draws the ellipse on the specified image. */
        public void drawEllipse(ImageProcessor ip)
        {
            if (major == 0.0 && minor == 0.0)
                return;
            int xc = (int)Math.Round(xCenter, MidpointRounding.AwayFromZero);
            int yc = (int)Math.Round(yCenter, MidpointRounding.AwayFromZero);
            int maxY = ip.getHeight();
            double sint, cost, rmajor2, rminor2, g11, g12, g22, k1, k2, k3;
            int x, ymin, ymax;
            int[] txmin = new int[maxY + 1];
            int[] txmax = new int[maxY + 1];
            double j1, j2;

            sint = Math.Sin(theta);
            cost = Math.Cos(theta);
            rmajor2 = 1.0 / sqr(major / 2);
            rminor2 = 1.0 / sqr(minor / 2);
            g11 = rmajor2 * sqr(cost) + rminor2 * sqr(sint);
            g12 = (rmajor2 - rminor2) * sint * cost;
            g22 = rmajor2 * sqr(sint) + rminor2 * sqr(cost);
            k1 = -g12 / g11;
            k2 = (sqr(g12) - g11 * g22) / sqr(g11);
            k3 = 1.0 / g11;
            ymax = (int)Math.Floor(Math.Sqrt(Math.Abs(k3 / k2)));
            if (ymax > maxY)
                ymax = maxY;
            if (ymax < 1)
                ymax = 1;
            ymin = -ymax;
            for (int y = 0; y <= ymax; y++)
            {
                j2 = Math.Sqrt(Math.Max(0.0, k2 * sqr(y) + k3));
                j1 = k1 * y;
                txmin[y] = (int)Math.Round(j1 - j2, MidpointRounding.AwayFromZero);
                txmax[y] = (int)Math.Round(j1 + j2, MidpointRounding.AwayFromZero);
            }
            if (record)
            {
                xCoordinates[nCoordinates] = xc + txmin[ymax - 1];
                yCoordinates[nCoordinates] = yc + ymin;
                nCoordinates++;
            }
            else
                ip.moveTo(xc + txmin[ymax - 1], yc + ymin);
            for (int y = ymin; y < ymax; y++)
            {
                x = y < 0 ? txmax[-y] : -txmin[y];
                if (record)
                {
                    xCoordinates[nCoordinates] = xc + x;
                    yCoordinates[nCoordinates] = yc + y;
                    nCoordinates++;
                }
                else
                    ip.lineTo(xc + x, yc + y);
            }
            for (int y = ymax; y > ymin; y--)
            {
                x = y < 0 ? txmin[-y] : -txmax[y];
                if (record)
                {
                    xCoordinates[nCoordinates] = xc + x;
                    yCoordinates[nCoordinates] = yc + y;
                    nCoordinates++;
                }
                else
                    ip.lineTo(xc + x, yc + y);
            }
        }

        /** Generates the xCoordinates, yCoordinates public arrays
            that can be used to create an ROI. */
        public void makeRoi(ImageProcessor ip)
        {
            record = true;
            int size = ip.getHeight() * 3 + 4;
            xCoordinates = new int[size];
            yCoordinates = new int[size];
            nCoordinates = 0;
            drawEllipse(ip);
            record = false;
        }

        private double sqr(double x)
        {
            return x * x;
        }
    }
}
