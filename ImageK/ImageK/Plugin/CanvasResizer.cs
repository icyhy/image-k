using System;
using ImageK.Gui;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the Image/Adjust/Canvas Size command.
        It changes the canvas size of an image or stack without resizing the image.
        The border is filled with the current background color. */
    public class CanvasResizer : PlugIn
    {
        bool zeroFill = Prefs.get("resizer.zero", false);

        public void run(string arg)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            int wOld = imp.getWidth();
            int hOld = imp.getHeight();
            if (!imp.okToDeleteRoi()) return;

            ImageStack stackOld = imp.getStack();
            bool fIsStack = stackOld != null && stackOld.getSize() > 1;

            string[] sPositions =
            {
                "Top-Left", "Top-Center", "Top-Right",
                "Center-Left", "Center", "Center-Right",
                "Bottom-Left", "Bottom-Center", "Bottom-Right"
            };

            string strTitle = fIsStack ? "Resize Stack Canvas" : "Resize Image Canvas";
            GenericDialog gd = new GenericDialog(strTitle);
            gd.addNumericField("Width:", wOld, 0, 5, "pixels");
            gd.addNumericField("Height:", hOld, 0, 5, "pixels");
            gd.addChoice("Position:", sPositions, sPositions[4]);
            gd.addCheckbox("Zero Fill", zeroFill);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            int wNew = (int)gd.getNextNumber();
            int hNew = (int)gd.getNextNumber();
            int iPos = gd.getNextChoiceIndex();
            zeroFill = gd.getNextBoolean();
            Prefs.set("resizer.zero", zeroFill);

            int xOff, yOff;
            int xC = (wNew - wOld) / 2;
            int xR = wNew - wOld;
            int yC = (hNew - hOld) / 2;
            int yB = hNew - hOld;

            switch (iPos)
            {
                case 0: xOff = 0; yOff = 0; break;
                case 1: xOff = xC; yOff = 0; break;
                case 2: xOff = xR; yOff = 0; break;
                case 3: xOff = 0; yOff = yC; break;
                case 4: xOff = xC; yOff = yC; break;
                case 5: xOff = xR; yOff = yC; break;
                case 6: xOff = 0; yOff = yB; break;
                case 7: xOff = xC; yOff = yB; break;
                case 8: xOff = xR; yOff = yB; break;
                default: xOff = xC; yOff = yC; break;
            }

            resizeCanvas(imp, wNew, hNew, xOff, yOff, zeroFill);
        }

        internal void resizeCanvas(ImagePlus imp, int wNew, int hNew, int xOff, int yOff, bool zeroFillFlag)
        {
            this.zeroFill = zeroFillFlag;
            ImageStack stackOld = imp.getStack();
            bool fIsStack = stackOld != null && stackOld.getSize() > 1;
            if (fIsStack)
            {
                ImageStack stackNew = expandStack(stackOld, wNew, hNew, xOff, yOff);
                imp.setStack(null, stackNew);
            }
            else
            {
                if (!IJ.isMacro())
                    Undo.setup(Undo.COMPOUND_FILTER, imp);
                ImageWindow win = imp.getWindow();
                if (win is PlotWindow pw)
                    pw.getPlot().setFrozen(true);
                ImageProcessor newIP = expandImage(imp.getProcessor(), wNew, hNew, xOff, yOff);
                imp.setProcessor(null, newIP);
                if (!IJ.isMacro())
                    Undo.setup(Undo.COMPOUND_FILTER_DONE, imp);
            }
            Overlay overlay = imp.getOverlay();
            if (overlay != null)
                overlay.translate(xOff, yOff);
        }

        public ImageStack expandStack(ImageStack stackOld, int wNew, int hNew, int xOff, int yOff)
        {
            int nFrames = stackOld.getSize();
            ImageProcessor ipOld = stackOld.getProcessor(1);
            ImageStack stackNew = new ImageStack(wNew, hNew, stackOld.getColorModel());

            for (int i = 1; i <= nFrames; i++)
            {
                IJ.showProgress((double)i / nFrames);
                ImageProcessor ipNew = ipOld.createProcessor(wNew, hNew);
                if (zeroFill)
                    ipNew.setValue(0.0);
                else
                    ipNew.setGlobalBackgroundColor();
                ipNew.fill();
                ipNew.insert(stackOld.getProcessor(i), xOff, yOff);
                stackNew.addSlice(stackOld.getSliceLabel(i), ipNew);
            }
            return stackNew;
        }

        public ImageProcessor expandImage(ImageProcessor ipOld, int wNew, int hNew, int xOff, int yOff)
        {
            ImageProcessor ipNew = ipOld.createProcessor(wNew, hNew);
            if (zeroFill)
                ipNew.setValue(0.0);
            else
                ipNew.setGlobalBackgroundColor();
            ipNew.fill();
            ipNew.insert(ipOld, xOff, yOff);
            return ipNew;
        }
    }
}
