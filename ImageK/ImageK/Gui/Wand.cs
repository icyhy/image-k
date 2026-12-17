using System;
using ImageK.Java;
using ImageK.Process;

namespace ImageK.Gui
{
    /** This class implements ImageJ's wand (tracing) tool.
      * The wand selects pixels of equal or similar value or thresholded pixels
      * forming a contiguous area.
      * The wand creates selections that have only one boundary line (inner holes
      * are not excluded from the selection). There may be holes at the boundary,
      * however, if the boundary line touches the same vertex twice (both in
      * 4-connected and 8-connected mode).
      *
      * Version 2009-06-01  (code refurbished; tolerance, 4- & 8-connected options added)
      */
    public class Wand
    {
        /** Wand operation type: trace outline of 4-connected pixels */
        public const int FOUR_CONNECTED = 4;
        /** Wand operation type: trace outline of 8-connected pixels */
        public const int EIGHT_CONNECTED = 8;
        /** Wand operation type similar to that of ImageJ 1.42p and before; for backwards
          * compatibility. */
        public const int LEGACY_MODE = 1;

        /** The number of points in the generated outline. */
        public int npoints;
        private int maxPoints = 1000; // will be increased if necessary
        /** The x-coordinates of the points in the outline.
            A vertical boundary at x separates the pixels at x-1 and x. */
        public int[] xpoints;
        /** The y-coordinates of the points in the outline.
            A horizontal boundary at y separates the pixels at y-1 and y. */
        public int[] ypoints;

        private const int THRESHOLDED_MODE = 256; // work on threshold
        private readonly ImageProcessor ip;
        private readonly byte[] bpixels;
        private readonly int[] cpixels;
        private readonly short[] spixels;
        private readonly float[] fpixels;
        private readonly int width;
        private readonly int height;
        private float lowerThreshold;
        private float upperThreshold;
        private int xmin;                // of selection created
        private bool exactPixelValue;    // For color, match RGB, not gray value
        private static bool _allPoints;  // output contains intermediate points

        /** Constructs a Wand object from an ImageProcessor. */
        public Wand(ImageProcessor ip)
        {
            this.ip = ip;
            object pixels = ip.getPixels();
            if (pixels is byte[] b)
                bpixels = b;
            else if (pixels is int[] c)
                cpixels = c;
            else if (pixels is short[] s)
                spixels = s;
            else if (pixels is float[] f)
                fpixels = f;
            width = ip.getWidth();
            height = ip.getHeight();
            xpoints = new int[maxPoints];
            ypoints = new int[maxPoints];
        }

        /** Traces an object defined by lower and upper threshold values. */
        public void autoOutline(int startX, int startY, double lower, double upper, int mode)
        {
            lowerThreshold = (float)lower;
            upperThreshold = (float)upper;
            autoOutline(startX, startY, 0.0, mode | THRESHOLDED_MODE);
        }

        /** Traces an object defined by lower and upper threshold values or an
          * interior hole; whatever is found first ('legacy mode'). */
        public void autoOutline(int startX, int startY, double lower, double upper)
        {
            autoOutline(startX, startY, lower, upper, THRESHOLDED_MODE | LEGACY_MODE);
        }

        /** This is a variation of legacy autoOutline that uses int threshold arguments. */
        public void autoOutline(int startX, int startY, int lower, int upper)
        {
            autoOutline(startX, startY, (double)lower, (double)upper, THRESHOLDED_MODE | LEGACY_MODE);
        }

        /** Traces the boundary of an area of uniform color, where
          * 'startX' and 'startY' are somewhere inside the area. */
        public void autoOutline(int startX, int startY)
        {
            autoOutline(startX, startY, 0.0, LEGACY_MODE);
        }

        /** Traces the boundary of the area with pixel values within
          * 'tolerance' of the value of the pixel at the starting location. */
        public void autoOutline(int startX, int startY, double tolerance, int mode)
        {
            npoints = 0;
            if (startX < 0 || startX >= width || startY < 0 || startY >= height)
                return;
            if (fpixels != null && float.IsNaN(getPixel(startX, startY)))
                return;
            // shortcut: WandToolOptions dialog not ported yet, omit WandToolOptions.setStart when interactive options dialog is added
            exactPixelValue = tolerance == 0.0;
            bool thresholdMode = (mode & THRESHOLDED_MODE) != 0;
            bool legacyMode = (mode & LEGACY_MODE) != 0 && tolerance == 0.0;
            if (!thresholdMode)
            {
                double startValue = getPixel(startX, startY);
                lowerThreshold = (float)(startValue - tolerance);
                upperThreshold = (float)(startValue + tolerance);
            }
            int x = startX;
            int y = startY;
            int seedX;
            if (inside(x, y))
            {
                seedX = x;
                do { x++; } while (inside(x, y));
            }
            else
            {
                do
                {
                    x++;
                    if (x >= width)
                        return;
                } while (!inside(x, y));
                seedX = x;
            }
            bool fourConnected;
            if (legacyMode)
                fourConnected = !thresholdMode && !isLine(x, y);
            else
                fourConnected = (mode & FOUR_CONNECTED) != 0;

            bool first = true;
            while (true)
            {
                bool insideSelected = traceEdge(x, y, fourConnected);
                if (legacyMode)
                    return;
                if (insideSelected)
                {
                    if (first)
                        return;
                    if (xmin <= seedX)
                    {
                        Polygon poly = new Polygon(xpoints, ypoints, npoints);
                        if (poly.contains(seedX, startY))
                            return;
                    }
                }
                first = false;
                if (!inside(x, y))
                {
                    do
                    {
                        x++;
                        if (x > width)
                            throw new InvalidOperationException("Wand Malfunction");
                    } while (!inside(x, y));
                }
                do { x++; } while (inside(x, y));
            }
        }

        private bool traceEdge(int startX, int startY, bool fourConnected)
        {
            npoints = 0;
            xmin = width;
            int startDirection;
            if (inside(startX, startY))
                startDirection = 1;
            else
            {
                startDirection = 3;
                startY++;
            }
            int x = startX;
            int y = startY;
            int direction = startDirection;
            do
            {
                int newDirection;
                if (fourConnected)
                {
                    newDirection = direction;
                    do
                    {
                        if (!inside(x, y, newDirection))
                            break;
                        newDirection++;
                    } while (newDirection < direction + 2);
                    newDirection--;
                }
                else
                {
                    newDirection = direction + 1;
                    do
                    {
                        if (inside(x, y, newDirection))
                            break;
                        newDirection--;
                    } while (newDirection >= direction);
                }
                if (_allPoints || newDirection != direction)
                    addPoint(x, y);
                switch (newDirection & 3)
                {
                    case 0: x++; break;
                    case 1: y--; break;
                    case 2: x--; break;
                    case 3: y++; break;
                }
                direction = newDirection;
            } while (x != startX || y != startY || (direction & 3) != startDirection);

            if (npoints > 0 && xpoints[0] != x && !_allPoints)
                addPoint(x, y);
            return direction <= 0;
        }

        private void addPoint(int x, int y)
        {
            if (npoints == maxPoints)
            {
                maxPoints *= 2;
                Array.Resize(ref xpoints, maxPoints);
                Array.Resize(ref ypoints, maxPoints);
            }
            xpoints[npoints] = x;
            ypoints[npoints] = y;
            npoints++;
            if (xmin > x)
                xmin = x;
        }

        private bool inside(int x, int y)
        {
            if (x < 0 || x >= width || y < 0 || y >= height)
                return false;
            float value = getPixel(x, y);
            return value >= lowerThreshold && value <= upperThreshold;
        }

        private bool inside(int x, int y, int direction)
        {
            switch (direction & 3)
            {
                case 0: return inside(x, y);
                case 1: return inside(x, y - 1);
                case 2: return inside(x - 1, y - 1);
                case 3: return inside(x - 1, y);
                default: return false;
            }
        }

        private float getPixel(int x, int y)
        {
            if (x < 0 || x >= width || y < 0 || y >= height)
                return float.NaN;
            if (bpixels != null)
                return bpixels[y * width + x] & 0xff;
            if (spixels != null)
                return spixels[y * width + x] & 0xffff;
            if (fpixels != null)
                return fpixels[y * width + x];
            if (exactPixelValue)
                return cpixels[y * width + x] & 0xffffff;
            return ip.getPixelValue(x, y);
        }

        private bool isLine(int xs, int ys)
        {
            int r = 5;
            int xmin = xs;
            int xmax = xs + 2 * r;
            if (xmax >= width) xmax = width - 1;
            int ymin = ys - r;
            if (ymin < 0) ymin = 0;
            int ymax = ys + r;
            if (ymax >= height) ymax = height - 1;
            int area = 0;
            int insideCount = 0;
            for (int x = xmin; x <= xmax; x++)
            {
                for (int y = ymin; y <= ymax; y++)
                {
                    area++;
                    if (inside(x, y))
                        insideCount++;
                }
            }
            if (IJ.debugMode)
                IJ.log((((double)insideCount) / area < 0.25 ? "line " : "blob ") + insideCount + " " + area + " " + IJ.d2s(((double)insideCount) / area));
            return ((double)insideCount) / area < 0.25;
        }

        /** Set 'true' and output will contain intermediate points for straight lines longer than one pixel. */
        public static void setAllPoints(bool b)
        {
            _allPoints = b;
        }

        /** Returns 'true' if output contains intermediate points for straight lines longer than one pixel. */
        public static bool allPoints()
        {
            return _allPoints;
        }
    }
}
