#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/8 14:16:34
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

using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace ImageK.IO
{
    /** Saves images in tiff, gif, jpeg, raw, zip and text format. */
    public class FileSaver
    {
        public static int DEFAULT_JPEG_QUALITY = 85;
        private static int jpegQuality;
        private static int bsize = 32768; // 32K default buffer size

        static FileSaver()
        {
            //todo:
            // setJpegQuality(ij.Prefs.getInt(ij.Prefs.JPEG, DEFAULT_JPEG_QUALITY));
        }

        private static string defaultDirectory = null;
        private ImagePlus imp;
        private IO.FileInfo fi;
        private string name;
        private string directory;
        private bool saveName;

        public FileSaver(ImagePlus imp)
        {
            this.imp = imp;
            fi = imp.getFileInfo();
        }

        /** Resaves the image. Calls saveAsTiff() if this is a new image, not a TIFF,
            or if the image was loaded using a URL. Returns false if saveAsTiff() is
            called and the user selects cancel in the file save dialog box. */
        public bool save()
        {
            FileInfo ofi = null;
            if (imp!=null) ofi = imp.getOriginalFileInfo();
            bool validName = ofi!=null && imp.getTitle().Equals(ofi.fileName);
            if (validName && ofi.fileFormat==FileInfo.TIFF && ofi.directory!=null && !ofi.directory.Equals("") && (ofi.url==null||ofi.url.Equals("")))
            {
                name = imp.getTitle();
                directory = ofi.directory;
                String path = directory+name;
                if (!File.Exists(path))
                    return saveAsTiff();
                if (!IJ.isMacro())
                {
                    GenericDialog gd = new GenericDialog("Save as TIFF");
                    gd.addMessage("\""+ofi.fileName+"\" already exists.\nDo you want to replace it?");
                    gd.setOKLabel("Replace");
                    gd.showDialog();
                    if (gd.wasCanceled())
                        return false;
                }
                IJ.ShowStatus("Saving "+path);
                if (imp.getStackSize()>1)
                {
                    IJ.saveAs(imp, "tif", path);
                    return true;
                }
                else
                    return saveAsTiff(path);
            }
            else
                return saveAsTiff();
        }

        String getPath(String type, String extension)
        {
            name = imp.getTitle();
            SaveDialog sd = new SaveDialog("Save as "+type, name, extension);
            name = sd.getFileName();
            if (name==null)
                return null;
            directory = sd.getDirectory();
            imp.startTiming();
            String path = directory+name;
            return path;
        }

        /** Saves the image or stack in TIFF format using a save file
            dialog. Returns false if the user selects cancel. Equivalent to 
            IJ.saveAsTiff(imp,""), which is more convenient. */
        public bool saveAsTiff()
        {
            String path = getPath("TIFF", ".tif");
            if (path==null)
                return false;
            if (fi.nImages>1)
                return saveAsTiffStack(path);
            else
                return saveAsTiff(path);
        }

        /** Saves the image in TIFF format using the specified path. Equivalent to
             IJ.saveAsTiff(imp,path), which is more convenient. */
        public bool saveAsTiff(String path)
        {
            if (fi.nImages>1)
                return saveAsTiffStack(path);
            //todo：
            // if (imp.getProperty("FHT")!=null && path.Contains("FFT of "))
            //     setupFFTSave();
            fi.info = imp.getInfoProperty();
            String label = imp.hasImageStack() ? imp.getStack().getSliceLabel(1) : null;
            if (label!=null)
            {
                fi.sliceLabels = new String[1];
                fi.sliceLabels[0] = label;
            }
            fi.description = getDescriptionString();
            if (imp.getProperty(Plot.PROPERTY_KEY) != null)
            {
                Plot plot = (Plot)(imp.getProperty(Plot.PROPERTY_KEY));
                fi.plot = plot.toByteArray();
            }
            fi.roi = RoiEncoder.saveAsByteArray(imp.getRoi());
            fi.overlay = getOverlay(imp);
            fi.properties = imp.getPropertiesAsArray();
            BinaryWriter ot = null;
            try
            {
                TiffEncoder file = new TiffEncoder(fi);
			    ot = new BinaryWriter(new FileStream(path, FileMode.Create));
                file.write(ot);
			    ot.Close();
            }
            catch (IOException e)
            {
                showErrorMessage("saveAsTiff", path, e);
                return false;
            }
            finally
            {
                if (ot!=null)
				try {ot.Close(); } catch (IOException e) { }
            }
            updateImp(fi, FileInfo.TIFF);
            return true;
        }

        // private void setupFFTSave()
        // {
        //     Object obj = imp.getProperty("FHT");
        //     if (obj==null) return;
        //     FHT fht = (obj is FHT)?(FHT)obj:null;
        //     if (fht==null) return;
        //     if (fht.originalColorModel!=null && fht.originalBitDepth!=24)
        //         fht.setColorModel(fht.originalColorModel);
        //     ImagePlus imp2 = new ImagePlus(imp.getTitle(), fht);
        //     imp2.setProperty("Info", imp.getProperty("Info"));
        //     imp2.setProperties(imp.getPropertiesAsArray());
        //     imp2.setCalibration(imp.getCalibration());
        //     imp = imp2;
        //     fi = imp.getFileInfo();
        // }
        //
        public static byte[][] getOverlay(ImagePlus imp)
        {
            if (imp.getHideOverlay())
                return null;
            Overlay overlay = imp.getOverlay();
            if (overlay==null)
            {
                ImageCanvas ic = imp.getCanvas();
                if (ic==null) return null;
                overlay = ic.getShowAllList(); // ROI Manager "Show All" list
                if (overlay==null) return null;
            }
            int n = overlay.size();
            if (n==0)
                return null;
            //todo:
            // if (Orthogonal_Views.isOrthoViewsImage(imp))
            //     return null;
            byte[][] array = new byte[n][];
            for (int i = 0; i<overlay.size(); i++)
            {
                Roi roi = overlay.get(i);
                if (i==0)
                    roi.setPrototypeOverlay(overlay);
                array[i] = RoiEncoder.saveAsByteArray(roi);
            }
            return array;
        }

        /** Saves the stack as a multi-image TIFF using the specified path.
             Equivalent to IJ.saveAsTiff(imp,path), which is more convenient. */
        public bool saveAsTiffStack(String path)
        {
            if (fi.nImages==1)
            {
                error("This is not a stack");
                return false;
            }
            bool virtualStack = imp.getStack().isVirtual();
            if (virtualStack)
                fi.virtualStack = (VirtualStack)imp.getStack();
            fi.info = imp.getInfoProperty();
            fi.description = getDescriptionString();
            if (virtualStack)
            {
                FileInfo ofi = imp.getOriginalFileInfo();
                if (path!=null && ofi!=null && path.Equals(ofi.directory+ofi.fileName))
                {
                    error("TIFF virtual stacks cannot be saved in place.");
                    return false;
                }
                string[] labels = null;
                ImageStack vs = imp.getStack();
                for (int i = 1; i<=vs.getSize(); i++)
                {
                    string label = vs.getSliceLabel(i);
                    if (i==1 && label==null)
                        break;
                    if (labels==null)
                        labels = new string[vs.getSize()];
                    labels[i-1] = label;
                }
                fi.sliceLabels = labels;
            }
            else
                fi.sliceLabels = imp.getStack().getSliceLabels();
            fi.roi = RoiEncoder.saveAsByteArray(imp.getRoi());
            fi.overlay = getOverlay(imp);
            fi.properties = imp.getPropertiesAsArray();
            if (imp.isComposite()) saveDisplayRangesAndLuts(imp, fi);
            BinaryWriter ot = null;
            try
            {
                TiffEncoder file = new TiffEncoder(fi);
			    ot = new BinaryWriter(new FileStream(path, FileMode.Create));
                file.write(ot);
			    ot.Close();
            }
            catch (IOException e)
            {
                showErrorMessage("saveAsTiffStack", path, e);
                return false;
            }
            finally
            {
                if (ot!=null)
				    try {ot.Close(); } catch (IOException e) { }
            }
            updateImp(fi, FileInfo.TIFF);
            return true;
        }

        /** Converts this image to a TIFF encoded array of bytes, 
            which can be decoded using Opener.deserialize(). */
       public byte[] serialize()
       {
           if (imp.getStack().isVirtual())
               return null;
           fi.info = imp.getInfoProperty();
           saveName = true;
           fi.description = getDescriptionString();
           saveName = false;
           fi.sliceLabels = imp.getStack().getSliceLabels();
           if (imp.getProperty(Plot.PROPERTY_KEY) != null)
           {
               Plot plot = (Plot)(imp.getProperty(Plot.PROPERTY_KEY));
               fi.plot = plot.toByteArray();
           }
           fi.roi = RoiEncoder.saveAsByteArray(imp.getRoi());
           fi.overlay = getOverlay(imp);
           if (imp.isComposite()) saveDisplayRangesAndLuts(imp, fi);
           MemoryStream ms = null;
           BinaryWriter bw = null;
           try
           {
               TiffEncoder encoder = new TiffEncoder(fi);
               ms = new MemoryStream();
               bw = new BinaryWriter(ms);
               encoder.write(bw);
               bw.Flush();
               return ms.ToArray();
           }
           catch (IOException)
           {
               return null;
           }
           finally
           {
               if (bw != null)
                   try { bw.Close(); } catch (IOException) { }
           }
       }

        public void saveDisplayRangesAndLuts(ImagePlus imp, FileInfo fi)
        {
           CompositeImage ci = (CompositeImage)imp;
           int channels = imp.getNChannels();
           fi.displayRanges = new double[channels*2];
           for (int i = 1; i<=channels; i++)
           {
               LUT lut = ci.getChannelLut(i);
               fi.displayRanges[(i-1)*2] = lut.min;
               fi.displayRanges[(i-1)*2+1] = lut.max;
           }
           if (ci.hasCustomLuts())
           {
               fi.channelLuts = new byte[channels][];
               for (int i = 0; i<channels; i++)
               {
                   LUT lut = ci.getChannelLut(i+1);
                   byte[] bytes = lut.getBytes();
                   if (bytes==null)
                   { fi.channelLuts=null; break; }
                   fi.channelLuts[i] = bytes;
               }
           }
        }
   //
   //      /** Uses a save file dialog to save the image or stack as a TIFF
   //          in a ZIP archive. Returns false if the user selects cancel. */
   //      public bool saveAsZip()
   //      {
   //          String path = getPath("TIFF/ZIP", ".zip");
   //          if (path==null)
   //              return false;
   //          else
   //              return saveAsZip(path);
   //      }
   //
   //      /** Save the image or stack in TIFF/ZIP format using the specified path. */
   //      public bool saveAsZip(String path)
   //      {
   //          if (imp.getProperty("FHT")!=null && path.contains("FFT of "))
   //              setupFFTSave();
   //          if (!path.endsWith(".zip"))
   //              path = path+".zip";
   //          if (name==null)
   //              name = imp.getTitle();
   //          if (name.endsWith(".zip"))
   //              name = name.substring(0, name.length()-4);
   //          if (!name.endsWith(".tif"))
   //              name = name+".tif";
   //          fi.description = getDescriptionString();
   //          fi.info = imp.getInfoProperty();
   //          fi.properties = imp.getPropertiesAsArray();
   //          if (imp.getProperty(Plot.PROPERTY_KEY) != null)
   //          {
   //              Plot plot = (Plot)(imp.getProperty(Plot.PROPERTY_KEY));
   //              fi.plot = plot.toByteArray();
   //          }
   //          fi.roi = RoiEncoder.saveAsByteArray(imp.getRoi());
   //          fi.overlay = getOverlay(imp);
   //          fi.sliceLabels = imp.getStack().getSliceLabels();
   //          if (imp.isComposite()) saveDisplayRangesAndLuts(imp, fi);
   //          if (fi.nImages>1 && imp.getStack().isVirtual())
   //              fi.virtualStack = (VirtualStack)imp.getStack();
   //          DataOutputStream out = null;
   //          try
   //          {
   //              ZipOutputStream zos = new ZipOutputStream(new FileOutputStream(path));
			// out = new DataOutputStream(new BufferedOutputStream(zos, bsize));
   //              zos.putNextEntry(new ZipEntry(name));
   //              TiffEncoder te = new TiffEncoder(fi);
   //              te.write(out);
			// out.close();
   //          }
   //          catch (IOException e)
   //          {
   //              showErrorMessage("saveAsZip", path, e);
   //              return false;
   //          }
   //          finally
   //          {
   //              if (out!=null)
			// 	try {out.close(); } catch (IOException e) { }
   //          }
   //          updateImp(fi, FileInfo.TIFF);
   //          return true;
   //      }
   //
   //      public static boolean okForGif(ImagePlus imp)
   //      {
   //          if (imp.getType()==ImagePlus.COLOR_RGB)
   //              return false;
   //          else
   //              return true;
   //      }
   //
        /** Save the image in GIF format using a save file
           dialog. Returns false if the user selects cancel
           or the image is not 8-bits. */
        public bool saveAsGif()
        {
           String path = getPath("GIF", ".gif");
           if (path==null)
               return false;
           else
               return saveAsGif(path);
        }

        /** Save the image in Gif format using the specified path. Returns
           false if the image is not 8-bits or there is an I/O error. */
        public bool saveAsGif(string path)
        {
           IJ.runPlugIn(imp, "ImageK.Plugin.GifWriter", path);
           updateImp(fi, FileInfo.GIF_OR_JPG);
           return true;
        }
   //
   //      /** Always returns true. */
   //      public static boolean okForJpeg(ImagePlus imp)
   //      {
   //          return true;
   //      }
   //
        /** Save the image in JPEG format using a save file
           dialog. Returns false if the user selects cancel.
           @see #setJpegQuality
           @see #getJpegQuality
        */
        public bool saveAsJpeg()
        {
           String type = "JPEG ("+getJpegQuality()+")";
           String path = getPath(type, ".jpg");
           if (path==null)
               return false;
           else
               return saveAsJpeg(path);
        }

        /** Save the image in JPEG format using the specified path.
           @see #setJpegQuality
           @see #getJpegQuality
        */
        public bool saveAsJpeg(string path)
        {
            string err = Plugin.JpegWriter.save(imp, path, jpegQuality);
            if (err == null && !(imp.getType() == ImagePlus.GRAY16 || imp.getType() == ImagePlus.GRAY32))
                updateImp(fi, FileInfo.GIF_OR_JPG);
            return err == null;
        }

        /** Save the image in BMP format using a save file dialog. 
            Returns false if the user selects cancel. */
        public bool saveAsBmp()
        {
            string path = getPath("BMP", ".bmp");
            if (path == null)
                return false;
            else
                return saveAsBmp(path);
        }

        /** Save the image in BMP format using the specified path. */
        public bool saveAsBmp(string path)
        {
            IJ.runPlugIn(imp, "ImageK.Plugin.BMP_Writer", path);
            updateImp(fi, FileInfo.BMP);
            return true;
        }

        /** Saves grayscale images in PGM (portable graymap) format 
            and RGB images in PPM (portable pixmap) format,
            using a save file dialog.
            Returns false if the user selects cancel.
        */
        public bool saveAsPgm()
        {
            String extension = imp.getBitDepth()==24 ? ".pnm" : ".pgm";
            String path = getPath("PGM", extension);
            if (path==null)
                return false;
            else
                return saveAsPgm(path);
        }

        /** Saves grayscale images in PGM (portable graymap) format 
            and RGB images in PPM (portable pixmap) format,
            using the specified path. */
        public bool saveAsPgm(String path)
        {
            IJ.runPlugIn(imp, "ImageK.Plugin.PNM_Writer", path);
            updateImp(fi, FileInfo.PGM);
            return true;
        }

        /** Save the image in PNG format using a save file dialog. 
            Returns false if the user selects cancel. */
        public bool saveAsPng()
        {
            String path = getPath("PNG", ".png");
            if (path==null)
                return false;
            else
                return saveAsPng(path);
        }

        /** Save the image in PNG format using the specified path. */
        public bool saveAsPng(String path)
        {
            IJ.runPlugIn(imp, "ImageK.Plugin.PNG_Writer", path);
            updateImp(fi, FileInfo.IMAGEIO);
            return true;
        }

        /** Save the image in FITS format using a save file dialog. 
            Returns false if the user selects cancel. */
        public bool saveAsFits()
        {
            if (!okForFits(imp)) return false;
            String path = getPath("FITS", ".fits");
            if (path==null)
                return false;
            else
                return saveAsFits(path);
        }

        /** Save the image in FITS format using the specified path. */
        public bool saveAsFits(String path)
        {
            if (!okForFits(imp)) return false;
            IJ.runPlugIn(imp, "ImageK.Plugin.FITS_Writer", path);
            updateImp(fi, FileInfo.FITS);
            return true;
        }

        public static bool okForFits(ImagePlus imp)
        {
            if (imp.getBitDepth()==24)
            {
                IJ.error("FITS Writer", "Grayscale image required");
                return false;
            }
            else
                return true;
        }

        /** Save the image or stack as raw data using a save file
            dialog. Returns false if the user selects cancel. */
        public bool saveAsRaw()
        {
            string path = getPath("Raw", ".raw");
            if (path == null)
                return false;
            if (imp.getStackSize() == 1)
                return saveAsRaw(path);
            else
                return saveAsRawStack(path);
        }

        /** Save the image as raw data using the specified path. */
        public bool saveAsRaw(string path)
        {
            fi.nImages = 1;
            fi.intelByteOrder = Prefs.intelByteOrder;
            bool signed16Bit = false;
            short[] pixels = null;
            int n = 0;
            try
            {
                signed16Bit = imp.getCalibration().isSigned16Bit();
                if (signed16Bit)
                {
                    pixels = (short[])imp.getProcessor().getPixels();
                    n = imp.getWidth() * imp.getHeight();
                    for (int i = 0; i < n; i++)
                        pixels[i] = (short)(pixels[i] - 32768);
                }
                ImageWriter file = new ImageWriter(fi);
                using BinaryWriter bw = new BinaryWriter(new FileStream(path, FileMode.Create, FileAccess.Write));
                file.write(bw);
            }
            catch (IOException e)
            {
                showErrorMessage("saveAsRaw", path, e);
                return false;
            }
            finally
            {
                if (signed16Bit && pixels != null)
                {
                    for (int i = 0; i < n; i++)
                        pixels[i] = (short)(pixels[i] + 32768);
                }
            }
            updateImp(fi, FileInfo.RAW);
            return true;
        }

        /** Save the stack as raw data using the specified path. */
        public bool saveAsRawStack(string path)
        {
            if (fi.nImages == 1)
            {
                IJ.log("This is not a stack");
                return false;
            }
            fi.intelByteOrder = Prefs.intelByteOrder;
            bool signed16Bit = false;
            object[] stack = null;
            int n = 0;
            bool virtualStack = imp.getStackSize() > 1 && imp.getStack().isVirtual();
            if (virtualStack)
            {
                fi.virtualStack = (VirtualStack)imp.getStack();
                if (imp.getProperty("AnalyzeFormat") != null)
                    fi.fileName = "FlipTheseImages";
            }
            try
            {
                signed16Bit = imp.getCalibration().isSigned16Bit();
                if (signed16Bit && !virtualStack)
                {
                    stack = (object[])fi.pixels;
                    n = imp.getWidth() * imp.getHeight();
                    for (int slice = 0; slice < fi.nImages; slice++)
                    {
                        short[] pixels = (short[])stack[slice];
                        for (int i = 0; i < n; i++)
                            pixels[i] = (short)(pixels[i] - 32768);
                    }
                }
                ImageWriter file = new ImageWriter(fi);
                using BinaryWriter bw = new BinaryWriter(new FileStream(path, FileMode.Create, FileAccess.Write));
                file.write(bw);
            }
            catch (IOException e)
            {
                showErrorMessage("saveAsRawStack", path, e);
                return false;
            }
            finally
            {
                if (signed16Bit && stack != null)
                {
                    for (int slice = 0; slice < fi.nImages; slice++)
                    {
                        short[] pixels = (short[])stack[slice];
                        for (int i = 0; i < n; i++)
                            pixels[i] = (short)(pixels[i] + 32768);
                    }
                }
            }
            updateImp(fi, FileInfo.RAW);
            return true;
        }
        /** Save the image as tab-delimited text using a save file
            dialog. Returns false if the user selects cancel. */
        public bool saveAsText()
        {
            string path = getPath("Text", ".txt");
            if (path == null)
                return false;
            return saveAsText(path);
        }

        /** Save the image as tab-delimited text using the specified path. */
        public bool saveAsText(string path)
        {
            try
            {
                Calibration cal = imp.getCalibration();
                int precision = Analyzer.getPrecision();
                int measurements = Analyzer.getMeasurements();
                bool scientificNotation = (measurements & Measurements.SCIENTIFIC_NOTATION) != 0;
                if (scientificNotation)
                    precision = -precision;
                TextEncoder file = new TextEncoder(imp.getProcessor(), cal, precision);
                using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                file.write(fs);
            }
            catch (IOException e)
            {
                showErrorMessage("saveAsText", path, e);
                return false;
            }
            return true;
        }

        /** Save the current LUT using a save file dialog. */
        public bool saveAsLut()
        {
            if (imp.getType() == ImagePlus.COLOR_RGB)
            {
                error("RGB Images do not have a LUT.");
                return false;
            }
            string path = getPath("LUT", ".lut");
            if (path == null)
                return false;
            return saveAsLut(path);
        }

        /** Save the current LUT using the specified path. */
        public bool saveAsLut(string path)
        {
            LookUpTable lut = imp.createLut();
            int mapSize = lut.getMapSize();
            if (mapSize == 0)
            {
                error("RGB Images do not have a LUT.");
                return false;
            }
            if (mapSize < 256)
            {
                error("Cannot save LUTs with less than 256 entries.");
                return false;
            }
            byte[] reds = lut.getReds();
            byte[] greens = lut.getGreens();
            byte[] blues = lut.getBlues();
            byte[] pixels = new byte[768];
            for (int i = 0; i < 256; i++)
            {
                pixels[i] = reds[i];
                pixels[i + 256] = greens[i];
                pixels[i + 512] = blues[i];
            }
            FileInfo lutFi = new FileInfo();
            lutFi.width = 768;
            lutFi.height = 1;
            lutFi.pixels = pixels;
            try
            {
                ImageWriter file = new ImageWriter(lutFi);
                using BinaryWriter bw = new BinaryWriter(new FileStream(path, FileMode.Create, FileAccess.Write));
                file.write(bw);
            }
            catch (IOException e)
            {
                showErrorMessage("saveAsLut", path, e);
                return false;
            }
            return true;
        }
   //
   //      public void updateImagePlus(String path, int fileFormat)
   //      {
   //          if (imp==null || fi==null)
   //              return;
   //          if (name==null && path!=null)
   //          {
   //              File f = new File(path);
   //              directory = f.getParent() + File.separator;
   //              name = f.getName();
   //          }
   //          updateImp(fi, fileFormat);
   //      }

        public void updateImagePlus(string path, int fileFormat)
        {
            if (imp == null || fi == null)
                return;
            if (name == null && path != null)
            {
                directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                    directory += Path.DirectorySeparatorChar;
                name = Path.GetFileName(path);
            }
            updateImp(fi, fileFormat);
        }

        private void updateImp(FileInfo fi, int fileFormat)
        {
            imp.changes = false;
            if (name!=null)
            {
                fi.fileFormat = fileFormat;
                FileInfo ofi = imp.getOriginalFileInfo();
                if (ofi!=null)
                {
                    if (ofi.openNextName==null)
                    {
                        fi.openNextName = ofi.fileName;
                        fi.openNextDir = ofi.directory;
                    }
                    else
                    {
                        fi.openNextName = ofi.openNextName;
                        fi.openNextDir = ofi.openNextDir;
                    }
                }
                fi.fileName = name;
                fi.directory = directory;
                //if (fileFormat==fi.TIFF)
                //	fi.offset = TiffEncoder.IMAGE_START;
                fi.description = null;
                imp.setTitle(name);
                fi.imageSaved = true;
                imp.setFileInfo(fi);
            }
        }

        private void showErrorMessage(String title, String path, IOException e)
        {
            String msg = e.Message;
            if (msg.Length>100)
                msg = msg.Substring(0, 100);
            msg = "File saving error (IOException):\n   \"" + msg + "\"";
            IJ.error("FileSaver."+title, msg+" \n   "+path);
            IJ.showProgress(1.0);
        }

        private void error(String msg)
        {
            IJ.error("FileSaver", msg);
        }

        /** Returns a string containing information about the specified  image. */
        public String getDescriptionString()
        {
            Calibration cal = imp.getCalibration();
            StringBuilder sb = new StringBuilder(100);
            sb.Append("ImageJ="+ImageK.VERSION+"\n");
            if (fi.nImages>1 && fi.fileType!=FileInfo.RGB48)
                sb.Append("images="+fi.nImages+"\n");
            int channels = imp.getNChannels();
            if (channels>1)
                sb.Append("channels="+channels+"\n");
            int slices = imp.getNSlices();
            if (slices>1)
                sb.Append("slices="+slices+"\n");
            int frames = imp.getNFrames();
            if (frames>1)
                sb.Append("frames="+frames+"\n");
            if (imp.isHyperStack()) sb.Append("hyperstack=true\n");
            if (imp.isComposite())
            {
                String mode = ((CompositeImage)imp).getModeAsString();
                sb.Append("mode="+mode+"\n");
            }
            if (fi.unit!=null)
                appendEscapedLine(sb, "unit="+fi.unit);
            int bitDepth = imp.getBitDepth();
            if (fi.valueUnit!=null && (fi.calibrationFunction!=Calibration.CUSTOM||bitDepth==32))
            {
                if (bitDepth!=32)
                {
                    sb.Append("cf="+fi.calibrationFunction+"\n");
                    if (fi.coefficients!=null)
                    {
                        for (int i = 0; i<fi.coefficients.Length; i++)
                            sb.Append("c"+i+"="+fi.coefficients[i]+"\n");
                    }
                }
                appendEscapedLine(sb, "vunit="+fi.valueUnit);
                if (cal.zeroClip() && bitDepth!=32)
                    sb.Append("zeroclip=true\n");
            }
            // get stack z-spacing, more units and fps
            if (cal.frameInterval!=0.0)
            {
                if ((int)cal.frameInterval==cal.frameInterval)
                    sb.Append("finterval="+(int)cal.frameInterval+"\n");
                else
                    sb.Append("finterval="+cal.frameInterval+"\n");
            }
            if (!cal.getTimeUnit().Equals("sec"))
                appendEscapedLine(sb, "tunit="+cal.getTimeUnit());
            if (!cal.getYUnit().Equals(cal.getUnit()))
                appendEscapedLine(sb, "yunit="+cal.getYUnit());
            if (!cal.getZUnit().Equals(cal.getUnit()))
                appendEscapedLine(sb, "zunit="+cal.getZUnit());
            if (fi.nImages>1)
            {
                if (fi.pixelDepth!=1.0)
                    sb.Append("spacing="+fi.pixelDepth+"\n");
                if (cal.fps!=0.0)
                {
                    if ((int)cal.fps==cal.fps)
                        sb.Append("fps="+(int)cal.fps+"\n");
                    else
                        sb.Append("fps="+cal.fps+"\n");
                }
                sb.Append("loop="+(cal.loop ? "true" : "false")+"\n");
            }

            // get min and max display values
            ImageProcessor ip = imp.getProcessor();
            double min = ip.getMin();
            double max = ip.getMax();
            int type = imp.getType();
            bool enhancedLut = (type==ImagePlus.GRAY8 || type==ImagePlus.COLOR_256) && (min!=0.0 || max !=255.0);
            if (enhancedLut || type==ImagePlus.GRAY16 || type==ImagePlus.GRAY32)
            {
                sb.Append("min="+min+"\n");
                sb.Append("max="+max+"\n");
            }

            // get non-zero origins
            if (cal.xOrigin!=0.0)
                sb.Append("xorigin="+cal.xOrigin+"\n");
            if (cal.yOrigin!=0.0)
                sb.Append("yorigin="+cal.yOrigin+"\n");
            if (cal.zOrigin!=0.0)
                sb.Append("zorigin="+cal.zOrigin+"\n");
            if (cal.info!=null && cal.info.Length<=64 && cal.info.IndexOf('=')==-1 && cal.info.IndexOf('\n')==-1)
                appendEscapedLine(sb, "info="+cal.info);

            // get invertY flag
            if (cal.getInvertY())
                sb.Append("inverty=true\n");

            if (saveName)
                appendEscapedLine(sb, "name="+imp.getTitle());

            if (imp.getType()==ImagePlus.COLOR_256)
                sb.Append("8bitcolor=true\n");

            sb.Append((char)0);
            return sb.ToString();
        }

        // Append a string to a StringBuffer with escaped special characters as needed for java.util.Properties,
        // and add a linefeed character
        void appendEscapedLine(StringBuilder sb, String str)
        {
            for (int i = 0; i<str.Length; i++)
            {
                char c = str[i];
                if (c>=0x20 && c<0x7f && c!='\\')
                    sb.Append(c);
                else if (c<=0xffff)
                {   //(supplementary unicode characters >0xffff unsupported)
                    sb.Append("\\u");
                    sb.Append(Tools.int2hex(c, 4));
                }
            }
            sb.Append('\n');
        }

        /** Specifies the image quality (0-100). 0 is poorest image quality,
            highest compression, and 100 is best image quality, lowest compression. */
        public static void setJpegQuality(int quality)
        {
            jpegQuality = quality;
            if (jpegQuality<0) jpegQuality = 0;
            if (jpegQuality>100) jpegQuality = 100;
        }

        /** Returns the current JPEG quality setting (0-100). */
        public static int getJpegQuality()
        {
            return jpegQuality;
        }

        /** Sets the BufferedOutputStream buffer size in bytes (default is 32K). */
        public static void setBufferSize(int bufferSize)
        {
            bsize = bufferSize;
            if (bsize<2048) bsize = 2048;
        }
    }
}
