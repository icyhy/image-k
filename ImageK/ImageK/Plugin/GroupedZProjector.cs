using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;

namespace ImageK.Plugin
{
    /** Implements the Image/Stacks/Tools/Grouped Z Project command. */
    public class GroupedZProjector : PlugIn
    {
        private static int method = ZProjector.AVG_METHOD;
        private int groupSize;

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            int size = imp.getStackSize();
            if (size == 1)
            {
                IJ.error("Z Project", "This command requires a stack");
                return;
            }
            if (imp.isHyperStack())
            {
                new ZProjector().run2(imp, "");
                return;
            }
            if (!showDialog(imp))
                return;
            ImagePlus imp2 = groupZProject(imp, method, groupSize);
            if (imp2 == null)
                return;
            imp2.setCalibration(imp.getCalibration());
            Calibration cal = imp2.getCalibration();
            cal.pixelDepth *= groupSize;
            if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                imp2.Show();
            else
                WindowManager.setTempCurrentImage(imp2);
        }

        public ImagePlus groupZProject(ImagePlus imp, int method, int groupSize)
        {
            if (method < 0 || method >= ZProjector.METHODS.Length || groupSize <= 0 || imp.getStackSize() % groupSize != 0)
                return null;
            int[] dim = imp.getDimensions();
            int projectedStackSize = imp.getStackSize() / groupSize;
            imp.setDimensions(1, groupSize, projectedStackSize);
            ZProjector zp = new ZProjector(imp);
            zp.setMethod(method);
            zp.setStartSlice(1);
            zp.setStopSlice(groupSize);
            zp.doHyperStackProjection(true);
            imp.setDimensions(dim[2], dim[3], dim[4]);

            ImagePlus zProjectorOutput = zp.getProjection();
            int[] zProjectDim = zProjectorOutput.getDimensions();
            for (int i = 2; i < dim.Length; i++)
                zProjectDim[i] = dim[i] != 1 ? projectedStackSize : 1;
            zProjectorOutput.setDimensions(zProjectDim[2], zProjectDim[3], zProjectDim[4]);
            return zProjectorOutput;
        }

        private bool showDialog(ImagePlus imp)
        {
            int size = imp.getStackSize();
            GenericDialog gd = new GenericDialog("Z Project");
            gd.addChoice("Projection method:", ZProjector.METHODS, ZProjector.METHODS[method]);
            gd.addNumericField("Group size:", size, 0);
            string factors = "Valid factors: ";
            int i = 1, count = 0;
            while (i <= size && count < 10)
            {
                if (size % i == 0)
                {
                    count++;
                    factors += " " + i + ",";
                }
                i++;
            }
            gd.setInsets(10, 0, 0);
            gd.addMessage(factors + "...");
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            method = gd.getNextChoiceIndex();
            groupSize = (int)gd.getNextNumber();
            if (groupSize < 1 || groupSize > size || (size % groupSize) != 0)
            {
                IJ.error("ZProject", "Group size must divide evenly into the stack size.");
                return false;
            }
            return true;
        }
    }
}
