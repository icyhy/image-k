using System;
using System.Globalization;

namespace ImageK.Macros
{
    public class Variable : ICloneable
    {
        public const int VALUE = 0, ARRAY = 1, STRING = 2;

        internal int symTabIndex;
        private double value;
        private string? str;
        private Variable[]? array;
        private int arraySize;

        public Variable()
        {
        }

        public Variable(double value)
        {
            this.value = value;
        }

        public Variable(string? str)
        {
            this.str = str;
        }

        public Variable(Variable[]? array)
        {
            this.array = array;
        }

        internal Variable(int symTabIndex, double value, string? str)
        {
            this.symTabIndex = symTabIndex;
            this.value = value;
            this.str = str;
        }

        internal Variable(int symTabIndex, double value, string? str, Variable[]? array)
        {
            this.symTabIndex = symTabIndex;
            this.value = value;
            this.str = str;
            this.array = array;
        }

        internal Variable(byte[] array)
        {
            this.array = new Variable[array.Length];
            for (int i = 0; i < array.Length; i++)
                this.array[i] = new Variable(array[i] & 255);
        }

        internal Variable(int[] array)
        {
            this.array = new Variable[array.Length];
            for (int i = 0; i < array.Length; i++)
                this.array[i] = new Variable(array[i]);
        }

        internal Variable(double[] array)
        {
            this.array = new Variable[array.Length];
            for (int i = 0; i < array.Length; i++)
                this.array[i] = new Variable(array[i]);
        }

        public double getValue()
        {
            if (str != null)
                return convertToDouble();
            return value;
        }

        public double convertToDouble()
        {
            if (str == null) return value;
            string s = str.Trim();
            if (s.Equals("NaN", StringComparison.Ordinal)) return double.NaN;
            if (s.Equals("Infinity", StringComparison.Ordinal)) return double.PositiveInfinity;
            if (s.Equals("-Infinity", StringComparison.Ordinal)) return double.NegativeInfinity;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                ? d
                : double.NaN;
        }

        public void setValue(double value)
        {
            this.value = value;
            str = null;
            array = null;
        }

        public string? getString()
        {
            return str;
        }

        public void setString(string? str)
        {
            this.str = str;
            value = 0.0;
            array = null;
        }

        public Variable[]? getArray()
        {
            return array;
        }

        public void setArray(Variable[]? array)
        {
            this.array = array;
            value = 0.0;
            str = null;
            arraySize = 0;
        }

        public void setArraySize(int size)
        {
            if (array == null)
                size = 0;
            else if (size > array.Length)
                size = array.Length;
            arraySize = size;
        }

        public int getArraySize()
        {
            int size = array != null ? array.Length : 0;
            if (arraySize > 0 && arraySize <= size) size = arraySize;
            return size;
        }

        public int getType()
        {
            if (array != null)
                return ARRAY;
            if (str != null)
                return STRING;
            return VALUE;
        }

        public override string ToString()
        {
            if (array != null)
                return "array[" + array.Length + "]";
            if (str != null)
            {
                string s = str;
                if (s.Length > 80)
                    s = s.Substring(0, 80) + "...";
                s = s.Replace("\n", " | ");
                return "\"" + s + "\"";
            }
            if (!double.IsNaN(value) && !double.IsInfinity(value) && value == (int)value)
                return ((int)value).ToString(CultureInfo.InvariantCulture);
            return IJ.d2s(value, 4);
        }

        public object Clone()
        {
            return MemberwiseClone();
        }

        public Variable clone()
        {
            return (Variable)Clone();
        }
    }
}
