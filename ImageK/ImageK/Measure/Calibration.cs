#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Calibration.cs
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/9 19:00:12
 * 版本：V1.0.0
 * 描述：
 *
 * ----------------------------------------------------------------
 * 修改人：
 * 时间：
 * 修改说明：
 *
 * 版本：V1.0.1
 *----------------------------------------------------------------*/
#endregion << 版 本 注 释 >>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ImageK.Plugin.Filter;

namespace ImageK.Measure
{
    /// <summary>
    /// Calibration objects contain an image's spatial and density calibration data.
    /// </summary>
    public class Calibration
    {
        public const int STRAIGHT_LINE = 0, POLY2 = 1, POLY3 = 2, POLY4 = 3,
            EXPONENTIAL = 4, POWER = 5, LOG = 6, RODBARD = 7, GAMMA_VARIATE = 8, LOG2 = 9, RODBARD2 = 10,
            EXP_WITH_OFFSET = 11, GAUSSIAN = 12, EXP_RECOVERY = 13;
        public const int NONE = 20, UNCALIBRATED_OD = 21, CUSTOM = 22;
        public const string DEFAULT_VALUE_UNIT = "Gray Value";
        private const int UNKNOWN = 0;

        /** Pixel width in 'unit's */
        public double pixelWidth = 1.0;

        /** Pixel height in 'unit's */
        public double pixelHeight = 1.0;

        /** Pixel depth in 'unit's */
        public double pixelDepth = 1.0;

        /** Frame interval in 'timeUnit's */
        public double frameInterval;

        /** Frame rate in frames per second */
        public double fps;

        /** Loop back and forth when animating stack */
        private static bool loopBackAndForth;
        public bool loop = loopBackAndForth;

        /** X origin in pixels. */
        public double xOrigin;

        /** Y origin in pixels. */
        public double yOrigin;

        /** Z origin in pixels. */
        public double zOrigin;

        /** Plugin writers can use this string to store information about the
			image. This string is saved in the TIFF header if it is not longer
			than 64 characters and it contains no '=' or '\n' characters. */
        public string info;

        /** Calibration function coefficients */
        private double[] coefficients;

        /* Default distance unit (e.g. 'cm', 'inch') */
        private string unit = "pixel";

        /* Y distance unit */
        private string yunit;

        /* Z distance unit */
        private string zunit;

        /* Pixel value unit (e.g. 'gray level', 'OD') */
        private string valueUnit = DEFAULT_VALUE_UNIT;

        /* Unit of time (e.g. 'sec', 'msec') */
        private string timeUnit = "sec";

        /* Calibration function ID */
        private int function = NONE;

        /* Calibration table */
        private float[] cTable;

        private bool invertedLut;
        private int bitDepth = UNKNOWN;
        private bool _zeroClip;
        private bool invertY;

		/** Constructs a new Calibration object using the default values. */
		public Calibration(ImagePlus imp)
        {
            if (imp != null)
            {
                bitDepth = imp.getBitDepth();
                if (bitDepth != UNKNOWN)
                    invertedLut = imp.isInvertedLut();
            }
        }

        /** Constructs a new Calibration object using the default values.
        For density calibration, the image is assumed to be 8-bits. */
        public Calibration()
        {
        }

        /** Returns 'true' if this image is spatially calibrated. */
        public bool scaled()
        {
            return pixelWidth != 1.0 || pixelHeight != 1.0 || pixelDepth != 1.0 || !unit.Equals("pixel");
        }

        /** Returns 'true' if this image is spatially calibrated or has offsets. */
        public bool scaledOrOffset()
        {
            return pixelWidth!=1.0 || pixelHeight!=1.0 || pixelDepth!=1.0
                || xOrigin!=0.0 || yOrigin!=0.0 || zOrigin!=0.0;
        }

        /** Sets the default length unit (e.g. "mm", "inch"). */
        public void setUnit(String unit)
        {
            this.unit = sanitizeUnit(unit);
        }

        /** Sets the X length unit. */
        public void setXUnit(String unit)
        {
            setUnit(unit);
        }

        /** Sets the Y length unit. */
        public void setYUnit(String unit)
        {
            if (unit==null || unit.Equals(""))
                yunit = null;
            else
                yunit = sanitizeUnit(unit);
        }

        /** Sets the Z length unit. */
        public void setZUnit(String unit)
        {
            if (unit==null || unit.Equals(""))
                zunit = null;
            else
                zunit = sanitizeUnit(unit);
        }

        private static String sanitizeUnit(String unit)
        {
            if (unit==null || unit.Equals(""))
                return "pixel";
            else if (unit.Equals("um"))
                unit = "\u00B5m";
            else if (unit.Equals("A"))
                unit = ""+IJ.angstromSymbol;
            return unit;
        }

        /** Returns the default length unit (e.g. "micron", "inch"). */
        public String getUnit()
        {
            return unit;
        }

        /** Returns the X length unit. */
        public String getXUnit()
        {
            return unit;
        }

        /** Returns the Y length unit, or the default unit if 'yunit' is null. */
        public String getYUnit()
        {
            return yunit!=null ? yunit : unit;
        }

        /** Returns the Z length unit, or the default unit if 'zunit' is null. */
        public String getZUnit()
        {
            return zunit!=null ? zunit : unit;
        }

        /** Returns the plural form of the unit passed as argument (e.g. "micron" gives "microns", "inch" gives "inches"). */
        private static String pluralForm(String unit)
        {
            String units;
            if (unit.Equals("pixel"))
                units = "pixels";
            else if (unit.Equals("micron"))
                units = "microns";
            else if (unit.Equals("inch"))
                units = "inches";
            else
                units = unit;
            return units;
        }

        /** Returns the plural form of the length unit (e.g. "microns", "inches"). */
        public String getUnits()
        {
            return pluralForm(getUnit());
        }

        /** Returns the plural form of the X length unit (e.g. "microns", "inches"), or of the default unit if 'xunit' is null. */
        public String getXUnits()
        {
            return pluralForm(getXUnit());
        }

        /** Returns the plural form of the Y length unit (e.g. "microns", "inches"), or of the default unit if 'yunit' is null. */
        public String getYUnits()
        {
            return pluralForm(getYUnit());
        }

        /** Returns the plural form of the Z length unit (e.g. "microns", "inches"), or of the default unit if 'zunit' is null. */
        public String getZUnits()
        {
            return pluralForm(getZUnit());
        }

        /** Sets the time unit (e.g. "sec", "msec"). */
        public void setTimeUnit(String unit)
        {
            if (unit==null || unit.Equals(""))
                timeUnit = "sec";
            else
                timeUnit = unit;
        }

        /** Returns the distance unit (e.g. "sec", "msec"). */
        public String getTimeUnit()
        {
            return timeUnit;
        }

        /** Converts a x-coodinate in pixels to physical units (e.g. mm). */
        public double getX(double x)
        {
            return (x-xOrigin)*pixelWidth;
        }

        /** Converts a y-coordinate in pixels to physical units (e.g. mm). */
        public double getY(double y)
        {
            return (y-yOrigin)*pixelHeight;
        }

        /** Converts a y-coordinate in pixels to physical units (e.g. mm),
            taking into account the invertY and global "Invert Y Coordinates" flags. */
        public double getY(double y, int imageHeight)
        {
            if (invertY || (Analyzer.getMeasurements()&Measurements.INVERT_Y)!=0)
            {
                if (yOrigin!=0.0)
                    return (yOrigin-y)*pixelHeight;
                else
                    return (imageHeight-y-1)*pixelHeight;
            }
            else
                return (y-yOrigin)*pixelHeight;
        }

        /** Converts a z-coordinate in pixels to physical units (e.g. mm). */
        public double getZ(double z)
        {
            return (z-zOrigin)*pixelDepth;
        }

        /** Converts a x-coordinate in physical units to pixels. */
        public double getRawX(double x)
        {
            return x/pixelWidth + xOrigin;
        }

        /** Converts a y-coodinate in physical units to pixels. */
        public double getRawY(double y)
        {
            return y/pixelHeight + yOrigin;
        }

        /** Converts a z-coodinate in physical units to pixels. */
        public double getRawZ(double z)
        {
            return z/pixelDepth + zOrigin;
        }

        /** Converts a y-coodinate in physical units to pixels,
            taking into account the 'invertY' flag. */
        public double getRawY(double y, int imageHeight)
        {
            if (invertY || (Analyzer.getMeasurements()&Measurements.INVERT_Y)!=0)
            {
                if (yOrigin!=0.0)
                    return yOrigin-y/pixelHeight;
                else
                    return imageHeight -y/pixelHeight - 1;
            }
            else
                return y/pixelHeight + yOrigin;
        }

        /** Sets the calibration function,  coefficient table and unit (e.g. "OD"). */
        public void setFunction(int function, double[] coefficients, String unit)
        {
            setFunction(function, coefficients, unit, false);
        }

        public void setFunction(int function, double[] coefficients, String unit, bool zeroClip)
        {
            if (function==NONE)
            { disableDensityCalibration(); return; }
            if (coefficients==null && function>=STRAIGHT_LINE && function<=EXP_RECOVERY)
                return;
            this.function = function;
            this.coefficients = coefficients;
            this._zeroClip = zeroClip;
            if (unit!=null)
                valueUnit = unit;
            cTable = null;
        }

        /** Disables the density calibation if the specified image has a differenent bit depth. */
        public void setImage(ImagePlus imp)
        {
            if (imp==null)
                return;
            int type = imp.getType();
            int newBitDepth = imp.getBitDepth();
            if (newBitDepth==16 && imp.getLocalCalibration().isSigned16Bit())
            {
                double[] coeff = new double[2]; coeff[0] = -32768.0; coeff[1] = 1.0;
                setFunction(Calibration.STRAIGHT_LINE, coeff, DEFAULT_VALUE_UNIT);
            }
            else if ((newBitDepth!=bitDepth&&bitDepth!=UNKNOWN) || type==ImagePlus.GRAY32 || type==ImagePlus.COLOR_RGB)
            {
                String saveUnit = valueUnit;
                disableDensityCalibration();
                if (type==ImagePlus.GRAY32) valueUnit = saveUnit;
            }
            bitDepth = newBitDepth;
        }

        public void disableDensityCalibration()
        {
            function = NONE;
            coefficients = null;
            cTable = null;
            valueUnit = DEFAULT_VALUE_UNIT;
        }

        /** Returns the value unit. */
        public String getValueUnit()
        {
            return valueUnit;
        }

        /** Sets the value unit. */
        public void setValueUnit(String unit)
        {
            if (unit!=null)
                valueUnit = unit;
        }

        /** Returns the calibration function coefficients. */
        public double[] getCoefficients()
        {
            return coefficients;
        }

        /** Returns true if this image is density calibrated. */
        public bool calibrated()
        {
            return function!=NONE;
        }

        /** Returns the calibration function ID. */
        public int getFunction()
        {
            return function;
        }

        /** Returns the calibration table. With 8-bit images,
            the table has a length of 256. With 16-bit images,
            the length is 65536. */
        public float[] getCTable()
        {
            if (cTable==null)
                makeCTable();
            return cTable;
        }

        /** Sets the calibration table. With 8-bit images, the table must 
            have a length of 256. With 16-bit images, it must be 65536. */
        public void setCTable(float[] table, String unit)
        {
            if (table==null)
            {
                disableDensityCalibration();
                return;
            }
            if (bitDepth==UNKNOWN)
            {
                if (table.Length==256)
                    bitDepth = 8;
                else if (table.Length==65536)
                    bitDepth = 16;
            }
            if (bitDepth==16 && table.Length!=65536)
                throw new ArgumentException("Table.length!=65536");
            cTable = table;
            function = CUSTOM;
            coefficients = null;
            _zeroClip = false;
            if (unit!=null) valueUnit = unit;
        }

        void makeCTable()
        {
            if (bitDepth==16)
            { make16BitCTable(); return; }
            if (bitDepth==UNKNOWN)
                bitDepth = 8;
            if (bitDepth!=8)
                return;
            if (function==UNCALIBRATED_OD)
            {
                cTable = new float[256];
                for (int i = 0; i<256; i++)
                    cTable[i] = (float)od(i);
            }
            else if (function>=STRAIGHT_LINE && function<=EXP_RECOVERY && coefficients!=null)
            {
                cTable = new float[256];
                double value;
                for (int i = 0; i<256; i++)
                {
                    value = CurveFitter.f(function, coefficients, i);
                    if (_zeroClip && value<0.0)
                        cTable[i] = 0f;
                    else
                        cTable[i] = (float)value;
                }
            }
            else
                cTable = null;
        }

        void make16BitCTable()
        {
            if (function>=STRAIGHT_LINE && function<=EXP_RECOVERY && coefficients!=null)
            {
                cTable = new float[65536];
                for (int i = 0; i<65536; i++)
                    cTable[i] = (float)CurveFitter.f(function, coefficients, i);
            }
            else
                cTable = null;
        }

        double od(double v)
        {
            if (invertedLut)
            {
                if (v==255.0) v = 254.5;
                return 0.434294481*Math.Log(255.0/(255.0-v));
            }
            else
            {
                if (v==0.0) v = 0.5;
                return 0.434294481*Math.Log(255.0/v);
            }
        }


        /** Converts a raw pixel value to a density calibrated value. */
        public double getCValue(int value)
        {
            if (function==NONE)
                return value;
            if (function>=STRAIGHT_LINE && function<=EXP_RECOVERY && coefficients!=null)
            {
                double v = CurveFitter.f(function, coefficients, value);
                if (_zeroClip && v<0.0)
                    return 0.0;
                else
                    return v;
            }
            if (cTable==null)
                makeCTable();
            if (cTable!=null && value>=0 && value<cTable.Length)
                return cTable[value];
            else
                return value;
        }

        /** Converts a raw pixel value to a density calibrated value. */
        public double getCValue(double value)
        {
            if (function == NONE)
                return value;
            else
            {
                if (function >= STRAIGHT_LINE && function <= EXP_RECOVERY && coefficients != null)
                {
                    double v = CurveFitter.f(function, coefficients, value);
                    if (_zeroClip && v < 0.0)
                        return 0.0;
                    else
                        return v;
                }
                else
                    return getCValue((int)value);
            }
        }

        /** Converts a density calibrated value into a raw pixel value. */
        public double getRawValue(double value)
        {
            if (function == NONE)
                return value;
            if (function == STRAIGHT_LINE && coefficients != null && coefficients.Length == 2 && coefficients[1] != 0.0)
                return (value - coefficients[0]) / coefficients[1];
            if (cTable == null)
                makeCTable();
            float fvalue = (float)value;
            float smallestDiff = float.MaxValue;
            float diff;
            int index = 0;
            for (int i = 0; i < cTable.Length; i++)
            {
                diff = fvalue - cTable[i];
                if (diff < 0f) diff = -diff;
                if (diff < smallestDiff)
                {
                    smallestDiff = diff;
                    index = i;
                }
            }
            return index;
        }

        /** Returns a clone of this object. */
        public Calibration copy()
        {
            return (Calibration)clone();
        }

        public object clone()
        {
            //todo:
            return this.MemberwiseClone();
        }

        /** Compares two Calibration objects for equality. */
        public bool equals(Calibration cal)
        {
            if (cal==null)
                return false;
            bool equal = true;
            if (cal.pixelWidth!=pixelWidth || cal.pixelHeight!=pixelHeight || cal.pixelDepth!=pixelDepth)
                equal = false;
            if (!cal.unit.Equals(unit))
                equal = false;
            if (!cal.valueUnit.Equals(valueUnit) || cal.function!=function)
                equal = false;
            return equal;
        }

        /** Returns true if this is a signed 16-bit image. */
        public bool isSigned16Bit()
        {
            return (bitDepth == 16 && function >= STRAIGHT_LINE && function <= EXP_RECOVERY && coefficients != null
                    && coefficients[0] == -32768.0 && coefficients[1] == 1.0);
        }

        /** Sets up a calibration function that subtracts 32,768 from pixel values. */
        public void setSigned16BitCalibration()
        {
            double[] coeff = new double[2];
            coeff[0] = -32768.0;
            coeff[1] = 1.0;
            setFunction(STRAIGHT_LINE, coeff, "Gray Value");
        }

        /** Returns true if zero clipping is enabled. */
        public bool zeroClip()
        {
            return _zeroClip;
        }

        /** Sets the 'invertY' flag. */
        public void setInvertY(bool invertYCoordinates)
        {
            invertY = invertYCoordinates;
        }

        /** Returns the 'invertY' flag. */
        public bool getInvertY()
        {
            return invertY;
        }

        /** Set the default state of the animation "Loop back and forth" flag */
        public static void setLoopBackAndForth(bool loop)
        {
            loopBackAndForth = loop;
        }

        public String toString()
        {
            return
                "w=" + pixelWidth
                     + ", h=" + pixelHeight
                     + ", d=" + pixelDepth
                     + ", unit=" + unit
                     + ", f=" + function
                     + ", nc=" + (coefficients!=null ? ""+coefficients.Length : "null")
                     + ", table=" + (cTable!=null ? ""+cTable.Length : "null")
                     + ", vunit=" + valueUnit
                     + ", bd=" + bitDepth;
        }
    }
}

