using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This class implements the Process/FFT/Math command. */
    public class FFTMath : PlugIn
    {
        public const int CONJUGATE_MULTIPLY = 0, MULTIPLY = 1, DIVIDE = 2;
        private static readonly string[] ops = { "Correlate", "Convolve", "Deconvolve" };
        private static int index1;
        private static int index2;
        private static int operation = CONJUGATE_MULTIPLY;
        private static bool doInverse = true;
        private static string title = "Result";
        private ImagePlus imp1, imp2;

        public void run(string arg)
        {
            if (showDialog())
            {
                ImagePlus res = doMath(imp1, imp2, operation, doInverse, title);
                if (res != null)
                    res.Show();
            }
        }

        public bool showDialog()
        {
            int[] wList = WindowManager.getIDList();
            if (wList == null)
            {
                IJ.noImage();
                return false;
            }
            int nGoodImages = 0;
            for (int i = 0; i < wList.Length; i++)
            {
                ImagePlus imp = WindowManager.getImage(wList[i]);
                if (imp == null || imp.getWidth() != imp.getHeight() || !FHT.isPowerOf2(imp.getWidth()))
                    wList[i] = 0;
                else
                    nGoodImages++;
            }
            if (nGoodImages == 0)
            {
                IJ.error("FFT Math", "Images must be a power of 2 size (256x256, 512x512, etc.)");
                return false;
            }
            int[] wList2 = new int[nGoodImages];
            string[] titles = new string[nGoodImages];
            for (int i = 0, i2 = 0; i < wList.Length; i++)
            {
                if (wList[i] == 0) continue;
                wList2[i2] = wList[i];
                ImagePlus imp = WindowManager.getImage(wList2[i2]);
                titles[i2] = imp != null ? imp.getTitle() : "";
                i2++;
            }
            if (index1 >= wList2.Length) index1 = 0;
            if (index2 >= wList2.Length) index2 = 0;
            if (WindowManager.getImage(title) != null)
                title = WindowManager.getUniqueName(title);
            GenericDialog gd = new GenericDialog("FFT Math");
            gd.addChoice("Image1: ", titles, titles[index1]);
            gd.addChoice("Operation:", ops, ops[operation]);
            gd.addChoice("Image2: ", titles, titles[index2]);
            gd.addStringField("Result:", title);
            gd.addCheckbox("Do inverse transform", doInverse);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            index1 = gd.getNextChoiceIndex();
            operation = gd.getNextChoiceIndex();
            index2 = gd.getNextChoiceIndex();
            title = gd.getNextString();
            doInverse = gd.getNextBoolean();
            imp1 = WindowManager.getImage(wList2[index1]);
            imp2 = WindowManager.getImage(wList2[index2]);
            return true;
        }

        public void doMath(ImagePlus imp1, ImagePlus imp2)
        {
            ImagePlus imp3 = doMath(imp1, imp2, operation, doInverse, title);
            if (imp3 != null)
                imp3.Show();
        }

        public static ImagePlus doMath(ImagePlus imp1, ImagePlus imp2, int op, bool inverseResult, string resultTitle = "Result")
        {
            FHT h1, h2 = null;
            ImageProcessor fht1 = imp1.getProperty("FHT") as ImageProcessor;
            if (fht1 != null)
                h1 = new FHT(fht1, true);
            else
            {
                IJ.ShowStatus("Converting to float");
                h1 = new FHT(imp1.getProcessor());
            }
            ImageProcessor fht2 = imp2.getProperty("FHT") as ImageProcessor;
            if (fht2 != null)
                h2 = new FHT(fht2, true);
            else if (imp2 != imp1)
                h2 = new FHT(imp2.getProcessor());

            if (!h1.powerOf2Size())
            {
                IJ.error("FFT Math", "Images must be a power of 2 size (256x256, 512x512, etc.)");
                return null;
            }
            if (imp1.getWidth() != imp2.getWidth())
            {
                IJ.error("FFT Math", "Images must be the same size");
                return null;
            }
            if (fht1 == null)
            {
                IJ.ShowStatus("Transform image1");
                h1.transform();
            }
            if (fht2 == null)
            {
                if (h2 == null)
                    h2 = new FHT(h1.duplicate(), true);
                else
                {
                    IJ.ShowStatus("Transform image2");
                    h2.transform();
                }
            }
            FHT result = null;
            switch (op)
            {
                case CONJUGATE_MULTIPLY:
                    IJ.ShowStatus("Complex conjugate multiply");
                    result = h1.conjugateMultiply(h2);
                    break;
                case MULTIPLY:
                    IJ.ShowStatus("Fourier domain multiply");
                    result = h1.multiply(h2);
                    break;
                case DIVIDE:
                    IJ.ShowStatus("Fourier domain divide");
                    result = h1.divide(h2);
                    break;
            }
            ImagePlus imp3;
            if (inverseResult)
            {
                IJ.ShowStatus("Inverse transform");
                result.inverseTransform();
                IJ.ShowStatus("Swap quadrants");
                result.swapQuadrants();
                IJ.ShowStatus("Display image");
                result.resetMinAndMax();
                imp3 = new ImagePlus(resultTitle, result);
            }
            else
            {
                IJ.ShowStatus("Power spectrum");
                ImageProcessor ps = result.getPowerSpectrum();
                imp3 = new ImagePlus(resultTitle, ps.convertToFloat());
                result.quadrantSwapNeeded = true;
                imp3.setProperty("FHT", result);
            }
            Calibration cal1 = imp1.getCalibration();
            Calibration cal2 = imp2.getCalibration();
            Calibration cal3 = cal1.scaled() ? cal1 : cal2;
            if (cal1.scaled() && cal2.scaled() && !cal1.equals(cal2))
                cal3 = null;
            imp3.setCalibration(cal3);
            cal3 = imp3.getCalibration();
            cal3.disableDensityCalibration();
            IJ.showProgress(1.0);
            return imp3;
        }
    }
}
