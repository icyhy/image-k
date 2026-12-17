using System;

namespace ImageK.Util
{
    public class ArrayUtil
    {
        private int size;
        private readonly float[] values;
        private bool sorted;

        public void setSize(int si)
        {
            size = si;
        }

        public ArrayUtil(int size)
        {
            this.size = size;
            values = new float[size];
            sorted = false;
        }

        public ArrayUtil(float[] data)
        {
            size = data.Length;
            sorted = false;
            values = data;
        }

        public bool putValue(int pos, float value)
        {
            if (pos >= 0 && pos < values.Length && pos < size)
            {
                values[pos] = value;
                sorted = false;
                return true;
            }
            return false;
        }

        public double getMean()
        {
            if (size <= 0)
                return 0;
            double total = 0;
            for (int i = 0; i < size; i++)
                total += values[i];
            return total / size;
        }

        public double medianSort()
        {
            if (size <= 0)
                return 0;
            if (!sorted)
                sort();
            if (size % 2 == 1)
                return values[size / 2];
            return 0.5f * (values[size / 2 - 1] + values[size / 2]);
        }

        public void sort()
        {
            if (size > 0)
                Array.Sort(values, 0, Math.Min(size, values.Length));
            sorted = true;
        }

        public bool isMaximum(double val)
        {
            int i = 0;
            while (i < size && values[i] <= val)
                i++;
            return i >= size;
        }

        public double getMinimum()
        {
            if (size <= 0)
                return 0;
            double min = values[0];
            for (int i = 1; i < size; i++)
            {
                if (values[i] < min)
                    min = values[i];
            }
            return min;
        }

        public double getMaximum()
        {
            if (size <= 0)
                return 0;
            double max = values[0];
            for (int i = 1; i < size; i++)
            {
                if (values[i] > max)
                    max = values[i];
            }
            return max;
        }

        public double getVariance()
        {
            if (size <= 1)
                return 0;
            double total = 0;
            double total2 = 0;
            for (int i = 0; i < size; i++)
            {
                total += values[i];
                total2 += values[i] * values[i];
            }
            return (total2 - (total * total / size)) / (size - 1);
        }

        public string toString()
        {
            if (size <= 0)
                return "{}";
            string str = "{" + values[0];
            for (int i = 1; i < size; i++)
                str = str + ", " + values[i];
            return str + "}";
        }

        public override string ToString() => toString();
    }
}
