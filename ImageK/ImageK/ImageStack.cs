#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/9 10:32:00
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
using ImageK.Java;
using ImageK.Process;

namespace ImageK
{
    /// <summary>
    /// This class represents an expandable array of images.
    /// </summary>
    public class ImageStack
    {
        const int INITIAL_SIZE = 25;
        const string outOfRange = "Stack argument out of range: ";
        private int bitDepth = 0; //0=unknown
        private int _nSlices = 0;
        private object[] _stack;
        private string[] _label;
        private int _width, _height;
        private Rectangle roi;
        private ColorModel _cm;
        private double min = Double.MaxValue;
        private double max;
        protected float[] cTable;
        private int _viewers;
        private bool _signedInt;

        /** Default constructor. */
        public ImageStack() { }

        /** Creates a new, empty image stack. */
        public ImageStack(int width, int height):this(width, height, null)
        {
        }

        /** Creates a new, empty image stack with a capacity of 'size'.  All
             'size' slices and labels of this image stack are initially null.*/
        public ImageStack(int width, int height, int size)
        {
            this._width = width;
            this._height = height;
            _stack = new Object[size];
            _label = new String[size];
            _nSlices = size;
        }

        /** Creates a new, empty image stack using the specified color model. */
        public ImageStack(int width, int height, ColorModel cm)
        {
            this._width = width;
            this._height = height;
            this._cm = cm;
            _stack = new object[INITIAL_SIZE];
            _label = new string[INITIAL_SIZE];
            _nSlices = 0;
        }

        /** Adds an image in the form of a pixel array to the end of the stack. */
        public virtual void addSlice(string sliceLabel, object pixels)
        {
            if (pixels == null)
                throw new ArgumentException("'pixels' is null!");
            if (!(pixels is Array))
                throw new ArgumentException("'pixels' is not an array");
            int size = _stack.Length;
            _nSlices++;
            if (_nSlices >= size)
            {
                object[] tmp1 = new object[size * 2];
                Array.Copy(_stack,0,tmp1,0,size);
                _stack = tmp1;
                string[] tmp2 = new string[size * 2];
                Array.Copy(_label,0, tmp2,0,size);
                _label = tmp2;
            }
            _stack[_nSlices - 1] = pixels;
            this._label[_nSlices - 1] = sliceLabel;
            if (this.bitDepth == 0)
                setBitDepth(pixels);
        }

        private void setBitDepth(object pixels)
        {
            if (pixels == null)
                return;
            if (pixels is byte[])
                this.bitDepth = 8;

            else if (pixels is short[])
                this.bitDepth = 16;

            else if (pixels is float[])
                this.bitDepth = 32;

            else if (pixels is int[])
                this.bitDepth = 24;
        }

        /**
        * @deprecated
        * Short images are always unsigned.
        */
        public void addUnsignedShortSlice(String sliceLabel, Object pixels)
        {
            addSlice(sliceLabel, pixels);
        }

        /** Adds the image in 'ip' to the end of the stack. */
        public void addSlice(ImageProcessor ip)
        {
            addSlice(null, ip);
        }

        /** Adds the image in 'ip' to the end of the stack, setting
        the string 'sliceLabel' as the slice metadata. */
        public virtual void addSlice(string sliceLabel, ImageProcessor ip)
        {
            ip = convertType(ip);
            if (ip.getWidth() != this._width || ip.getHeight() != this._height)
            {
                if (this._width == 0 && this._height == 0)
                    init(ip.getWidth(), ip.getHeight());
                else
                {
                    ImageProcessor ip2 = ip.createProcessor(this._width, this._height);
                    ip2.insert(ip, 0, 0);
                    ip = ip2;
                }
            }
            if (_nSlices == 0)
            {
                _cm = ip.getColorModel();
                min = ip.getMin();
                max = ip.getMax();
            }
            addSlice(sliceLabel, ip.getPixels());
        }

        private void init(int width, int height)
        {
            this._width = width;
            this._height = height;
            _stack = new object[INITIAL_SIZE];
            _label = new string[INITIAL_SIZE];
        }

        private ImageProcessor convertType(ImageProcessor ip)
        {
            int newBitDepth = ip.getBitDepth();
            if (this.bitDepth == 0)
                this.bitDepth = newBitDepth;
            if (this.bitDepth != newBitDepth)
            {
                switch (this.bitDepth)
                {
                    case 8: ip = ip.convertToByte(true); break;
                    case 16: ip = ip.convertToShort(true); break;
                    case 24: ip = ip.convertToRGB(); break;
                    case 32: ip = ip.convertToFloat(); break;
                }
            }
            return ip;
        }

        /** Adds the image in 'ip' to the stack following slice 'n'. Adds
        the slice to the beginning of the stack if 'n' is zero. */
        public virtual void addSlice(string sliceLabel, ImageProcessor ip, int n)
        {
            if (n < 0 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            addSlice(sliceLabel, ip);
            object tempSlice = _stack[_nSlices - 1];
            string tempLabel = _label[_nSlices - 1];
            int first = n > 0 ? n : 1;
            for (int i = _nSlices - 1; i >= first; i--)
            {
                _stack[i] = _stack[i - 1];
                _label[i] = _label[i - 1];
            }
            _stack[n] = tempSlice;
            _label[n] = tempLabel;
        }

        /** Deletes the specified slice, where {@literal 1<=n<=nslices}. */
        public virtual void deleteSlice(int n)
        {
            if (n < 1 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            if (_nSlices < 1)
                return;
            for (int i = n; i < _nSlices; i++)
            {
                _stack[i - 1] = _stack[i];
                _label[i - 1] = _label[i];
            }
            _stack[_nSlices - 1] = null;
            _label[_nSlices - 1] = null;
            _nSlices--;
        }

        /** Deletes the last slice in the stack. */
        public virtual void deleteLastSlice()
        {
            if (_nSlices > 0)
                deleteSlice(_nSlices);
        }

        public virtual int getWidth()
        {
            return _width;
        }

        public virtual int getHeight()
        {
            return _height;
        }

        public void setRoi(Rectangle roi)
        {
            this.roi = roi;
        }

        public Rectangle getRoi()
        {
            if (roi==null)
                return new Rectangle(0, 0, _width, _height);
            else
                return (roi);
        }

        /** Updates this stack so its attributes, such as min, max,
        calibration table and color model, are the same as 'ip'. */
        public void update(ImageProcessor ip)
        {
            if (ip != null)
            {
                min = ip.getMin();
                max = ip.getMax();
                cTable = ip.getCalibrationTable();
                _cm = ip.getColorModel();
            }
        }

        /** Returns the pixel array for the specified slice, where {@literal 1<=n<=nslices}. */
        public virtual object getPixels(int n)
        {
            if (n < 1 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            return _stack[n - 1];
        }

        /** Assigns a pixel array to the specified slice, where {@literal 1<=n<=nslices}. */
        public virtual void setPixels(object pixels, int n)
        {
            if (n < 1 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            _stack[n - 1] = pixels;
            if (this.bitDepth == 0)
                setBitDepth(pixels);
        }

        /** Returns the stack as an array of 1D pixel arrays. Note
        that the size of the returned array may be greater than
        the number of slices currently in the stack, with
        unused elements set to null. */
        public virtual object[] getImageArray()
        {
            return _stack;
        }

        /** Returns the number of slices in this stack. */
        public virtual int size()
        {
            return getSize();
        }

        public virtual int getSize()
        {
            return _nSlices;
        }
        /** Returns the slice labels as an array of Strings. Note
        that the size of the returned array may be greater than
        the number of slices currently in the stack. Returns null
        if the stack is empty or the label of the first slice is null.  */
        public string[] getSliceLabels()
        {
            if (_nSlices==0 || _label[0]==null)
                return null;
            else
                return _label;
        }

        /** Returns the label of the specified slice, where {@literal 1<=n<=nslices}.
            Returns null if the slice does not have a label or 'n';
            is out of range. For DICOM and FITS stacks, labels may
            contain header information.
        */
        public virtual String getSliceLabel(int n)
        {
            if (n < 1 || n > _nSlices)
                return null;
            else
                return _label[n - 1];
        }

        /** Returns a shortened version (up to the first 60 characters
         * or first newline), with the extension removed, of the specified
         * slice label, or null if the slice does not have a label.
        */
        public String getShortSliceLabel(int n)
        {
            return getShortSliceLabel(n, 60);
        }

        /** Returns a shortened version (up to the first 'max' characters
         * or first newline), with the extension removed, of the specified
         * slice label, or null if the slice does not have a label.
        */
        public String getShortSliceLabel(int n, int max)
        {
            String shortLabel = getSliceLabel(n);
            if (shortLabel == null) return null;
            int newline = shortLabel.IndexOf('\n');
            if (newline == 0) return null;
            if (newline > 0)
                shortLabel = shortLabel.Substring(0, newline);
            int len = shortLabel.Length;
            if (len > 4 && shortLabel[len - 4] == '.' && !Char.IsDigit(shortLabel[len - 1]))
                shortLabel = shortLabel.Substring(0, len - 4);
            if (shortLabel.Length > max)
                shortLabel = shortLabel.Substring(0, max);
            return shortLabel;
        }

        /** Sets the label of the specified slice, where {@literal 1<=n<=nslices}. */
        public virtual void setSliceLabel(String label, int n)
        {
            if (n < 1 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            this._label[n - 1] = label;
        }


        /** Returns an ImageProcessor for the specified slice,
         * where {@literal 1<=n<=nslices}.
         * Returns null if the stack is empty.
        */
        public virtual ImageProcessor getProcessor(int n)
        {
            ImageProcessor ip = null;
            if (n < 1 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            if (_nSlices == 0)
                return null;
            if (_stack[n - 1] == null)
                throw new ArgumentException("Pixel array is null");

            if (_stack[n - 1] is byte[])
                ip = new ByteProcessor(_width, _height, null, _cm);

            else if (_stack[n - 1] is short[])
                ip = new ShortProcessor(_width, _height, null, _cm);

            else if (_stack[n - 1] is int[])
            {
                if (_signedInt)
                    ip = new IntProcessor(_width, _height);
                else
                    ip = new ColorProcessor(_width, _height, null);
            }
            else if (_stack[n - 1] is float[])
                ip = new FloatProcessor(_width, _height, null, _cm);
            else
                throw new ArgumentException("Unknown stack type");
            ip.setPixels(_stack[n - 1]);
            if (min != double.MaxValue && ip != null && !(ip is ColorProcessor))
                ip.setMinAndMax(min, max);
            if (cTable != null)
                ip.setCalibrationTable(cTable);
            return ip;
        }

        /** Assigns the pixel array of an ImageProcessor to the specified slice,
         * where {@literal 1<=n<=nslices}.
        */
        public void setProcessor(ImageProcessor ip, int n)
        {
            if (n < 1 || n > _nSlices)
                throw new ArgumentException(outOfRange + n);
            ip = convertType(ip);
            if (ip.getWidth() != _width || ip.getHeight() != _height)
                throw new ArgumentException("Wrong dimensions for this stack");
            _stack[n - 1] = ip.getPixels();
        }

        /** Assigns a new color model to this stack. */
        public void setColorModel(ColorModel cm)
        {
            this._cm = cm;
        }

        /** Returns this stack's color model. May return null. */
        public ColorModel getColorModel()
        {
            return _cm;
        }

        /** Returns true if this is a 3-slice, 8-bit RGB stack. */
        public bool isRGB()
        {
            return _nSlices == 3 && (_stack[0] is byte[]) && getSliceLabel(1) != null && getSliceLabel(1).Equals("Red");
        }

        /** Returns true if this is a 3-slice HSB stack. */
        public bool isHSB()
        {
            return _nSlices==3 && bitDepth==8 && getSliceLabel(1)!=null && getSliceLabel(1).Equals("Hue");
        }

        /** Returns true if this is a 3-slice 32-bit HSB stack. */
        public bool isHSB32()
        {
            return _nSlices==3 && bitDepth==32 && getSliceLabel(1)!=null && getSliceLabel(1).Equals("Hue");
        }

        /** Returns true if this is a Lab stack. */
        public bool isLab()
        {
            return _nSlices==3 && getSliceLabel(1)!=null && getSliceLabel(1).Equals("L*");
        }

        /** Returns true if this is a virtual (disk resident) stack. 
        This method is overridden by the VirtualStack subclass. */
        public virtual bool isVirtual()
        {
            return false;
        }

        /** Frees memory by deleting a few slices from the end of the stack. */
        public virtual void trim()
        {
            int n = (int)Math.Round(Math.Log(_nSlices) + 1.0);
            for (int i = 0; i < n; i++)
            {
                deleteLastSlice();
                GC.Collect();
                // System.gc();
            }
        }

        public String toString()
        {
            String v = isVirtual() ? "(V)" : "";
            return ("stack["+getWidth()+"x"+getHeight()+"x"+size()+v+"]");
        }

        /** Returns, as a double, the value of the specified voxel.
         * Throws an IndexOutOfBoundsException if x, y or z are
         * beyond the stack limits. Use the ImagePlus.getStackIndex()
         * method to convert a C,Z,T hyperstack position (one-based)
         * into a z index (zero-based).
         * @see ij.ImagePlus#getStackIndex
        */
        public double getVoxel(int x, int y, int z)
        {
            if (x >= 0 && x < _width && y >= 0 && y < _height && z >= 0 && z < _nSlices)
            {
                switch (bitDepth)
                {
                    case 8:
                        byte[] bytes = (byte[])_stack[z];
                        return bytes[y * _width + x] & 0xff;
                    case 16:
                        short[] shorts = (short[])_stack[z];
                        return shorts[y * _width + x] & 0xffff;
                    case 32:
                        float[] floats = (float[])_stack[z];
                        return floats[y * _width + x];
                    case 24:
                        int[] ints = (int[])_stack[z];
                        return ints[y * _width + x] & 0xffffffff;
                    default: return Double.NaN;
                }
            }
            else
                throw new IndexOutOfRangeException();
        }

        /* Sets the value of the specified voxel. */
        public void setVoxel(int x, int y, int z, double value)
        {
            if (x>=0 && x<_width && y>=0 && y<_height && z>=0 && z<_nSlices)
            {
                switch (bitDepth)
                {
                    case 8:
                        byte[] bytes = (byte[])_stack[z];
                        if (value>255.0)
                            value = 255.0;
                        else if (value<0.0)
                            value = 0.0;
                        bytes[y*_width+x] = (byte)(value+0.5);
                        break;
                    case 16:
                        short[] shorts = (short[])_stack[z];
                        if (value>65535.0)
                            value = 65535.0;
                        else if (value<0.0)
                            value = 0.0;
                        shorts[y*_width+x] = (short)(value+0.5);
                        break;
                    case 32:
                        float[] floats = (float[])_stack[z];
                        floats[y*_width+x] = (float)value;
                        break;
                    case 24:
                        int[] ints = (int[])_stack[z];
                        ints[y*_width+x] = (int)value;
                        break;
                }
            }
        }

        public float[] getVoxels(int x0, int y0, int z0, int w, int h, int d, float[] voxels)
        {
            bool inBounds = x0>=0 && x0+w<=_width && y0>=0 && y0+h<=_height && z0>=0 && z0+d<=_nSlices;
            if (voxels==null || voxels.Length!=w*h*d)
                voxels = new float[w*h*d];
            int i = 0;
            int offset;
            for (int z = z0; z<z0+d; z++)
            {
                for (int y = y0; y<y0+h; y++)
                {
                    if (inBounds)
                    {
                        switch (bitDepth)
                        {
                            case 8:
                                byte[] bytes = (byte[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                    voxels[i++] = bytes[y*_width+x]&0xff;
                                break;
                            case 16:
                                short[] shorts = (short[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                    voxels[i++] = shorts[y*_width+x]&0xffff;
                                break;
                            case 32:
                                float[] floats = (float[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                    voxels[i++] = floats[y*_width+x];
                                break;
                            case 24:
                                int[] ints = (int[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                    voxels[i++] = ints[y*_width+x]&0xffffffff;
                                break;
                            default:
                                for (int x = x0; x<x0+w; x++)
                                    voxels[i++] = 0f;
                                break;
                        }
                    }
                    else
                    {
                        for (int x = x0; x<x0+w; x++)
                            voxels[i++] = (float)getVoxel(x, y, z);
                    }
                }
            }
            return voxels;
        }

        public float[] getVoxels(int x0, int y0, int z0, int w, int h, int d, float[] voxels, int channel)
        {
            if (bitDepth!=24)
                return getVoxels(x0, y0, z0, w, h, d, voxels);
            bool inBounds = x0>=0 && x0+w<=_width && y0>=0 && y0+h<=_height && z0>=0 && z0+d<=_nSlices;
            if (voxels==null || voxels.Length!=w*h*d)
                voxels = new float[w*h*d];
            int i = 0;
            for (int z = z0; z<z0+d; z++)
            {
                int[] ints = (int[])_stack[z];
                for (int y = y0; y<y0+h; y++)
                {
                    for (int x = x0; x<x0+w; x++)
                    {
                        long value = inBounds ? ints[y*_width+x]&0xffffffff : (int)getVoxel(x, y, z);
                        switch (channel)
                        {
                            case 0: value=(value&0xff0000)>>16; break;
                            case 1: value=(value&0xff00)>>8; break;
                            case 2: value=value&0xff; ; break;
                        }
                        voxels[i++] = (float)value;
                    }
                }
            }
            return voxels;
        }

        /** Experimental */
        public void setVoxels(int x0, int y0, int z0, int w, int h, int d, float[] voxels)
        {
            bool inBounds = x0>=0 && x0+w<=_width && y0>=0 && y0+h<=_height && z0>=0 && z0+d<=_nSlices;
            if (voxels==null || voxels.Length!=w*h*d)
                ;
            int i = 0;
            float value;
            for (int z = z0; z<z0+d; z++)
            {
                for (int y = y0; y<y0+h; y++)
                {
                    if (inBounds)
                    {
                        switch (bitDepth)
                        {
                            case 8:
                                byte[] bytes = (byte[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                {
                                    value = voxels[i++];
                                    if (value>255f)
                                        value = 255f;
                                    else if (value<0f)
                                        value = 0f;
                                    bytes[y*_width+x] = (byte)(value+0.5f);
                                }
                                break;
                            case 16:
                                short[] shorts = (short[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                {
                                    value = voxels[i++];
                                    if (value>65535f)
                                        value = 65535f;
                                    else if (value<0f)
                                        value = 0f;
                                    shorts[y*_width+x] = (short)(value+0.5f);
                                }
                                break;
                            case 32:
                                float[] floats = (float[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                {
                                    value = voxels[i++];
                                    floats[y*_width+x] = value;
                                }
                                break;
                            case 24:
                                int[] ints = (int[])_stack[z];
                                for (int x = x0; x<x0+w; x++)
                                {
                                    value = voxels[i++];
                                    ints[y*_width+x] = (int)value;
                                }
                                break;
                        }
                    }
                    else
                    {
                        for (int x = x0; x<x0+w; x++)
                            setVoxel(x, y, z, voxels[i++]);
                    }
                }
            }
        }

        /** Experimental */
        public void setVoxels(int x0, int y0, int z0, int w, int h, int d, float[] voxels, int channel)
        {
            if (bitDepth!=24)
            {
                setVoxels(x0, y0, z0, w, h, d, voxels);
                return;
            }
            bool inBounds = x0>=0 && x0+w<=_width && y0>=0 && y0+h<=_height && z0>=0 && z0+d<=_nSlices;
            if (voxels==null || voxels.Length!=w*h*d)
                ;
            int i = 0;
            for (int z = z0; z<z0+d; z++)
            {
                int[] ints = (int[])_stack[z];
                for (int y = y0; y<y0+h; y++)
                {
                    for (int x = x0; x<x0+w; x++)
                    {
                        long value = inBounds ? ints[y*_width+x]&0xffffffff : (int)getVoxel(x, y, z);
                        int color = (int)voxels[i++];
                        switch (channel)
                        {
                            case 0: value=(value&0xff00ffff) | ((color&0xff)<<16); break;
                            case 1: value=(value&0xffff00ff) | ((color&0xff)<<8); break;
                            case 2: value=(value&0xffffff00) | (color&0xff); break;
                        }
                        if (inBounds)
                            ints[y*_width+x] = (int)value;
                        else
                            setVoxel(x, y, z, value);
                    }
                }
            }
        }

        /** Experimental */
        public void drawSphere(double radius, int xc, int yc, int zc)
        {
            int diameter = (int)Math.Round(radius*2);
            double r = radius;
            int xmin = (int)(xc-r+0.5), ymin = (int)(yc-r+0.5), zmin = (int)(zc-r+0.5);
            int xmax = xmin+diameter, ymax = ymin+diameter, zmax = zmin+diameter;
            double r2 = r*r;
            r -= 0.5;
            double xoffset = xmin+r, yoffset = ymin+r, zoffset = zmin+r;
            double xx, yy, zz;
            for (int x = xmin; x<=xmax; x++)
            {
                for (int y = ymin; y<=ymax; y++)
                {
                    for (int z = zmin; z<=zmax; z++)
                    {
                        xx = x-xoffset; yy = y-yoffset; zz = z-zoffset;
                        if (xx*xx+yy*yy+zz*zz<=r2)
                            setVoxel(x, y, z, 255);
                    }
                }
            }
        }

        /** Returns the bit depth (8=byte, 16=short, 24=RGB, 32=float). */
        public virtual int getBitDepth()
        {
            if (this.bitDepth == 0 && _stack != null && _stack.Length > 0)
                setBitDepth(_stack[0]);
            return this.bitDepth;
        }

        /** Sets the bit depth (8=byte, 16=short, 24=RGB, 32=float). */
        public virtual void setBitDepth(int depth)
        {
            if (size() == 0 && (depth == 8 || depth == 16 || depth == 24 || depth == 32))
                this.bitDepth = depth;
        }

        /** Creates a new ImageStack.
        *  @param width  width in pixels
        *  @param height height in pixels
        *  @param depth number of images
        *  @param bitdepth  8, 16, 32 (float) or 24 (RGB)
        */
        public static ImageStack create(int width, int height, int depth, int bitdepth)
        {
            ImageStack stack = IJ.createImage("", width, height, depth, bitdepth).getStack();
            if (bitdepth==16 || bitdepth==32)
            {
                stack.min = double.MaxValue;
                stack.max = 0.0;
            }
            return stack;
        }

        /** Creates an ImageStack from an ImagePlus array. */
        public static ImageStack create(ImagePlus[] images)
        {
            int w = 0;
            int h = 0;
            for (int i = 0; i<images.Length; i++)
            {
                if (images[i].getWidth()>w) w=images[i].getWidth();
                if (images[i].getHeight()>h) h=images[i].getHeight();
            }
            ImageStack stack = new ImageStack(w, h);
            stack.init(w, h);
            for (int i = 0; i<images.Length; i++)
            {
                stack.addSlice(images[i].getProcessor());
            }
            int depth = images[0].getBitDepth();
            if (depth==16 || depth==32)
            {
                stack.min = double.MaxValue;
                stack.max = 0.0;
            }
            return stack;
        }

        /** Duplicates this stack. */
        public ImageStack duplicate()
        {
            return crop(0, 0, 0, _width, _height, size());
        }

        /** Creates a new stack by cropping this one. */
        public ImageStack crop(int x, int y, int z, int width, int height, int depth)
        {
            if (x<0||y<0||z<0||x+width>this._width||y+height>this._height||z+depth>size())
                throw new ArgumentException("Argument out of range");
            ImageStack stack2 = new ImageStack(width, height, getColorModel());
            for (int i = z; i<z+depth; i++)
            {
                ImageProcessor ip2 = this.getProcessor(i+1);
                ip2.setRoi(x, y, width, height);
                ip2 = ip2.crop();
                stack2.addSlice(this.getSliceLabel(i+1), ip2);
            }
            return stack2;
        }

        /** Creates a float version of this stack. */
        public ImageStack convertToFloat()
        {
            ImageStack stack2 = new ImageStack(_width, _height, getColorModel());
            for (int i = 1; i<=size(); i++)
            {
                ImageProcessor ip2 = this.getProcessor(i);
                ip2 = ip2.convertToFloat();
                stack2.addSlice(this.getSliceLabel(i), ip2);
            }
            return stack2;
        }

        public int viewers(int inc)
        {
            _viewers += inc;
            return _viewers;
        }

        public void setOptions(string options)
        {
            if (options == null) return;
            _signedInt = options.Contains("32-bit int");
        }
    }
}
