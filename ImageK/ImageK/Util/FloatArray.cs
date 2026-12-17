using System;

namespace ImageK.Util
{
    /** This class implements an expandable float array similar
     * to an ArrayList or Vector but more efficient.
     *  Calls to this class are not synchronized.
     * @author Michael Schmid
    */
    public class FloatArray
    {
        private int _size;
        private float[] data;

        /** Creates a new expandable array with an initial capacity of 100. */
        public FloatArray()
            : this(100)
        {
        }

        /** Creates a new expandable array with specified initial capacity.
         * @throws ArgumentException if the specified initial capacity is less than zero */
        public FloatArray(int initialCapacity)
        {
            if (initialCapacity < 0)
                throw new ArgumentException("Illegal FloatArray Capacity: " + initialCapacity);
            data = new float[initialCapacity];
        }

        /** Returns the number of elements in the array. */
        public int size() => _size;

        /** Removes all elements from this FloatArray. */
        public void clear() => _size = 0;

        /** Returns a float array containing all elements of this FloatArray. */
        public float[] toArray()
        {
            float[] outArr = new float[_size];
            Array.Copy(data, 0, outArr, 0, _size);
            return outArr;
        }

        /** Returns the element at the specified position in this FloatArray.
         *  @throws ArgumentOutOfRangeException - if index is out of range (index < 0 || index >= size()). */
        public float get(int index)
        {
            if (index < 0 || index >= _size)
                throw new ArgumentOutOfRangeException(nameof(index), "FloatArray Index out of Bounds: " + index);
            return data[index];
        }

        /** Returns the last element of this FloatArray.
         *  @throws ArgumentOutOfRangeException - if this FloatArray is empty */
        public float getLast() => get(_size - 1);

        /** Replaces the element at the specified position with the value given.
         *  @return the value previously at the specified position.
         *  @throws ArgumentOutOfRangeException - if index is out of range (index < 0 || index >= size()). */
        public float set(int index, float value)
        {
            if (index < 0 || index >= _size)
                throw new ArgumentOutOfRangeException(nameof(index), "FloatArray Index out of Bounds: " + index);
            float previousValue = data[index];
            data[index] = value;
            return previousValue;
        }

        /** Appends the specified value to the end of this FloatArray. Returns the number of elements after adding. */
        public int add(float value)
        {
            if (_size >= data.Length)
            {
                float[] newData = new float[_size * 2 + 50];
                Array.Copy(data, 0, newData, 0, _size);
                data = newData;
            }
            data[_size++] = value;
            return _size;
        }

        /** Appends the first n values from the specified array to this FloatArray. Returns the number of elements after adding. */
        public int add(float[] a, int n)
        {
            if (_size + n > data.Length)
            {
                float[] newData = new float[_size * 2 + n + 50];
                Array.Copy(data, 0, newData, 0, _size);
                data = newData;
            }
            Array.Copy(a, 0, data, _size, n);
            _size += n;
            return _size;
        }

        /** Deletes the last n element from this FloatArray. n may be larger than the number of elements; in that
         *  case, all elements are removed. */
        public void removeLast(int n)
        {
            _size -= Math.Min(n, _size);
        }

        /** Trims the capacity of this FloatArray instance to be its current size,
         *  minimizing the storage of the FloatArray instance. */
        public void trimToSize()
        {
            data = toArray();
        }
    }
}
