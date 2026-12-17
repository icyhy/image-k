using System;

namespace ImageK.Process
{
    /** ColorSpaceConverter: RGB / XYZ / CIE L*a*b* / HSB / xyY conversions. */
    public class ColorSpaceConverter
    {
        public double[] D50 = { 96.4212, 100.0, 82.5188 };
        public double[] D55 = { 95.6797, 100.0, 92.1481 };
        public double[] D65 = { 95.0429, 100.0, 108.8900 };
        public double[] D75 = { 94.9722, 100.0, 122.6394 };
        public double[] whitePoint;

        public double[] chromaD50 = { 0.3457, 0.3585, 100.0 };
        public double[] chromaD55 = { 0.3324, 0.3474, 100.0 };
        public double[] chromaD65 = { 0.3127, 0.3290, 100.0 };
        public double[] chromaD75 = { 0.2990, 0.3149, 100.0 };
        public double[] chromaWhitePoint;

        public double[][] M =
        {
            new double[] { 0.4124, 0.3576, 0.1805 },
            new double[] { 0.2126, 0.7152, 0.0722 },
            new double[] { 0.0193, 0.1192, 0.9505 }
        };

        public double[][] Mi =
        {
            new double[] {  3.2406, -1.5372, -0.4986 },
            new double[] { -0.9689,  1.8758,  0.0415 },
            new double[] {  0.0557, -0.2040,  1.0570 }
        };

        public ColorSpaceConverter()
        {
            whitePoint = D65;
            chromaWhitePoint = chromaD65;
        }

        public ColorSpaceConverter(string white)
        {
            whitePoint = D65;
            chromaWhitePoint = chromaD65;
            if (string.Equals(white, "d50", StringComparison.OrdinalIgnoreCase))
            {
                whitePoint = D50;
                chromaWhitePoint = chromaD50;
            }
            else if (string.Equals(white, "d55", StringComparison.OrdinalIgnoreCase))
            {
                whitePoint = D55;
                chromaWhitePoint = chromaD55;
            }
            else if (string.Equals(white, "d65", StringComparison.OrdinalIgnoreCase))
            {
                whitePoint = D65;
                chromaWhitePoint = chromaD65;
            }
            else if (string.Equals(white, "d75", StringComparison.OrdinalIgnoreCase))
            {
                whitePoint = D75;
                chromaWhitePoint = chromaD75;
            }
            else
                throw new ArgumentException("Invalid white point");
        }

        public int[] HSBtoRGB(double H, double S, double B)
        {
            float hue = (float)H;
            float saturation = (float)S;
            float brightness = (float)B;
            int r = 0, g = 0, b = 0;
            if (saturation == 0)
            {
                r = g = b = (int)(brightness * 255.0f + 0.5f);
            }
            else
            {
                float h = (hue - (float)Math.Floor(hue)) * 6.0f;
                float f = h - (float)Math.Floor(h);
                float p = brightness * (1.0f - saturation);
                float q = brightness * (1.0f - saturation * f);
                float t = brightness * (1.0f - (saturation * (1.0f - f)));
                switch ((int)h)
                {
                    case 0: r = (int)(brightness * 255.0f + 0.5f); g = (int)(t * 255.0f + 0.5f); b = (int)(p * 255.0f + 0.5f); break;
                    case 1: r = (int)(q * 255.0f + 0.5f); g = (int)(brightness * 255.0f + 0.5f); b = (int)(p * 255.0f + 0.5f); break;
                    case 2: r = (int)(p * 255.0f + 0.5f); g = (int)(brightness * 255.0f + 0.5f); b = (int)(t * 255.0f + 0.5f); break;
                    case 3: r = (int)(p * 255.0f + 0.5f); g = (int)(q * 255.0f + 0.5f); b = (int)(brightness * 255.0f + 0.5f); break;
                    case 4: r = (int)(t * 255.0f + 0.5f); g = (int)(p * 255.0f + 0.5f); b = (int)(brightness * 255.0f + 0.5f); break;
                    default: r = (int)(brightness * 255.0f + 0.5f); g = (int)(p * 255.0f + 0.5f); b = (int)(q * 255.0f + 0.5f); break;
                }
            }
            return new int[] { r, g, b };
        }

        public int[] HSBtoRGB(double[] HSB)
        {
            return HSBtoRGB(HSB[0], HSB[1], HSB[2]);
        }

        public int[] LABtoRGB(double L, double a, double b)
        {
            return XYZtoRGB(LABtoXYZ(L, a, b));
        }

        public int[] LABtoRGB(double[] Lab)
        {
            return XYZtoRGB(LABtoXYZ(Lab));
        }

        public double[] LABtoXYZ(double L, double a, double b)
        {
            double[] result = new double[3];

            double y = (L + 16.0) / 116.0;
            double y3 = Math.Pow(y, 3.0);
            double x = (a / 500.0) + y;
            double x3 = Math.Pow(x, 3.0);
            double z = y - (b / 200.0);
            double z3 = Math.Pow(z, 3.0);

            y = y3 > 0.008856 ? y3 : (y - (16.0 / 116.0)) / 7.787;
            x = x3 > 0.008856 ? x3 : (x - (16.0 / 116.0)) / 7.787;
            z = z3 > 0.008856 ? z3 : (z - (16.0 / 116.0)) / 7.787;

            result[0] = x * whitePoint[0];
            result[1] = y * whitePoint[1];
            result[2] = z * whitePoint[2];

            return result;
        }

        public double[] LABtoXYZ(double[] Lab)
        {
            return LABtoXYZ(Lab[0], Lab[1], Lab[2]);
        }

        public double[] RGBtoHSB(int R, int G, int B)
        {
            int cmax = R > G ? R : G;
            if (B > cmax) cmax = B;
            int cmin = R < G ? R : G;
            if (B < cmin) cmin = B;
            double brightness = cmax / 255.0;
            double saturation = cmax != 0 ? (double)(cmax - cmin) / cmax : 0.0;
            double hue = 0.0;
            if (saturation != 0.0)
            {
                double redc = (double)(cmax - R) / (cmax - cmin);
                double greenc = (double)(cmax - G) / (cmax - cmin);
                double bluec = (double)(cmax - B) / (cmax - cmin);
                if (R == cmax) hue = bluec - greenc;
                else if (G == cmax) hue = 2.0 + redc - bluec;
                else hue = 4.0 + greenc - redc;
                hue /= 6.0;
                if (hue < 0.0) hue += 1.0;
            }
            return new double[] { hue, saturation, brightness };
        }

        public double[] RGBtoHSB(int[] RGB)
        {
            return RGBtoHSB(RGB[0], RGB[1], RGB[2]);
        }

        public double[] RGBtoLAB(int rgb)
        {
            int r = (rgb & 0xff0000) >> 16;
            int g = (rgb & 0xff00) >> 8;
            int b = rgb & 0xff;
            return XYZtoLAB(RGBtoXYZ(r, g, b));
        }

        public double[] RGBtoLAB(int[] RGB)
        {
            return XYZtoLAB(RGBtoXYZ(RGB));
        }

        public double[] RGBtoXYZ(int R, int G, int B)
        {
            double[] result = new double[3];

            double r = R / 255.0;
            double g = G / 255.0;
            double b = B / 255.0;

            r = r <= 0.04045 ? r / 12.92 : Math.Pow((r + 0.055) / 1.055, 2.4);
            g = g <= 0.04045 ? g / 12.92 : Math.Pow((g + 0.055) / 1.055, 2.4);
            b = b <= 0.04045 ? b / 12.92 : Math.Pow((b + 0.055) / 1.055, 2.4);

            r *= 100.0;
            g *= 100.0;
            b *= 100.0;

            result[0] = (r * M[0][0]) + (g * M[0][1]) + (b * M[0][2]);
            result[1] = (r * M[1][0]) + (g * M[1][1]) + (b * M[1][2]);
            result[2] = (r * M[2][0]) + (g * M[2][1]) + (b * M[2][2]);

            return result;
        }

        public double[] RGBtoXYZ(int[] RGB)
        {
            return RGBtoXYZ(RGB[0], RGB[1], RGB[2]);
        }

        public double[] xyYtoXYZ(double x, double y, double Y)
        {
            double[] result = new double[3];
            if (y == 0)
            {
                result[0] = 0;
                result[1] = 0;
                result[2] = 0;
            }
            else
            {
                result[0] = (x * Y) / y;
                result[1] = Y;
                result[2] = ((1 - x - y) * Y) / y;
            }
            return result;
        }

        public double[] xyYtoXYZ(double[] xyY)
        {
            return xyYtoXYZ(xyY[0], xyY[1], xyY[2]);
        }

        public double[] XYZtoLAB(double X, double Y, double Z)
        {
            double x = X / whitePoint[0];
            double y = Y / whitePoint[1];
            double z = Z / whitePoint[2];

            x = x > 0.008856 ? Math.Pow(x, 1.0 / 3.0) : (7.787 * x) + (16.0 / 116.0);
            y = y > 0.008856 ? Math.Pow(y, 1.0 / 3.0) : (7.787 * y) + (16.0 / 116.0);
            z = z > 0.008856 ? Math.Pow(z, 1.0 / 3.0) : (7.787 * z) + (16.0 / 116.0);

            double[] result = new double[3];
            result[0] = (116.0 * y) - 16.0;
            result[1] = 500.0 * (x - y);
            result[2] = 200.0 * (y - z);
            return result;
        }

        public double[] XYZtoLAB(double[] XYZ)
        {
            return XYZtoLAB(XYZ[0], XYZ[1], XYZ[2]);
        }

        public int[] XYZtoRGB(double X, double Y, double Z)
        {
            int[] result = new int[3];

            double x = X / 100.0;
            double y = Y / 100.0;
            double z = Z / 100.0;

            double r = (x * Mi[0][0]) + (y * Mi[0][1]) + (z * Mi[0][2]);
            double g = (x * Mi[1][0]) + (y * Mi[1][1]) + (z * Mi[1][2]);
            double b = (x * Mi[2][0]) + (y * Mi[2][1]) + (z * Mi[2][2]);

            r = r > 0.0031308 ? (1.055 * Math.Pow(r, 1.0 / 2.4)) - 0.055 : r * 12.92;
            g = g > 0.0031308 ? (1.055 * Math.Pow(g, 1.0 / 2.4)) - 0.055 : g * 12.92;
            b = b > 0.0031308 ? (1.055 * Math.Pow(b, 1.0 / 2.4)) - 0.055 : b * 12.92;

            if (r < 0) r = 0;
            if (g < 0) g = 0;
            if (b < 0) b = 0;
            if (r > 1) r = 1;
            if (g > 1) g = 1;
            if (b > 1) b = 1;

            result[0] = (int)Math.Round(r * 255, MidpointRounding.AwayFromZero);
            result[1] = (int)Math.Round(g * 255, MidpointRounding.AwayFromZero);
            result[2] = (int)Math.Round(b * 255, MidpointRounding.AwayFromZero);

            return result;
        }

        public int[] XYZtoRGB(double[] XYZ)
        {
            return XYZtoRGB(XYZ[0], XYZ[1], XYZ[2]);
        }

        public double[] XYZtoxyY(double X, double Y, double Z)
        {
            double[] result = new double[3];
            if ((X + Y + Z) == 0)
            {
                result[0] = chromaWhitePoint[0];
                result[1] = chromaWhitePoint[1];
                result[2] = chromaWhitePoint[2];
            }
            else
            {
                result[0] = X / (X + Y + Z);
                result[1] = Y / (X + Y + Z);
                result[2] = Y;
            }
            return result;
        }

        public double[] XYZtoxyY(double[] XYZ)
        {
            return XYZtoxyY(XYZ[0], XYZ[1], XYZ[2]);
        }

        /** Converts an RGB image into a Lab stack. */
        public ImagePlus RGBToLab(ImagePlus img)
        {
            ColorProcessor cp = (ColorProcessor)img.getProcessor();
            ColorSpaceConverter converter = new ColorSpaceConverter();
            int[] pixels = (int[])cp.getPixels();
            int w = cp.getWidth();
            int h = cp.getHeight();
            ImageStack stack = new ImageStack(w, h);
            FloatProcessor L = new FloatProcessor(w, h);
            FloatProcessor a = new FloatProcessor(w, h);
            FloatProcessor b = new FloatProcessor(w, h);
            stack.addSlice("L*", L);
            stack.addSlice("a*", a);
            stack.addSlice("b*", b);
            for (int i = 0; i < pixels.Length; i++)
            {
                double[] values = converter.RGBtoLAB(pixels[i]);
                L.setf(i, (float)values[0]);
                a.setf(i, (float)values[1]);
                b.setf(i, (float)values[2]);
            }
            L.resetMinAndMax();
            a.resetMinAndMax();
            b.resetMinAndMax();
            ImagePlus img2 = new ImagePlus("Lab_" + img.getTitle(), stack);
            img2.setDimensions(3, 1, 1);
            var ci = new CompositeImage(img2, IJ.GRAYSCALE);
            ci.resetDisplayRanges();
            return ci;
        }

        /** Converts a Lab stack into an RGB image. */
        public ImagePlus LabToRGB(ImagePlus img)
        {
            int w = img.getWidth();
            int h = img.getHeight();
            ImageStack stack = img.getStack();
            FloatProcessor L = (FloatProcessor)stack.getProcessor(1);
            FloatProcessor a = (FloatProcessor)stack.getProcessor(2);
            FloatProcessor b = (FloatProcessor)stack.getProcessor(3);
            ColorProcessor cp = new ColorProcessor(w, h);
            ColorSpaceConverter converter = new ColorSpaceConverter();
            double[] dvalues = new double[3];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    dvalues[0] = L.getf(x, y);
                    dvalues[1] = a.getf(x, y);
                    dvalues[2] = b.getf(x, y);
                    int[] values = converter.LABtoRGB(dvalues);
                    cp.putPixel(x, y, values);
                }
            }
            return new ImagePlus(img.getTitle(), cp);
        }
    }
}
