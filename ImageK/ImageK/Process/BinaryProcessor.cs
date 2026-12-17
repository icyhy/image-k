using System;

namespace ImageK.Process
{
    /** This class processes binary images. */
    public class BinaryProcessor : ByteProcessor
    {
        private ByteProcessor parent;
        private int foreground;

        /** Creates a BinaryProcessor from a ByteProcessor. The ByteProcessor
            must contain a binary image (pixel values are either 0 or 255).
            Background is assumed to be white. */
        public BinaryProcessor(ByteProcessor ip)
            : base(ip.getWidth(), ip.getHeight(), (byte[])ip.getPixels(), ip.getColorModel())
        {
            setRoi(ip.getRoi());
            parent = ip;
        }

        const int OUTLINE = 0;

        void process(int type, int count)
        {
            int p1, p2, p3, p4, p5, p6, p7, p8, p9;
            int bgColor = parent.isInvertedLut() ? 0 : 255;

            byte[] pixels2 = (byte[])parent.getPixelsCopy();
            int offset, v = 0;
            int rowOffset = width;
            for (int y = yMin; y <= yMax; y++)
            {
                offset = xMin + y * width;
                p2 = pixels2[offset - rowOffset - 1];
                p3 = pixels2[offset - rowOffset];
                p5 = pixels2[offset - 1];
                p6 = pixels2[offset];
                p8 = pixels2[offset + rowOffset - 1];
                p9 = pixels2[offset + rowOffset];

                for (int x = xMin; x <= xMax; x++)
                {
                    p1 = p2; p2 = p3;
                    p3 = pixels2[offset - rowOffset + 1];
                    p4 = p5; p5 = p6;
                    p6 = pixels2[offset + 1];
                    p7 = p8; p8 = p9;
                    p9 = pixels2[offset + rowOffset + 1];

                    switch (type)
                    {
                        case OUTLINE:
                            v = p5;
                            if (v != bgColor)
                            {
                                if (!(p1 == bgColor || p2 == bgColor || p3 == bgColor || p4 == bgColor
                                    || p6 == bgColor || p7 == bgColor || p8 == bgColor || p9 == bgColor))
                                    v = bgColor;
                            }
                            break;
                    }

                    pixels[offset++] = (byte)v;
                }
            }
        }

        private static readonly int[] table =
        {
            0,0,0,0,0,0,1,3,0,0,3,1,1,0,1,3,0,0,0,0,0,0,0,0,0,0,2,0,3,0,3,3,
            0,0,0,0,0,0,0,0,3,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,0,0,3,0,2,2,
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            2,0,0,0,0,0,0,0,2,0,0,0,2,0,0,0,3,0,0,0,0,0,0,0,3,0,0,0,3,0,2,0,
            0,0,3,1,0,0,1,3,0,0,0,0,0,0,0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1,
            3,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            2,3,1,3,0,0,1,3,0,0,0,0,0,0,0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            2,3,0,1,0,0,0,1,0,0,0,0,0,0,0,0,3,3,0,1,0,0,0,0,2,2,0,0,2,0,0,0
        };

        private static readonly int[] table2 =
        {
            0,0,0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,2,2,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,2,0,0,0,0,0,0,0,0,0,2,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0
        };

        /** Converts objects in a binary image with pixel values of
            'foreground' (255 or 0) to single pixel skeletons. */
        public new void skeletonize(int foreground)
        {
            if (!(foreground == 255 || foreground == 0))
                throw new ArgumentException("Skeletonize: foreground must be 255 or 0");
            this.foreground = foreground;
            bool edgePixels = hasEdgePixels();
            BinaryProcessor ip2 = expand(edgePixels);
            ip2.skeletonize2(foreground);
            shrink(ip2, edgePixels);
        }

        /** Converts black objects in a binary image to single pixel skeletons. */
        public new void skeletonize()
        {
            int fg = parent.isInvertedLut() ? 255 : 0;
            skeletonize(fg);
        }

        private void skeletonize2(int foreground)
        {
            this.foreground = foreground;
            int pass = 0;
            int pixelsRemoved;
            resetRoi();
            int background = 255 - foreground;
            setColor(background);
            moveTo(0, 0); lineTo(0, height - 1);
            moveTo(0, 0); lineTo(width - 1, 0);
            moveTo(width - 1, 0); lineTo(width - 1, height - 1);
            moveTo(0, height - 1); lineTo(width, height - 1);
            do
            {
                snapshot();
                pixelsRemoved = thin(pass++, table);
                snapshot();
                pixelsRemoved += thin(pass++, table);
            } while (pixelsRemoved > 0);
            do
            {
                snapshot();
                pixelsRemoved = thin(pass++, table2);
                snapshot();
                pixelsRemoved += thin(pass++, table2);
            } while (pixelsRemoved > 0);
        }

        private bool hasEdgePixels()
        {
            int w = getWidth();
            int h = getHeight();
            bool edgePixels = false;
            for (int x = 0; x < w; x++)
            {
                if (getPixel(x, 0) == foreground) edgePixels = true;
                if (getPixel(x, h - 1) == foreground) edgePixels = true;
            }
            for (int y = 0; y < h; y++)
            {
                if (getPixel(0, y) == foreground) edgePixels = true;
                if (getPixel(w - 1, y) == foreground) edgePixels = true;
            }
            return edgePixels;
        }

        private BinaryProcessor expand(bool hasEdgePixels)
        {
            if (hasEdgePixels)
            {
                ByteProcessor ip2 = (ByteProcessor)createProcessor(getWidth() + 2, getHeight() + 2);
                BinaryProcessor bp = new BinaryProcessor(ip2);
                if (foreground == 0)
                {
                    bp.setColor(255);
                    bp.fill();
                }
                bp.insert(this, 1, 1);
                return bp;
            }
            return this;
        }

        private void shrink(ImageProcessor ip2, bool hasEdgePixels)
        {
            if (hasEdgePixels)
            {
                int w = getWidth();
                int h = getHeight();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        putPixel(x, y, ip2.getPixel(x + 1, y + 1));
            }
        }

        int thin(int pass, int[] table)
        {
            int bgColor = foreground == 255 ? 0 : 255;
            int p1, p2, p3, p4, p5, p6, p7, p8, p9;
            byte[] pixels2 = (byte[])getPixelsCopy();
            int v, index, code;
            int offset, rowOffset = width;
            int pixelsRemoved = 0;
            for (int y = yMin; y <= yMax; y++)
            {
                offset = xMin + y * width;
                for (int x = xMin; x <= xMax; x++)
                {
                    p5 = pixels2[offset];
                    v = p5;
                    if (v != bgColor)
                    {
                        p1 = pixels2[offset - rowOffset - 1];
                        p2 = pixels2[offset - rowOffset];
                        p3 = pixels2[offset - rowOffset + 1];
                        p4 = pixels2[offset - 1];
                        p6 = pixels2[offset + 1];
                        p7 = pixels2[offset + rowOffset - 1];
                        p8 = pixels2[offset + rowOffset];
                        p9 = pixels2[offset + rowOffset + 1];
                        index = 0;
                        if (p1 != bgColor) index |= 1;
                        if (p2 != bgColor) index |= 2;
                        if (p3 != bgColor) index |= 4;
                        if (p6 != bgColor) index |= 8;
                        if (p9 != bgColor) index |= 16;
                        if (p8 != bgColor) index |= 32;
                        if (p7 != bgColor) index |= 64;
                        if (p4 != bgColor) index |= 128;
                        code = table[index];
                        if ((pass & 1) == 1)
                        {
                            if (code == 2 || code == 3)
                            {
                                v = bgColor;
                                pixelsRemoved++;
                            }
                        }
                        else
                        {
                            if (code == 1 || code == 3)
                            {
                                v = bgColor;
                                pixelsRemoved++;
                            }
                        }
                    }
                    pixels[offset++] = (byte)v;
                }
            }
            return pixelsRemoved;
        }

        public new void outline()
        {
            process(OUTLINE, 0);
        }
    }
}
