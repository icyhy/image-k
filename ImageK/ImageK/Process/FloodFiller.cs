using System;
using System.Drawing;

namespace ImageK.Process
{
    /** This class, which does flood filling, is used by the floodFill() macro function and
        by the particle analyzer and binary fill holes. */
    public class FloodFiller
    {
        int maxStackSize = 500;
        int[] xstack;
        int[] ystack;
        int stackSize;
        ImageProcessor ip;
        bool isFloat;

        public FloodFiller(ImageProcessor ip)
        {
            this.ip = ip;
            isFloat = ip is FloatProcessor;
            xstack = new int[maxStackSize];
            ystack = new int[maxStackSize];
        }

        /** Does a 4-connected flood fill using the current fill/draw value. */
        public bool fill(int x, int y)
        {
            int width = ip.getWidth();
            int height = ip.getHeight();
            int color = ip.getPixel(x, y);
            fillLine(ip, x, x, y);
            int newColor = ip.getPixel(x, y);
            ip.putPixel(x, y, color);
            if (color == newColor) return false;
            stackSize = 0;
            push(x, y);
            while (true)
            {
                x = popx();
                if (x == -1) return true;
                y = popy();
                if (ip.getPixel(x, y) != color) continue;
                int x1 = x;
                int x2 = x;
                while (x1 >= 0 && ip.getPixel(x1, y) == color) x1--;
                x1++;
                while (x2 < width && ip.getPixel(x2, y) == color) x2++;
                x2--;
                fillLine(ip, x1, x2, y);
                bool inScanLine = false;
                for (int i = x1; i <= x2; i++)
                {
                    if (!inScanLine && y > 0 && ip.getPixel(i, y - 1) == color)
                    {
                        push(i, y - 1);
                        inScanLine = true;
                    }
                    else if (inScanLine && y > 0 && ip.getPixel(i, y - 1) != color)
                        inScanLine = false;
                }
                inScanLine = false;
                for (int i = x1; i <= x2; i++)
                {
                    if (!inScanLine && y < height - 1 && ip.getPixel(i, y + 1) == color)
                    {
                        push(i, y + 1);
                        inScanLine = true;
                    }
                    else if (inScanLine && y < height - 1 && ip.getPixel(i, y + 1) != color)
                        inScanLine = false;
                }
            }
        }

        /** Does an 8-connected flood fill using the current fill/draw value. */
        public bool fill8(int x, int y)
        {
            int width = ip.getWidth();
            int height = ip.getHeight();
            int color = ip.getPixel(x, y);
            int wm1 = width - 1;
            int hm1 = height - 1;
            fillLine(ip, x, x, y);
            int newColor = ip.getPixel(x, y);
            ip.putPixel(x, y, color);
            if (color == newColor) return false;
            stackSize = 0;
            push(x, y);
            while (true)
            {
                x = popx();
                if (x == -1) return true;
                y = popy();
                int x1 = x;
                int x2 = x;
                if (ip.getPixel(x1, y) == color)
                {
                    while (x1 >= 0 && ip.getPixel(x1, y) == color) x1--;
                    x1++;
                    while (x2 < width && ip.getPixel(x2, y) == color) x2++;
                    x2--;
                    fillLine(ip, x1, x2, y);
                }
                if (y > 0)
                {
                    if (x1 > 0 && ip.getPixel(x1 - 1, y - 1) == color)
                        push(x1 - 1, y - 1);
                    if (x2 < wm1 && ip.getPixel(x2 + 1, y - 1) == color)
                        push(x2 + 1, y - 1);
                }
                if (y < hm1)
                {
                    if (x1 > 0 && ip.getPixel(x1 - 1, y + 1) == color)
                        push(x1 - 1, y + 1);
                    if (x2 < wm1 && ip.getPixel(x2 + 1, y + 1) == color)
                        push(x2 + 1, y + 1);
                }
                bool inScanLine = false;
                for (int i = x1; i <= x2; i++)
                {
                    if (!inScanLine && y > 0 && ip.getPixel(i, y - 1) == color)
                    {
                        push(i, y - 1);
                        inScanLine = true;
                    }
                    else if (inScanLine && y > 0 && ip.getPixel(i, y - 1) != color)
                        inScanLine = false;
                }
                inScanLine = false;
                for (int i = x1; i <= x2; i++)
                {
                    if (!inScanLine && y < hm1 && ip.getPixel(i, y + 1) == color)
                    {
                        push(i, y + 1);
                        inScanLine = true;
                    }
                    else if (inScanLine && y < hm1 && ip.getPixel(i, y + 1) != color)
                        inScanLine = false;
                }
            }
        }

        /** Used by the particle analyzer to remove interior holes from particle masks. */
        public void particleAnalyzerFill(int x, int y, double level1, double level2, ImageProcessor mask, Rectangle bounds)
        {
            int width = ip.getWidth();
            int height = ip.getHeight();
            if (x == 0 && y == 0 && level1 == 0.0 && level2 == 255.0 && ip.getBitDepth() == 8)
            {
                ip.fill();
                return;
            }
            mask.setColor(0);
            mask.fill();
            mask.setColor(255);
            stackSize = 0;
            push(x, y);
            while (true)
            {
                x = popx();
                if (x == -1) return;
                y = popy();
                if (!inParticle(x, y, level1, level2)) continue;
                int x1 = x;
                int x2 = x;
                while (x1 >= 0 && inParticle(x1, y, level1, level2)) x1--;
                x1++;
                while (x2 < width && inParticle(x2, y, level1, level2)) x2++;
                x2--;
                fillLine(mask, x1 - bounds.X, x2 - bounds.X, y - bounds.Y);
                fillLine(ip, x1, x2, y);
                bool inScanLine = false;
                if (x1 > 0) x1--;
                if (x2 < width - 1) x2++;
                for (int i = x1; i <= x2; i++)
                {
                    if (!inScanLine && y > 0 && inParticle(i, y - 1, level1, level2))
                    {
                        push(i, y - 1);
                        inScanLine = true;
                    }
                    else if (inScanLine && y > 0 && !inParticle(i, y - 1, level1, level2))
                        inScanLine = false;
                }
                inScanLine = false;
                for (int i = x1; i <= x2; i++)
                {
                    if (!inScanLine && y < height - 1 && inParticle(i, y + 1, level1, level2))
                    {
                        push(i, y + 1);
                        inScanLine = true;
                    }
                    else if (inScanLine && y < height - 1 && !inParticle(i, y + 1, level1, level2))
                        inScanLine = false;
                }
            }
        }

        bool inParticle(int x, int y, double level1, double level2)
        {
            if (isFloat)
            {
                float fv = ip.getPixelValue(x, y);
                return fv >= level1 && fv <= level2;
            }
            int v = ip.getPixel(x, y);
            return v >= level1 && v <= level2;
        }

        void push(int x, int y)
        {
            stackSize++;
            if (stackSize == maxStackSize)
            {
                int[] newXStack = new int[maxStackSize * 2];
                int[] newYStack = new int[maxStackSize * 2];
                Array.Copy(xstack, 0, newXStack, 0, maxStackSize);
                Array.Copy(ystack, 0, newYStack, 0, maxStackSize);
                xstack = newXStack;
                ystack = newYStack;
                maxStackSize *= 2;
            }
            xstack[stackSize - 1] = x;
            ystack[stackSize - 1] = y;
        }

        int popx()
        {
            return stackSize == 0 ? -1 : xstack[stackSize - 1];
        }

        int popy()
        {
            int value = ystack[stackSize - 1];
            stackSize--;
            return value;
        }

        void fillLine(ImageProcessor ip, int x1, int x2, int y)
        {
            if (x1 > x2) { int t = x1; x1 = x2; x2 = t; }
            for (int x = x1; x <= x2; x++)
                ip.drawPixel(x, y);
        }
    }
}
