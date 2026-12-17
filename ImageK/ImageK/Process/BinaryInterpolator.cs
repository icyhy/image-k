using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Plugin.Filter;

namespace ImageK.Process
{
    /*
     * This plugin takes a binary stack as input, where some slices are
     * labeled (i.e. contain white regions), and some are not. The unlabeled
     * regions are interpolated by weighting the signed integer distance
     * transformed labeled slices.
     */
    public class BinaryInterpolator
    {
        private int[][] idt;
        private int w, h;

        public void run(ImagePlus image, Roi[] rois)
        {
            w = image.getWidth();
            h = image.getHeight();
            ImageStack stack = new ImageStack(w, h);
            int firstIndex = -1, lastIndex = -1;
            for (int i = 1; i < rois.Length; i++)
            {
                if (rois[i] != null)
                {
                    firstIndex = (firstIndex == -1) ? i : firstIndex;
                    lastIndex = i;
                }
            }
            if (firstIndex == -1)
            {
                IJ.error("ROI Interpolator", "At least one selection required.");
                return;
            }

            for (int i = firstIndex; i <= lastIndex; i++)
            {
                ByteProcessor bp = new ByteProcessor(w, h);
                if (rois[i] != null)
                {
                    Rectangle bounds = rois[i].getBounds();
                    ImageProcessor mask = rois[i].getMask();
                    if (mask != null)
                    {
                        bp.copyBits(mask, bounds.X, bounds.Y, Blitter.ADD);
                    }
                    else
                    {
                        bp.setValue(255);
                        bp.setRoi(bounds);
                        bp.fill();
                    }
                }
                stack.addSlice("", bp);
            }
            run(stack);
            ImagePlus roiImage = new ImagePlus("bla", stack);

            ThresholdToSelection ts = new ThresholdToSelection();
            ts.setup("", roiImage);
            for (int i = firstIndex; i <= lastIndex; i++)
            {
                ImageProcessor bp = stack.getProcessor(1);
                stack.deleteSlice(1);
                int threshold = 255;
                bp.setThreshold(threshold, threshold, ImageProcessor.NO_LUT_UPDATE);
                ts.run(bp);
                rois[i] = roiImage.getRoi();
            }
        }

        public void run(ImageStack stack)
        {
            int sliceCount = stack.size();
            if (sliceCount < 3)
            {
                IJ.error("Too few slices to interpolate!");
                return;
            }

            IJ.ShowStatus("getting signed integer distance transform");
            w = stack.getWidth();
            h = stack.getHeight();
            idt = new int[sliceCount][];
            int first = sliceCount, last = -1;

            for (int z = 0; z < sliceCount; z++)
            {
                idt[z] = getIDT(stack.getProcessor(z + 1).getPixels());
                if (idt[z] != null)
                {
                    if (z < first)
                        first = z;
                    last = z;
                }
            }

            if (first == last || last < 0)
            {
                IJ.error("Not enough to interpolate");
                return;
            }

            IJ.ShowStatus("calculating weights");
            int current = 0, next = first;
            for (int z = first; z < last; z++)
            {
                if (z == next)
                {
                    current = z;
                    for (next = z + 1; idt[next] == null; next++) ;
                    continue;
                }

                byte[] p = (byte[])stack.getProcessor(z + 1).getPixels();
                for (int i = 0; i < w * h; i++)
                {
                    if (0 <= idt[current][i] * (next - z) + idt[next][i] * (z - current))
                        p[i] = 255;
                }
                IJ.showProgress(z - first + 1, last - z);
            }
        }

        private class IDT
        {
            private readonly BinaryInterpolator owner;
            public readonly int[] result;

            public IDT(BinaryInterpolator owner)
            {
                this.owner = owner;
                result = new int[owner.w * owner.h];
                int infinity = (owner.w + owner.h) * 9;
                for (int i = 0; i < result.Length; i++)
                    result[i] = infinity;
            }

            public int init(byte[] p)
            {
                int count = 0;
                int w = owner.w;
                int h = owner.h;
                for (int j = 0; j < h; j++)
                {
                    for (int i = 0; i < w; i++)
                    {
                        int idx = i + w * j;
                        if (owner.isBoundary(p, i, j))
                        {
                            result[idx] = 0;
                            count++;
                        }
                        else if (owner.isJustOutside(p, i, j))
                            result[idx] = -1;
                    }
                }
                return count;
            }

            private void step(int x, int y, int dx, int dy)
            {
                int w = owner.w;
                int h = owner.h;
                if (x + dx < 0 || y + dy < 0 || x + dx >= w || y + dy >= h)
                    return;
                int value = result[x + dx + w * (y + dy)];
                int distance = (dx == 0 || dy == 0 ? 3 : 4);
                value += distance * (value < 0 ? -1 : 1);
                if (Math.Abs(result[x + w * y]) > Math.Abs(value))
                    result[x + w * y] = value;
            }

            public void propagate()
            {
                int w = owner.w;
                int h = owner.h;
                for (int j = 0; j < h; j++)
                {
                    for (int i = 0; i < w; i++)
                    {
                        step(i, j, -1, 0);
                        step(i, j, -1, -1);
                        step(i, j, 0, -1);
                    }
                }
                for (int j = h - 1; j >= 0; j--)
                {
                    for (int i = w - 1; i >= 0; i--)
                    {
                        step(i, j, +1, 0);
                        step(i, j, +1, +1);
                        step(i, j, 0, +1);
                    }
                }
                for (int i = w - 1; i >= 0; i--)
                {
                    for (int j = h - 1; j >= 0; j--)
                    {
                        step(i, j, +1, 0);
                        step(i, j, +1, +1);
                        step(i, j, 0, +1);
                    }
                }
                for (int i = 0; i < w; i++)
                {
                    for (int j = 0; j < h; j++)
                    {
                        step(i, j, -1, 0);
                        step(i, j, -1, -1);
                        step(i, j, 0, -1);
                    }
                }
            }
        }

        private int[] getIDT(object pixels)
        {
            IDT d = new IDT(this);
            if (d.init((byte[])pixels) == 0)
                return null;
            d.propagate();
            return d.result;
        }

        private bool isBoundary(byte[] pixels, int x, int y)
        {
            if (pixels[x + w * y] == 0)
                return false;
            if (x <= 0 || pixels[x - 1 + w * y] == 0)
                return true;
            if (x >= w - 1 || pixels[x + 1 + w * y] == 0)
                return true;
            if (y <= 0 || pixels[x + w * (y - 1)] == 0)
                return true;
            if (y >= h - 1 || pixels[x + w * (y + 1)] == 0)
                return true;
            if (x <= 0 || y <= 0 || pixels[x - 1 + w * (y - 1)] == 0)
                return true;
            if (x <= 0 || y >= h - 1 || pixels[x - 1 + w * (y + 1)] == 0)
                return true;
            if (x >= w - 1 || y <= 0 || pixels[x + 1 + w * (y - 1)] == 0)
                return true;
            if (x >= w - 1 || y >= h - 1 || pixels[x + 1 + w * (y + 1)] == 0)
                return true;
            return false;
        }

        private bool isJustOutside(byte[] pixels, int x, int y)
        {
            if (pixels[x + w * y] != 0)
                return false;
            if (x > 0 && pixels[x - 1 + w * y] != 0)
                return true;
            if (x < w - 1 && pixels[x + 1 + w * y] != 0)
                return true;
            if (y > 0 && pixels[x + w * (y - 1)] != 0)
                return true;
            if (y < h - 1 && pixels[x + w * (y + 1)] != 0)
                return true;
            if (x > 0 && y > 0 && pixels[x - 1 + w * (y - 1)] != 0)
                return true;
            if (x > 0 && y < h - 1 && pixels[x - 1 + w * (y + 1)] != 0)
                return true;
            if (x < w - 1 && y > 0 && pixels[x + 1 + w * (y - 1)] != 0)
                return true;
            if (x < w - 1 && y < h - 1 && pixels[x + 1 + w * (y + 1)] != 0)
                return true;
            return false;
        }
    }
}
