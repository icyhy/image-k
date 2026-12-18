#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/27 16:59:49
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
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Duplicate command.
    <pre>
       // test script
       img1 = IJ.getImage();
       img2 = new Duplicator().run(img1);
       //img2 = new Duplicator().run(img1,1,10);
       img2.show();
    </pre>
    */
    public class Duplicator:PlugIn
    {
		private static bool staticDuplicateStack;
		private static bool staticIgnoreSelection;
		private static bool ignoreNextSelectionFlag;
		private bool duplicateStack;
		private bool ignoreSelection;
		private int first, last;
		private CheckBox stackCheckbox;
		private TextBox titleField, rangeField;
		private TextBox[] rangeFields;
		private int firstC, lastC, firstZ, lastZ, firstT, lastT;
		private string defaultTitle;
		private string sliceLabel;
		private ImagePlus imp;
		private bool legacyMacro;
		private bool titleChanged;
		private GenericDialog gd;

		public void run(string arg)
		{
			imp = IJ.getImage();
			Roi roiA = imp.getRoi();
			ImagePlus impA = imp;
			bool isRotatedRect = (roiA != null && roiA is RotatedRectRoi);
			if (isRotatedRect)
			{
				Rectangle bounds = imp.getRoi().getBounds();
				imp.setRoi(bounds);
			}
			if (roiA != null)
			{
				Rectangle r = roiA.getBounds();
				if (r.X >= imp.getWidth() || r.Y >= imp.getHeight() || r.X + r.Width <= 0 || r.Y + r.Height <= 0)
				{
					IJ.error("Roi is outside image");
					return;
				}
			}
			int stackSize = imp.getStackSize();
			string title = imp.getTitle();
			string newTitle = WindowManager.getUniqueName(imp, title);
			defaultTitle = newTitle;
			duplicateStack = staticDuplicateStack && !IJ.isMacro();
			ignoreSelection = (staticIgnoreSelection || ignoreNextSelectionFlag) && Macro.GetOptions() == null;
			if (!IJ.altKeyDown() || stackSize > 1)
			{
				if (imp.isHyperStack() || imp.isComposite())
				{
					duplicateHyperstack(imp, newTitle);
					if (isRotatedRect)
						straightenRotatedRect(impA, roiA, IJ.getImage());
					return;
				}
				else
					newTitle = showDialog(imp, "Duplicate...", "Title: ");
			}
			if (newTitle == null)
			{
				if (isRotatedRect)
					imp.setRoi(roiA);
				return;
			}
			ImagePlus imp2;
			Roi roi = imp.getRoi();
			if (ignoreSelection && roi != null)
				imp.deleteRoi();
			if (duplicateStack && (first > 1 || last < stackSize))
				imp2 = run(imp, first, last);
			else if (duplicateStack || imp.getStackSize() == 1)
			{
				imp2 = run(imp);
				if (imp.getStackSize() == 1) recordCrop(imp);
			}
			else
			{
				imp2 = crop(imp);
				recordCrop(imp);
			}
			if (ignoreSelection && roi != null)
				imp.setRoi(roi);
			Calibration cal = imp2.getCalibration();
			if (roi != null && (cal.xOrigin != 0.0 || cal.yOrigin != 0.0))
			{
				cal.xOrigin -= roi.getBounds().X;
				cal.yOrigin -= roi.getBounds().Y;
			}
			imp2.setTitle(newTitle);
			imp2.setProp("UniqueName", "true");
			if (roi != null && roi.isArea() && roi.getType() != Roi.RECTANGLE)
			{
				Roi roi2 = cropRoi(imp, roi);
				if (roi2 == null)
					return;
				roi2 = (Roi)roi2.clone();
				roi2.setLocation(0, 0);
				imp2.setRoi(roi2);
			}
			imp2.Show();
			if (stackSize > 1 && imp2.getStackSize() == stackSize)
				imp2.setSlice(imp.getCurrentSlice());
			if (isRotatedRect)
				straightenRotatedRect(impA, roiA, imp2);
		}

		private void recordCrop(ImagePlus imp)
		{
			if (!Recorder.OnRecord)
				return;
			if (imp.getStackSize() == 1)
			{
				if (imp.getRoi() == null || ignoreSelection)
					Recorder.recordCall("imp = imp.duplicate();");
				else
					Recorder.recordCall("imp = imp.crop();");
			}
			else if (imp.getRoi() == null || ignoreSelection)
			{
				if (duplicateStack)
					Recorder.recordCall("imp = imp.duplicate();");
				else
					Recorder.recordCall("imp = imp.crop(\"whole-slice\");");
			}
			else
			{
				if (duplicateStack)
					Recorder.recordCall("imp = imp.crop();");
				else
					Recorder.recordCall("imp = imp.crop(\"slice\");");
			}
		}

		private void straightenRotatedRect(ImagePlus impA, Roi roiA, ImagePlus impB)
		{
			impB.deleteRoi();
			Color colorBack = ToolBar.getBackgroundColor();
			IJ.setBackgroundColor(0, 0, 0);
			string title = impB.getTitle();
			if (impB.getOverlay() != null)
				impB.getOverlay().clear();
			Rectangle bounds = roiA.getBounds();
			int boundLeft = bounds.X;
			int boundTop = bounds.Y;
			int boundWidth = bounds.Width;
			int boundHeight = bounds.Height;

			float[] xx = roiA.getFloatPolygon().xpoints;
			float[] yy = roiA.getFloatPolygon().ypoints;

			double dx1 = xx[1] - xx[0];
			double dy1 = yy[1] - yy[0];
			double dx2 = xx[2] - xx[1];
			double dy2 = yy[2] - yy[1];

			double rrWidth = Math.Sqrt(dx1 * dx1 + dy1 * dy1);
			double rrHeight = Math.Sqrt(dx2 * dx2 + dy2 * dy2);
			double rrDia = Math.Sqrt(rrWidth * rrWidth + rrHeight * rrHeight);

			double phi1 = -Math.Atan2(dy1, dx1);
			double phi0 = phi1 * 180 / Math.PI;

			double usedL = Math.Max(boundLeft, 0);
			double usedR = Math.Min(boundLeft + boundWidth, impA.getWidth());
			double usedT = Math.Max(boundTop, 0);
			double usedB = Math.Min(boundTop + boundHeight, impA.getHeight());
			double usedCX = (usedL + usedR) / 2;
			double usedCY = (usedT + usedB) / 2;

			double boundsCX = boundLeft + boundWidth / 2.0;
			double boundsCY = boundTop + boundHeight / 2.0;

			double dx3 = boundsCX - usedCX;
			double dy3 = boundsCY - usedCY;
			double rad3 = Math.Sqrt(dx3 * dx3 + dy3 * dy3);
			double phi3 = Math.Atan2(dy3, dx3);
			double phi4 = phi3 + phi1;
			double dx4 = -rad3 * Math.Cos(phi4);
			double dy4 = -rad3 * Math.Sin(phi4);

			ImageStack stackOld = impB.getStack();
			int currentSlice = impB.getCurrentSlice();
			double xOff = (rrDia - (usedR - usedL)) / 2;
			double yOff = (rrDia - (usedB - usedT)) / 2;

			ImageStack stackNew = (new CanvasResizer()).expandStack(stackOld, (int)rrDia, (int)rrDia, (int)xOff, (int)yOff);
			impB.setStack(stackNew);
			ImageProcessor ip = impB.getProcessor();
			ip.setInterpolationMethod(ImageProcessor.BILINEAR);
			ip.setBackgroundValue(0);

			for (int slc = 0; slc < stackNew.size(); slc++)
			{
				impB.setSlice(slc + 1);
				ip.rotate(phi0);
				ip.translate(dx4, dy4);
			}

			int x = (impB.getWidth() - (int)rrWidth) / 2;
			int y = (impB.getHeight() - (int)rrHeight) / 2;

			impB.setStack(impB.getStack().crop(x, y, 0, (int)rrWidth, (int)rrHeight, impB.getStack().getSize()));
			impB.setSlice(currentSlice);
			impB.setTitle(title);
			impB.Show();
			impB.updateAndDraw();
			impA.setRoi(roiA);
			ToolBar.setBackgroundColor(colorBack);
		}

		/** Returns a copy of the image, stack or hyperstack contained in the specified ImagePlus.
        * @see ij.ImagePlus#duplicate
        */
		public ImagePlus run(ImagePlus imp)
        {
            if (imp.getStackSize() == 1)
                return crop(imp);
            Rectangle rect = Rectangle.Empty;
            bool hasRect = false;
            Roi roi = imp.getRoi();
            Roi roi2 = cropRoi(imp, roi);
            if (roi2 != null && roi2.isArea())
            {
                rect = roi2.getBounds();
                hasRect = true;
            }
            ImageStack stack = imp.getStack();
            bool virtualStack = stack.isVirtual();
            double min = imp.getDisplayRangeMin();
            double max = imp.getDisplayRangeMax();
            ImageStack stack2 = null;
            int n = stack.size();
            bool showProgress = virtualStack || ((double)n * stack.getWidth() * stack.getHeight() >= 209715200.0);
            for (int i = 1; i <= n; i++)
            {
                if (showProgress)
                {
                    IJ.ShowStatus("Duplicating: " + i + "/" + n);
                    IJ.showProgress(i, n);
                }
                ImageProcessor ip2 = stack.getProcessor(i);
                if (hasRect)
                    ip2.setRoi(rect);
                ip2 = ip2.crop();
                if (stack2 == null)
                    stack2 = new ImageStack(ip2.getWidth(), ip2.getHeight(), imp.getProcessor().getColorModel());
                stack2.addSlice(stack.getSliceLabel(i), ip2);
            }
            IJ.showProgress(1.0);
            ImagePlus imp2 = imp.createImagePlus();
            imp2.setStack("DUP_" + imp.getTitle(), stack2);
            string info = (string)imp.getProperty("Info");
            if (info != null)
                imp2.setProperty("Info", info);
            imp2.setProperties(imp.getPropertiesAsArray());
            imp2.setCalibration(imp.getCalibration());
            int[] dim = imp.getDimensions();
            imp2.setDimensions(dim[2], dim[3], dim[4]);
            if (imp.isComposite())
            {
                imp2 = new CompositeImage(imp2, 0);
                ((CompositeImage)imp2).copyLuts(imp);
            }
            if (virtualStack)
                imp2.setDisplayRange(min, max);
            if (imp.isHyperStack())
                imp2.setOpenAsHyperStack(true);
            Overlay overlay = imp.getOverlay();
            if (overlay != null && !imp.getHideOverlay())
                imp2.setOverlay(overlay.crop(rect));
            if (Recorder.OnRecord)
            {
                if (imp.getRoi() == null || ignoreSelection)
                    Recorder.recordCall("imp = imp.duplicate();");
                else
                    Recorder.recordCall("imp = imp.crop(\"stack\");");
            }
            return imp2;
        }

        /** Returns a copy the current image or stack slice, cropped if there is a selection.
        * @see ij.ImagePlus#crop
        * @see ij.ImagePlus#crop(String)
        */
        public ImagePlus crop(ImagePlus imp)
        {
            if (imp.getNChannels()>1 && imp.getCompositeMode()==IJ.COMPOSITE)
            {
                int z = imp.getSlice();
                int t = imp.getFrame();
                return run(imp, 1, imp.getNChannels(), z, z, t, t);
            }
            bool hyperstack = imp.isHyperStack();
            int displayMode = imp.isComposite() ? imp.getDisplayMode() : 0;
            ImageProcessor ip = imp.getProcessor();
            ImageProcessor ip2 = ip.crop();
            ImagePlus imp2 = imp.createImagePlus();
            imp2.setProcessor("DUP_"+imp.getTitle(), ip2);
            String info = (String)imp.getProperty("Info");
            if (info!=null)
                imp2.setProperty("Info", info);
            imp2.setProperties(imp.getPropertiesAsArray());
            if (imp.hasImageStack())
            {
                ImageStack stack = imp.getStack();
                String label = stack.getSliceLabel(imp.getCurrentSlice());
                if (label!=null)
                {
                    if (label.Length>250 && label.IndexOf('\n')>0 && label.Contains("0002,"))
                        imp2.setProperty("Info", label); // DICOM metadata
                    else
                        imp2.setProp("Slice_Label", label);
                }
                if (imp.isComposite())
                {
                    LUT lut = ((CompositeImage)imp).getChannelLut();
                    if (displayMode==IJ.GRAYSCALE)
                        imp2.getProcessor().setColorModel(null);
                    else
                        imp2.getProcessor().setColorModel(lut);
                }
            }
            else
            {
                String label = imp.getProp("Slice_Label");
                if (label!=null)
                    imp2.setProp("Slice_Label", label);
            }
            Overlay overlay = imp.getOverlay();
            if (overlay!=null && !imp.getHideOverlay())
            {
                Overlay overlay2 = overlay.crop(ip.getRoi());
                if (imp.getStackSize()>1)
                {
                    if (hyperstack)
                    {
                        int c = imp.getC();
                        int z = imp.getZ();
                        int t = imp.getT();
                        overlay2.crop(c, c, z, z, t, t);
                    }
                    else
                        overlay2.crop(imp.getCurrentSlice(), imp.getCurrentSlice());
                }
                imp2.setOverlay(overlay2);
            }
            return imp2;
        }

        /** Returns a new stack containing a subrange of the specified stack. */
        public ImagePlus run(ImagePlus imp, int firstSlice, int lastSlice)
        {
            Rectangle rect = Rectangle.Empty;
            Roi roi = imp.getRoi();
            if (roi!=null && roi.isArea())
                rect = roi.getBounds();
            ImageStack stack = imp.getStack();
            bool virtualStack = stack.isVirtual();
            double min = imp.getDisplayRangeMin();
            double max = imp.getDisplayRangeMax();
            ImageStack stack2 = null;
            int n = lastSlice-firstSlice+1;
            bool showProgress = virtualStack || ((double)n*stack.getWidth()*stack.getHeight()>=209715200.0);
            for (int i = firstSlice; i<=lastSlice; i++)
            {
                if (showProgress)
                {
                    IJ.ShowStatus("Duplicating: "+i+"/"+lastSlice);
                    IJ.showProgress(i-firstSlice, n);
                }
                ImageProcessor ip2 = stack.getProcessor(i);
                ip2.setRoi(rect);
                ip2 = ip2.crop();
                if (stack2==null)
                    stack2 = new ImageStack(ip2.getWidth(), ip2.getHeight(), imp.getProcessor().getColorModel());
                stack2.addSlice(stack.getSliceLabel(i), ip2);
            }
            IJ.showProgress(1.0);
            ImagePlus imp2 = imp.createImagePlus();
            imp2.setStack("DUP_"+imp.getTitle(), stack2);
            String info = (String)imp.getProperty("Info");
            if (info!=null)
                imp2.setProperty("Info", info);
            imp2.setProperties(imp.getPropertiesAsArray());
            int size = stack2.getSize();
            bool tseries = imp.getNFrames()==imp.getStackSize();
            if (tseries)
                imp2.setDimensions(1, 1, size);
            else
                imp2.setDimensions(1, size, 1);
            if (virtualStack)
                imp2.setDisplayRange(min, max);
            Overlay overlay = imp.getOverlay();
            if (overlay!=null && !imp.getHideOverlay())
            {
                Overlay overlay2 = overlay.crop(rect);
                overlay2.crop(firstSlice, lastSlice);
                imp2.setOverlay(overlay2);
            }
            //todo:
            // if (Recorder.record)
            //     Recorder.recordCall("imp = imp.crop(\""+firstSlice+"-"+lastSlice+"\");");
            return imp2;
        }

        /** Returns a new hyperstack containing a possibly reduced version of the input image. */
        public ImagePlus run(ImagePlus imp, int firstC, int lastC, int firstZ, int lastZ, int firstT, int lastT)
        {
            Rectangle rect = Rectangle.Empty;
            Roi roi = imp.getRoi();
            Roi roi2 = cropRoi(imp, roi);
            if (roi2!=null && roi2.isArea())
                rect = roi2.getBounds();
            ImageStack stack = imp.getStack();
            ImageStack stack2 = null;
            for (int t = firstT; t<=lastT; t++)
            {
                for (int z = firstZ; z<=lastZ; z++)
                {
                    for (int c = firstC; c<=lastC; c++)
                    {
                        int n1 = imp.getStackIndex(c, z, t);
                        ImageProcessor ip = stack.getProcessor(n1);
                        String label = stack.getSliceLabel(n1);
                        ip.setRoi(rect);
                        ip = ip.crop();
                        if (stack2==null)
                            stack2 = new ImageStack(ip.getWidth(), ip.getHeight(), null);
                        stack2.addSlice(label, ip);
                    }
                }
            }
            ImagePlus imp2 = imp.createImagePlus();
            imp2.setStack("DUP_"+imp.getTitle(), stack2);
            imp2.setDimensions(lastC-firstC+1, lastZ-firstZ+1, lastT-firstT+1);
            if (imp.isComposite())
            {
                int mode = imp.getDisplayMode();
                if (lastC>firstC)
                {
                    imp2 = new CompositeImage(imp2, mode);
                    int i2 = 1;
                    for (int i = firstC; i<=lastC; i++)
                    {
                        LUT lut = ((CompositeImage)imp).getChannelLut(i);
                        ((CompositeImage)imp2).setChannelLut(lut, i2++);
                    }
                    if (imp.getNChannels()==imp2.getNChannels())
                    {
                        bool[] active = ((CompositeImage)imp).getActiveChannels();
                        bool[] active2 = ((CompositeImage)imp2).getActiveChannels();
                        if (active!=null && active2!=null && active.Length==active2.Length)
                        {
                            for (int i = 0; i<active.Length; i++)
                                active2[i] = active[i];
                        }
                    }
                }
                else if (firstC==lastC)
                {
                    LUT lut = ((CompositeImage)imp).getChannelLut(firstC);
                    if (mode==IJ.GRAYSCALE)
                        imp2.getProcessor().setColorModel(null);
                    else
                        imp2.getProcessor().setColorModel(lut);
                    imp2.setDisplayRange(lut.min, lut.max);
                }
            }
            imp2.setOpenAsHyperStack(true);
            Calibration cal = imp2.getCalibration();
            if (roi!=null && (cal.xOrigin!=0.0||cal.yOrigin!=0.0))
            {
                cal.xOrigin -= roi.getBounds().X;
                cal.yOrigin -= roi.getBounds().Y;
            }
            Overlay overlay = imp.getOverlay();
            if (overlay!=null && !imp.getHideOverlay())
            {
                Overlay overlay2 = overlay.crop(roi2!=null ? roi2.getBounds() : Rectangle.Empty);
                int nChannels = imp.getNChannels();
                int nSlices = imp.getNSlices();
                int nFrames = imp.getNFrames();
                if (!(firstC==1&&lastC==nChannels&&firstZ==1&&lastZ==nSlices&&firstT==1&&lastT==nFrames))
                    overlay2.crop(firstC, lastC, firstZ, lastZ, firstT, lastT);
                imp2.setOverlay(overlay2);
            }
            if (Recorder.OnRecord)
                Recorder.recordCall("imp = new Duplicator().run(imp, "+firstC+", "+lastC+", "+firstZ+", "+lastZ+", "+firstT+", "+lastT+");");
            return imp2;
        }

        string showDialog(ImagePlus imp, string dialogTitle, string prompt)
        {
            int stackSize = imp.getStackSize();
            string options = Macro.GetOptions();
            bool isRoi = imp.getRoi() != null;
            bool isMacro = options != null;
            duplicateStack = stackSize > 1 && duplicateStack && !isMacro;
            legacyMacro = options != null && (options.Contains("duplicate") || !options.Contains("use"));
            string title = getNewTitle();
            if (title == null) title = defaultTitle;
            GenericDialog gd = new GenericDialog(dialogTitle);
            this.gd = gd;
            gd.addStringField(prompt, title, 15);
            if (isRoi)
                gd.addCheckbox("Ignore selection", ignoreSelection);
            if (stackSize > 1)
            {
                gd.addCheckbox("Duplicate stack", duplicateStack);
                gd.setInsets(2, 30, 3);
                gd.addStringField("Range:", "1-" + stackSize);
                if (!isMacro)
                {
                    var cbxs = gd.getCheckboxes();
                    stackCheckbox = (CheckBox)cbxs[cbxs.Count - 1];
                    stackCheckbox.CheckedChanged += itemStateChanged;
                    ArrayList v = gd.getStringFields();
                    titleField = (TextBox)v[0];
                    rangeField = (TextBox)v[1];
                    titleField.TextChanged += textValueChanged;
                    rangeField.TextChanged += textValueChanged;
                }
            }
            gd.setSmartRecording(true);
            gd.showDialog();
            if (gd.wasCanceled())
                return null;
            title = gd.getNextString();
            if (isRoi)
                ignoreSelection = gd.getNextBoolean();
            if (stackSize > 1)
            {
                duplicateStack = gd.getNextBoolean();
                if (duplicateStack)
                {
                    string[] range = Tools.split(gd.getNextString(), " -");
                    double d1 = 1, d2 = stackSize;
                    if (range != null && range.Length > 0)
                    {
                        d1 = Tools.parseDouble(range[0]);
                        d2 = range.Length == 2 ? Tools.parseDouble(range[1]) : Double.NaN;
                    }
                    first = Double.IsNaN(d1) ? 1 : (int)d1;
                    last = Double.IsNaN(d2) ? stackSize : (int)d2;
                    if (first < 1) first = 1;
                    if (last > stackSize) last = stackSize;
                    if (first > last) { first = 1; last = stackSize; }
                }
                else
                {
                    first = 1;
                    last = stackSize;
                }
            }
            if (!isMacro)
            {
                staticDuplicateStack = duplicateStack;
                if (!ignoreNextSelectionFlag) staticIgnoreSelection = ignoreSelection;
            }
            ignoreNextSelectionFlag = false;
            if (Recorder.OnRecord && titleField != null && titleField.Text.Equals(sliceLabel))
                Recorder.recordOption("use");
            return title;
        }

        private String getNewTitle()
        {
            if (titleChanged)
                return null;
            String title = defaultTitle;
            if (imp.getStackSize()>1 && !duplicateStack && !legacyMacro && (stackCheckbox==null||!stackCheckbox.Checked))
            {
                ImageStack stack = imp.getStack();
                String label = stack.getShortSliceLabel(imp.getCurrentSlice());
                if (label!=null && label.Length==0)
                    label = null;
                if (label!=null)
                {
                    title = label;
                    sliceLabel = label;
                }
            }
            return title;
        }

        void duplicateHyperstack(ImagePlus imp, string newTitle)
        {
            newTitle = showHSDialog(imp, newTitle);
            if (newTitle == null)
                return;
            ImagePlus imp2 = null;
            Roi roi = imp.getRoi();
            if (!duplicateStack)
            {
                int nChannels = imp.getNChannels();
                bool singleComposite = imp.isComposite() && nChannels == imp.getStackSize();
                if (!singleComposite && nChannels > 1 && imp.isComposite() && ((CompositeImage)imp).getMode() == IJ.COMPOSITE)
                {
                    firstC = 1;
                    lastC = nChannels;
                }
                else
                    firstC = lastC = imp.getChannel();
                firstZ = lastZ = imp.getSlice();
                firstT = lastT = imp.getFrame();
            }
            imp2 = run(imp, firstC, lastC, firstZ, lastZ, firstT, lastT);
            if (imp2 == null) return;
            imp2.setTitle(newTitle);
            if (imp2.getWidth() == 0 || imp2.getHeight() == 0)
            {
                IJ.error("Duplicator", "Selection is outside the image");
                return;
            }
            if (roi != null && roi.isArea() && roi.getType() != Roi.RECTANGLE)
            {
                Roi roi2 = (Roi)cropRoi(imp, roi).clone();
                roi2.setLocation(0, 0);
                imp2.setRoi(roi2);
            }
            imp2.Show();
            imp2.setPosition(imp.getChannel(), imp.getSlice(), imp.getFrame());
            if (IJ.isMacro() && imp2.getWindow() != null)
                IJ.wait(50);
        }

        string showHSDialog(ImagePlus imp, string newTitle)
        {
            int nChannels = imp.getNChannels();
            int nSlices = imp.getNSlices();
            int nFrames = imp.getNFrames();
            bool composite = imp.isComposite() && nChannels == imp.getStackSize();
            string options = Macro.GetOptions();
            bool isMacro = options != null;
            GenericDialog gd = new GenericDialog("Duplicate");
            this.gd = gd;
            gd.addStringField("Title:", newTitle, 15);
            gd.setInsets(12, 20, 8);
            gd.addCheckbox("Duplicate hyperstack", (duplicateStack && !isMacro) || composite);
            int nRangeFields = 0;
            if (nChannels > 1)
            {
                gd.setInsets(2, 30, 3);
                gd.addStringField("Channels (c):", "1-" + nChannels);
                nRangeFields++;
            }
            if (nSlices > 1)
            {
                gd.setInsets(2, 30, 3);
                gd.addStringField("Slices (z):", "1-" + nSlices);
                nRangeFields++;
            }
            if (nFrames > 1)
            {
                gd.setInsets(2, 30, 3);
                gd.addStringField("Frames (t):", "1-" + nFrames);
                nRangeFields++;
            }
            if (!isMacro)
            {
                var cbxs = gd.getCheckboxes();
                stackCheckbox = (CheckBox)cbxs[cbxs.Count - 1];
                stackCheckbox.CheckedChanged += itemStateChanged;
                ArrayList v = gd.getStringFields();
                rangeFields = new TextBox[3];
                for (int i = 0; i < nRangeFields; i++)
                {
                    rangeFields[i] = (TextBox)v[i + 1];
                    rangeFields[i].TextChanged += textValueChanged;
                }
            }
            gd.setSmartRecording(true);
            gd.showDialog();
            if (gd.wasCanceled())
                return null;
            newTitle = gd.getNextString();
            duplicateStack = gd.getNextBoolean();
            if (nChannels > 1)
            {
                string[] range = Tools.split(gd.getNextString(), " -");
                double c1 = Tools.parseDouble(range[0]);
                double c2 = range.Length == 2 ? Tools.parseDouble(range[1]) : Double.NaN;
                firstC = Double.IsNaN(c1) ? 1 : (int)c1;
                lastC = Double.IsNaN(c2) ? firstC : (int)c2;
                if (firstC < 1) firstC = 1;
                if (lastC > nChannels) lastC = nChannels;
                if (firstC > lastC) { firstC = 1; lastC = nChannels; }
            }
            else
                firstC = lastC = 1;
            if (nSlices > 1)
            {
                string[] range = Tools.split(gd.getNextString(), " -");
                double z1 = Tools.parseDouble(range[0]);
                double z2 = range.Length == 2 ? Tools.parseDouble(range[1]) : Double.NaN;
                firstZ = Double.IsNaN(z1) ? 1 : (int)z1;
                lastZ = Double.IsNaN(z2) ? firstZ : (int)z2;
                if (firstZ < 1) firstZ = 1;
                if (lastZ > nSlices) lastZ = nSlices;
                if (firstZ > lastZ) { firstZ = 1; lastZ = nSlices; }
            }
            else
                firstZ = lastZ = 1;
            if (nFrames > 1)
            {
                string[] range = Tools.split(gd.getNextString(), " -");
                double t1 = Tools.parseDouble(range[0]);
                double t2 = range.Length == 2 ? Tools.parseDouble(range[1]) : Double.NaN;
                firstT = Double.IsNaN(t1) ? 1 : (int)t1;
                lastT = Double.IsNaN(t2) ? firstT : (int)t2;
                if (firstT < 1) firstT = 1;
                if (lastT > nFrames) lastT = nFrames;
                if (firstT > lastT) { firstT = 1; lastT = nFrames; }
            }
            else
                firstT = lastT = 1;
            if (!isMacro)
                staticDuplicateStack = duplicateStack;
            return newTitle;
        }

        public static Overlay cropOverlay(Overlay overlay, Rectangle bounds)
        {
            return overlay.crop(bounds);
        }

        private void textValueChanged(object sender, EventArgs e)
        {
            if (IJ.debugMode) IJ.log("Duplicator.textValueChanged: " + e);
            if (sender == titleField && titleField != null)
            {
                if (!titleField.Text.Equals(getNewTitle()))
                    titleChanged = true;
            }
            else if (stackCheckbox != null)
                stackCheckbox.Checked = true;
        }

        private void itemStateChanged(object sender, EventArgs e)
        {
            if (stackCheckbox != null)
                duplicateStack = stackCheckbox.Checked;
            if (titleField != null)
            {
                string title = getNewTitle();
                if (title != null && !title.Equals(titleField.Text))
                {
                    titleField.Text = title;
                    if (gd != null) gd.setDefaultString(0, title);
                }
            }
        }

        public static void ignoreNextSelection()
        {
            ignoreNextSelectionFlag = true;
        }

        /*
        * Returns the part of 'roi' overlaping 'imp'
        * Author Marcel Boeglin 2013.12.15
        */
        Roi cropRoi(ImagePlus imp, Roi roi)
        {
            if (roi==null)
                return null;
            if (imp==null)
                return roi;
            Rectangle b = roi.getBounds();
            if (b.Width==0 || b.Height==0)
                return null; // zero area
            int w = imp.getWidth();
            int h = imp.getHeight();
            if (b.X<0 || b.Y<0 || b.X+b.Width>w || b.Y+b.Height>h)
            {
                ShapeRoi shape1 = new ShapeRoi(roi);
                ShapeRoi shape2 = new ShapeRoi(new Roi(0, 0, w, h));
                roi = shape2.and(shape1);
            }
            if (roi.getBounds().Width==0 || roi.getBounds().Height==0)
                throw new ArgumentException("Selection is outside the image");
            return roi;
        }
    }
}
