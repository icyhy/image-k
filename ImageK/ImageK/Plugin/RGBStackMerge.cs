#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/27 16:36:57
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
using ImageK.Gui;
using ImageK.Java;
using ImageK.Process;

namespace ImageK.Plugin
{
    /// <summary>
	/// This plugin implements the Image/Color/Merge Channels command.
	/// </summary>
	public class RGBStackMerge:PlugIn
    {
        private static string none = "*None*";
        private static int maxChannels = 7;
        private static string[] colors = { "red", "green", "blue", "gray", "cyan", "magenta", "yellow" };
        private static bool staticCreateComposite = true;
        private static bool staticKeep;
        private static bool staticIgnoreLuts;
        private ImagePlus imp;
        private byte[] blank;
        private bool ignoreLuts;
        private bool autoFillDisabled;
        private string firstChannelName;
        private bool scaleWhenConverting = true;

        public void run(string arg)
        {
            imp = WindowManager.getCurrentImage();
            mergeStacks();
        }

        public static ImagePlus mergeChannels(ImagePlus[] images, bool keepSourceImages)
        {
            RGBStackMerge rgbsm = new RGBStackMerge();
            return rgbsm.mergeHyperstacks(images, keepSourceImages);
        }

		/** Combines up to seven grayscale stacks into one RGB or composite stack. */
		public void mergeStacks()
		{
			int[] wList = WindowManager.getIDList();
			if (wList == null)
			{
				error("No images are open.");
				return;
			}

			string[] titles = new string[wList.Length + 1];
			for (int i = 0; i < wList.Length; i++)
			{
				ImagePlus imp = WindowManager.getImage(wList[i]);
				titles[i] = imp != null ? imp.getTitle() : "";
			}
			titles[wList.Length] = none;
			string[] names = getInitialNames(titles);
			bool createComposite = staticCreateComposite;
			bool keep = staticKeep;
			ignoreLuts = staticIgnoreLuts;

			string? options = Macro.GetOptions();
			bool macro = IJ.MacroRunning() && options != null;
			if (macro)
			{
				createComposite = keep = ignoreLuts = false;
				options = options.Replace("red=", "c1=");
				options = options.Replace("green=", "c2=");
				options = options.Replace("blue=", "c3=");
				options = options.Replace("gray=", "c4=");
				Macro.setOptions(options);
			}

			GenericDialog gd = new GenericDialog("Merge Channels");
			gd.addChoice("C1 (red):", titles, macro ? none : names[0]);
			gd.addChoice("C2 (green):", titles, macro ? none : names[1]);
			gd.addChoice("C3 (blue):", titles, macro ? none : names[2]);
			gd.addChoice("C4 (gray):", titles, macro ? none : names[3]);
			gd.addChoice("C5 (cyan):", titles, macro ? none : names[4]);
			gd.addChoice("C6 (magenta):", titles, macro ? none : names[5]);
			gd.addChoice("C7 (yellow):", titles, macro ? none : names[6]);

			gd.addCheckbox("Create composite", createComposite);
			gd.addCheckbox("Keep source images", keep);
			gd.addCheckbox("Ignore source LUTs", ignoreLuts);
			gd.showDialog();
			if (gd.wasCanceled())
				return;
			int[] index = new int[maxChannels];
			for (int i = 0; i < maxChannels; i++)
			{
				index[i] = gd.getNextChoiceIndex();
			}
			createComposite = gd.getNextBoolean();
			keep = gd.getNextBoolean();
			ignoreLuts = gd.getNextBoolean();
			if (!macro)
			{
				staticCreateComposite = createComposite;
				staticKeep = keep;
				staticIgnoreLuts = ignoreLuts;
			}

			ImagePlus[] images = new ImagePlus[maxChannels];
			int stackSize = 0;
			int width = 0;
			int height = 0;
			int bitDepth = 0;
			int slices = 0;
			int frames = 0;
			for (int i = 0; i < maxChannels; i++)
			{
				//IJ.log(i+"  "+index[i]+"	"+titles[index[i]]+"  "+wList.length);
				if (index[i] < wList.Length)
				{
					images[i] = WindowManager.getImage(wList[index[i]]);
					if (width == 0)
					{
						width = images[i].getWidth();
						height = images[i].getHeight();
						stackSize = images[i].getStackSize();
						bitDepth = images[i].getBitDepth();
						slices = images[i].getNSlices();
						frames = images[i].getNFrames();
					}
				}
			}
			if (width == 0)
			{
				error("There must be at least one source image or stack.");
				return;
			}

			bool mergeHyperstacks = false;
			for (int i = 0; i < maxChannels; i++)
			{
				ImagePlus img = images[i];
				if (img == null) continue;
				if (img.getStackSize() != stackSize)
				{
					error("The source stacks must have the same number of images.");
					return;
				}
				if (img.isHyperStack())
				{
					if (img.isComposite())
					{
						//todo:
						// CompositeImage ci = (CompositeImage)img;
						// if (ci.getMode() != IJ.COMPOSITE)
						// {
						// 	ci.setMode(IJ.COMPOSITE);
						// 	img.updateAndDraw();
						// 	if (!IJ.isMacro()) IJ.run("Channels Tool...");
						// 	return;
						// }
					}
					if (bitDepth == 24)
					{
						error("Source hyperstacks cannot be RGB.");
						return;
					}
					if (img.getNChannels() > 1)
					{
						error("Source hyperstacks cannot have more than 1 channel.");
						return;
					}
					if (img.getNSlices() != slices || img.getNFrames() != frames)
					{
						error("Source hyperstacks must have the same dimensions.");
						return;
					}
					mergeHyperstacks = true;
				} // isHyperStack
				if (img.getWidth() != width || images[i].getHeight() != height)
				{
					error("The source images or stacks must have the same width and height.");
					return;
				}
				if (createComposite && img.getBitDepth() != bitDepth)
				{
					error("The source images must have the same bit depth.");
					return;
				}
			}

			ImageStack[] stacks = new ImageStack[maxChannels];
			for (int i = 0; i < maxChannels; i++)
				stacks[i] = images[i] != null ? images[i].getStack() : null;
			ImagePlus imp2;
			bool fourOrMoreChannelRGB = false;
			for (int i = 3; i < maxChannels; i++)
			{
				if (stacks[i] != null)
				{
					if (!createComposite)
						fourOrMoreChannelRGB = true;
					createComposite = true;
				}
			}
			if (fourOrMoreChannelRGB)
				createComposite = true;
			bool isRGB = false;
			int extraIChannels = 0;
			for (int i = 0; i < maxChannels; i++)
			{
				if (images[i] != null)
				{
					if (i > 2)
						extraIChannels++;
					if (images[i].getBitDepth() == 24)
						isRGB = true;
				}
			}
			if (isRGB && extraIChannels > 0)
			{
				imp2 = mergeUsingRGBProjection(images, createComposite);
			}
			// else if ((createComposite && !isRGB) || mergeHyperstacks)
			// {
				// imp2 = mergeHyperstacks(images, keep);
				// if (imp2 == null) return;
			// }
			else
			{
				ImageStack rgb = mergeStacks(width, height, stackSize, stacks[0], stacks[1], stacks[2], keep);
				imp2 = new ImagePlus("RGB", rgb);
				if (createComposite)
				{
					//todo：
					// imp2 = CompositeConverter.makeComposite(imp2);
					// imp2.setTitle("Composite");
				}
			}
			for (int i = 0; i < images.Length; i++)
			{
				if (images[i] != null)
				{
					imp2.setCalibration(images[i].getCalibration());
					break;
				}
			}
			if (fourOrMoreChannelRGB)
			{
				//todo:
				// if (imp2.getNSlices() == 1 && imp2.getNFrames() == 1)
				// {
				// 	imp2 = imp2.flatten();
				// 	imp2.setTitle("RGB");
				// }
			}
			imp2.Show();
			if (!keep)
			{
				for (int i = 0; i < maxChannels; i++)
				{
					if (images[i] != null)
					{
						images[i].changes = false;
						images[i].close();
					}
				}
				if (imp2.getWindow() != null)
					IJ.selectWindow(imp2.getID());
			}
		}

        private string[] getInitialNames(string[] titles)
        {
            string[] names = new string[maxChannels];
            for (int i = 0; i < maxChannels; i++)
                names[i] = getName(i + 1, titles);
            return names;
        }

        private string getName(int channel, string[] titles)
        {
            if (autoFillDisabled)
                return none;
            string str = "C" + channel;
            string name = null;
            for (int i = titles.Length - 1; i >= 0; i--)
            {
                if (titles != null && titles[i].StartsWith(str) && (firstChannelName == null || titles[i].Contains(firstChannelName)))
                {
                    name = titles[i];
                    if (channel == 1)
                    {
                        if (name == null || name.Length < 3)
                            return none;
                        firstChannelName = name.Substring(3);
                    }
                    break;
                }
            }
            if (name == null)
            {
                for (int i = titles.Length - 1; i >= 0; i--)
                {
                    int index = titles[i].IndexOf(colors[channel - 1]);
                    if (titles != null && index != -1 && (firstChannelName == null || titles[i].Contains(firstChannelName)))
                    {
                        name = titles[i];
                        if (channel == 1 && index > 0)
                            firstChannelName = name.Substring(0, index - 1);
                        break;
                    }
                }
            }
            if (channel == 1 && name == null)
                autoFillDisabled = true;
            if (name != null)
                return name;
            else
                return none;
        }

		public ImagePlus mergeHyperstacks(ImagePlus[] images, bool keep)
		{
			int n = images.Length;
			int channels = 0;
			for (int i = 0; i < n; i++)
			{
				if (images[i] != null) channels++;
			}
			if (channels < 2) return null;
			ImagePlus[] images2 = new ImagePlus[channels];
			Color[] defaultColors = { Color.Red, Color.Lime, Color.Blue, Color.White, Color.Cyan, Color.Magenta, Color.Yellow };
			Color[] colors = new Color[channels];
			int j = 0;
			for (int i = 0; i < n; i++)
			{
				if (images[i] != null)
				{
					images2[j] = images[i];
					if (i < defaultColors.Length)
						colors[j] = defaultColors[i];
					j++;
				}
			}
			images = images2;
			ImageStack[] stacks = new ImageStack[channels];
			for (int i = 0; i < channels; i++)
			{
				ImagePlus implus2 = images[i];
				if (isDuplicate(i, images))
                    implus2 = implus2.duplicate();
				stacks[i] = implus2.getStack();
			}
			ImagePlus imp = images[0];
			int w = imp.getWidth();
			int h = imp.getHeight();
			int slices = imp.getNSlices();
			int frames = imp.getNFrames();
			ImageStack stack2 = new ImageStack(w, h);
			//IJ.log("mergeHyperstacks: "+w+" "+h+" "+channels+" "+slices+" "+frames);
			int[] index = new int[channels];
			for (int t = 0; t < frames; t++)
			{
				for (int z = 0; z < slices; z++)
				{
					for (int c = 0; c < channels; c++)
					{
						ImageProcessor ip = stacks[c].getProcessor(index[c] + 1);
						if (keep)
							ip = ip.duplicate();
						stack2.addSlice(null, ip);
						if (keep)
							index[c]++;
						else
							stacks[c].deleteSlice(1);
					}
				}
			}
			string title = imp.getTitle();
			if (title.StartsWith("C1-"))
				title = title.Substring(3);
			else
				title = frames > 1 ? "Merged" : "Composite";
			ImagePlus imp2 = new ImagePlus(title, stack2);
			imp2.setDimensions(channels, slices, frames);
			imp2 = new CompositeImage(imp2, IJ.COMPOSITE);
			bool allGrayLuts = true;
			for (int c = 0; c < channels; c++)
			{
				if (images[c].getProcessor().isColorLut())
				{
					allGrayLuts = false;
					break;
				}
			}
			for (int c = 0; c < channels; c++)
			{
				ImageProcessor ip = images[c].getProcessor();
				IndexColorModel cm = (IndexColorModel)ip.getColorModel();
				LUT lut = null;
				if (c < colors.Length && colors[c] != null && (ignoreLuts || allGrayLuts))
				{
					lut = LUT.createLutFromColor(colors[c]);
					lut.min = ip.getMin();
					lut.max = ip.getMax();
				}
				else
					lut = new LUT(cm, ip.getMin(), ip.getMax());
				((CompositeImage)imp2).setChannelLut(lut, c + 1);
			}
			imp2.setOpenAsHyperStack(true);
			return imp2;
		}

        private bool isDuplicate(int index, ImagePlus[] images)
        {
            int count = 0;
            for (int i = 0; i < index; i++)
            {
                if (images[index] == images[i])
                    return true;
            }
            return false;
        }


        public ImageStack mergeStacks(int w, int h, int d, ImageStack red, ImageStack green, ImageStack blue, bool keep)
        {
            ImageStack rgb = new ImageStack(w, h);
            int inc = d / 10;
            if (inc < 1) inc = 1;
            ColorProcessor cp;
            int slice = 1;
            blank = new byte[w * h];
            byte[] redPixels, greenPixels, bluePixels;
            bool invertedRed = red != null ? red.getProcessor(1).isInvertedLut() : false;
            bool invertedGreen = green != null ? green.getProcessor(1).isInvertedLut() : false;
            bool invertedBlue = blue != null ? blue.getProcessor(1).isInvertedLut() : false;
            try
            {
                for (int i = 1; i <= d; i++)
                {
                    cp = new ColorProcessor(w, h);
                    redPixels = getPixels(red, slice, 0);
                    greenPixels = getPixels(green, slice, 1);
                    bluePixels = getPixels(blue, slice, 2);
                    if (invertedRed) redPixels = invert(redPixels);
                    if (invertedGreen) greenPixels = invert(greenPixels);
                    if (invertedBlue) bluePixels = invert(bluePixels);
                    cp.setRGB(redPixels, greenPixels, bluePixels);
                    if (keep)
                        slice++;
                    else
                    {
                        if (red != null) red.deleteSlice(1);
                        if (green != null && green != red) green.deleteSlice(1);
                        if (blue != null && blue != red && blue != green) blue.deleteSlice(1);
                    }
                    rgb.addSlice(null, cp);
                    if ((i % inc) == 0) IJ.showProgress((double)i / d);
                }
                IJ.showProgress(1.0);
            }
            catch (OutOfMemoryException o)
            {
                IJ.outOfMemory("Merge Stacks");
                IJ.showProgress(1.0);
            }
            return rgb;
        }

		private ImagePlus mergeUsingRGBProjection(ImagePlus[] images, bool createComposite)
        {
            ImageStack stack = new ImageStack(imp.getWidth(), imp.getHeight());
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null)
                    stack.addSlice(images[i].getProcessor());
            }
            ImagePlus imp2 = new ImagePlus("temp", stack);
            ZProjector zp = new ZProjector(imp2);
            zp.setMethod(ZProjector.MAX_METHOD);
            zp.doRGBProjection();
            imp2 = zp.getProjection();
            if (createComposite)
            {
				//todo:
                // imp2 = CompositeConverter.makeComposite(imp2);
                // imp2.setTitle("Composite");
            }
            else
                imp2.setTitle("RGB");
            return imp2;
        }

        byte[] getPixels(ImageStack stack, int slice, int color)
        {
            if (stack == null)
                return blank;
            Object pixels = stack.getPixels(slice);
            if (!(pixels is int[])) {
                if (pixels is byte[])
                return (byte[])pixels;
                else
                {
                    ImageProcessor ip = stack.getProcessor(slice);
                    ip = ip.convertToByte(scaleWhenConverting);
                    return (byte[])ip.getPixels();
                }
            } else
            { //RGB
                ColorProcessor cp = (ColorProcessor)stack.getProcessor(slice);
                return ((ColorProcessor)cp).getChannel(color + 1);
            }
        }

        byte[] invert(byte[] pixels)
        {
            byte[] pixels2 = new byte[pixels.Length];
			Array.Copy(pixels, 0, pixels2, 0, pixels.Length);
            for (int i = 0; i < pixels2.Length; i++)
                pixels2[i] = (byte)(255 - pixels2[i] & 255);
            return pixels2;
        }

		void error(string msg)
        {
            IJ.error("Merge Channels", msg);
        }

        public void setScaleWhenConverting(bool scale)
        {
            this.scaleWhenConverting = scale;
        }
	}
}
