using System;
using System.Drawing;
using ImageK.Java;

namespace ImageK.Process
{
    /** This class does bit blitting of RGB images. */
    public class ColorBlitter : Blitter
    {
        private ColorProcessor ip;
        private int width, height;
        private int[] pixels;
        private int transparent = 0xffffff;

        /** Constructs a ColorBlitter from a ColorProcessor. */
        public ColorBlitter(ColorProcessor ip)
        {
            this.ip = ip;
            width = ip.getWidth();
            height = ip.getHeight();
            pixels = (int[])ip.getPixels();
        }

        public void setTransparentColor(Color c)
        {
            transparent = c.ToArgb() & 0xffffff;
        }

        /** Copies the RGB image in 'ip' to (x,y) using the specified mode. */
        public void copyBits(ImageProcessor ip, int xloc, int yloc, int mode)
        {
            int srcIndex, dstIndex;
            int[] srcPixels;

            int srcWidth = ip.getWidth();
            int srcHeight = ip.getHeight();
            Rectangle rect1 = new Rectangle(xloc, yloc, srcWidth, srcHeight);
            Rectangle rect2 = new Rectangle(0, 0, width, height);
            if (!rect1.IntersectsWith(rect2))
                return;
            if (ip is ByteProcessor)
            {
                byte[] pixels8 = (byte[])ip.getPixels();
                ColorModel cm = ip.getColorModel();
                if (ip.isInvertedLut())
                    cm = ip.getDefaultColorModel();
                int size = ip.getWidth() * ip.getHeight();
                srcPixels = new int[size];
                for (int i = 0; i < size; i++)
                    srcPixels[i] = cm.getRGB(pixels8[i] & 255);
            }
            else
                srcPixels = (int[])ip.getPixels();
            rect1.Intersect(rect2);
            int c1, c2, r1, g1, b1, r2, g2, b2;
            int src, dst;

            if (mode == Blitter.COPY || mode == Blitter.COPY_TRANSPARENT || mode == Blitter.COPY_ZERO_TRANSPARENT)
            {
                for (int y = rect1.Y; y < (rect1.Y + rect1.Height); y++)
                {
                    srcIndex = (y - yloc) * srcWidth + (rect1.X - xloc);
                    dstIndex = y * width + rect1.X;
                    int trancolor = mode == Blitter.COPY_ZERO_TRANSPARENT ? 0 : transparent;
                    if (mode == Blitter.COPY)
                    {
                        for (int i = rect1.Width; --i >= 0;)
                            pixels[dstIndex++] = srcPixels[srcIndex++];
                    }
                    else
                    {
                        for (int i = rect1.Width; --i >= 0;)
                        {
                            src = srcPixels[srcIndex++];
                            dst = pixels[dstIndex];
                            pixels[dstIndex++] = (src & 0xffffff) == trancolor ? dst : src;
                        }
                    }
                }
                return;
            }

            for (int y = rect1.Y; y < (rect1.Y + rect1.Height); y++)
            {
                srcIndex = (y - yloc) * srcWidth + (rect1.X - xloc);
                dstIndex = y * width + rect1.X;
                for (int i = rect1.Width; --i >= 0;)
                {
                    c1 = srcPixels[srcIndex++];
                    r1 = (c1 & 0xff0000) >> 16;
                    g1 = (c1 & 0xff00) >> 8;
                    b1 = c1 & 0xff;
                    c2 = pixels[dstIndex];
                    r2 = (c2 & 0xff0000) >> 16;
                    g2 = (c2 & 0xff00) >> 8;
                    b2 = c2 & 0xff;
                    switch (mode)
                    {
                        case Blitter.COPY_INVERTED:
                            break;
                        case Blitter.ADD:
                            r2 = r1 + r2; g2 = g1 + g2; b2 = b1 + b2;
                            if (r2 > 255) r2 = 255; if (g2 > 255) g2 = 255; if (b2 > 255) b2 = 255;
                            break;
                        case Blitter.AVERAGE:
                            r2 = (r1 + r2) / 2; g2 = (g1 + g2) / 2; b2 = (b1 + b2) / 2;
                            break;
                        case Blitter.SUBTRACT:
                            r2 = r2 - r1; g2 = g2 - g1; b2 = b2 - b1;
                            if (r2 < 0) r2 = 0; if (g2 < 0) g2 = 0; if (b2 < 0) b2 = 0;
                            break;
                        case Blitter.DIFFERENCE:
                            r2 = r2 - r1; if (r2 < 0) r2 = -r2;
                            g2 = g2 - g1; if (g2 < 0) g2 = -g2;
                            b2 = b2 - b1; if (b2 < 0) b2 = -b2;
                            break;
                        case Blitter.MULTIPLY:
                            r2 = r1 * r2; g2 = g1 * g2; b2 = b1 * b2;
                            if (r2 > 255) r2 = 255; if (g2 > 255) g2 = 255; if (b2 > 255) b2 = 255;
                            break;
                        case Blitter.DIVIDE:
                            if (r1 == 0) r2 = 255; else r2 = r2 / r1;
                            if (g1 == 0) g2 = 255; else g2 = g2 / g1;
                            if (b1 == 0) b2 = 255; else b2 = b2 / b1;
                            break;
                        case Blitter.AND:
                            r2 = r1 & r2; g2 = g1 & g2; b2 = b1 & b2;
                            break;
                        case Blitter.OR:
                            r2 = r1 | r2; g2 = g1 | g2; b2 = b1 | b2;
                            break;
                        case Blitter.XOR:
                            r2 = r1 ^ r2; g2 = g1 ^ g2; b2 = b1 ^ b2;
                            break;
                        case Blitter.MIN:
                            if (r1 < r2) r2 = r1;
                            if (g1 < g2) g2 = g1;
                            if (b1 < b2) b2 = b1;
                            break;
                        case Blitter.MAX:
                            if (r1 > r2) r2 = r1;
                            if (g1 > g2) g2 = g1;
                            if (b1 > b2) b2 = b1;
                            break;
                    }
                    pixels[dstIndex++] = unchecked((int)0xff000000) + (r2 << 16) + (g2 << 8) + b2;
                }
            }
        }
    }
}
