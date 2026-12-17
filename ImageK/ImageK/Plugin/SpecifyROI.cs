using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;

namespace ImageK.Plugin
{
    /**
     * This plugin implements the Edit/Selection/Specify command.
     */
    public class SpecifyROI : PlugIn, DialogListener
    {
        private static double width, height, xRoi, yRoi;
        private static bool oval;
        private static bool square;
        private static bool centered;
        private static bool scaledUnits;
        private const int WIDTH = 0, HEIGHT = 1, X_ROI = 2, Y_ROI = 3;

        private int iSlice;
        private ImagePlus imp;
        private int stackSize;
        private bool listenerCalled;
        private double prevWidth, prevHeight;
        private bool prevSquare, prevCentered, prevScaledUnits;

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null || !imp.okToDeleteRoi())
                return;
            stackSize = imp.getStackSize();
            Roi roi = imp.getRoi();
            Calibration cal = imp.getCalibration();
            if (roi != null)
            {
                bool rectOrOval = roi.getType() == Roi.RECTANGLE || roi.getType() == Roi.OVAL;
                oval = rectOrOval && (roi.getType() == Roi.OVAL);
                Rectangle r = roi.getBounds();
                width = r.Width;
                height = r.Height;
                xRoi = r.X;
                yRoi = r.Y;
                if (scaledUnits && cal.scaledOrOffset())
                {
                    xRoi = cal.getX(xRoi);
                    yRoi = cal.getY(yRoi);
                    width = width * cal.pixelWidth;
                    height = height * cal.pixelHeight;
                }
                if (centered)
                {
                    xRoi += width / 2.0;
                    yRoi += height / 2.0;
                }
            }
            else if (!validDialogValues())
            {
                width = imp.getWidth() / 2;
                height = imp.getHeight() / 2;
                xRoi = width / 2;
                yRoi = height / 2;
            }
            iSlice = imp.getCurrentSlice();
            showDialog();
        }

        private bool validDialogValues()
        {
            Calibration cal = imp.getCalibration();
            double pw = cal.pixelWidth, ph = cal.pixelHeight;
            if (width / pw < 1 || height / ph < 1)
                return false;
            if (xRoi / pw > imp.getWidth() || yRoi / ph > imp.getHeight())
                return false;
            return true;
        }

        private void showDialog()
        {
            Calibration cal = imp.getCalibration();
            int digits = 0;
            if (scaledUnits && cal.scaledOrOffset())
                digits = 2;
            Roi roi = imp.getRoi();
            if (roi == null && !IJ.isMacro())
                drawRoi();

            prevWidth = width;
            prevHeight = height;
            prevSquare = square;
            prevCentered = centered;
            prevScaledUnits = scaledUnits;
            listenerCalled = false;

            GenericDialog gd = new GenericDialog("Specify");
            gd.addNumericField("Width:", width, digits);
            gd.addNumericField("Height:", height, digits);
            gd.addNumericField("X coordinate:", xRoi, digits);
            gd.addNumericField("Y coordinate:", yRoi, digits);
            if (stackSize > 1)
                gd.addNumericField("Slice:", iSlice, 0);
            gd.addCheckbox("Oval", oval);
            gd.addCheckbox("Constrain square/circle", square);
            gd.addCheckbox("Centered", centered);
            if (cal.scaledOrOffset())
            {
                bool unitsMatch = cal.getXUnit().Equals(cal.getYUnit());
                string units = unitsMatch ? cal.getUnits() : cal.getXUnit() + " x " + cal.getYUnit();
                gd.addCheckbox("Scaled units (" + units + ")", scaledUnits);
            }
            gd.addDialogListener(this);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                if (roi == null)
                    imp.deleteRoi();
                else
                    imp.setRoi(roi);
            }
            else if (!listenerCalled)
            {
                dialogItemChanged(gd, null);
            }
        }

        private void drawRoi()
        {
            double xPxl = xRoi;
            double yPxl = yRoi;
            if (centered)
            {
                xPxl -= width / 2.0;
                yPxl -= height / 2.0;
            }
            double widthPxl = width;
            double heightPxl = height;
            Calibration cal = imp.getCalibration();
            if (scaledUnits && cal.scaledOrOffset())
            {
                xPxl = cal.getRawX(xPxl);
                yPxl = cal.getRawY(yPxl);
                widthPxl /= cal.pixelWidth;
                heightPxl /= cal.pixelHeight;
            }
            Roi roi = oval
                ? new OvalRoi(xPxl, yPxl, widthPxl, heightPxl)
                : new Roi(xPxl, yPxl, widthPxl, heightPxl);
            imp.setRoi(roi);
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            listenerCalled = true;
            Calibration cal = imp.getCalibration();
            width = gd.getNextNumber();
            height = gd.getNextNumber();
            xRoi = gd.getNextNumber();
            yRoi = gd.getNextNumber();
            if (stackSize > 1)
                iSlice = (int)gd.getNextNumber();
            oval = gd.getNextBoolean();
            square = gd.getNextBoolean();
            centered = gd.getNextBoolean();
            if (cal.scaledOrOffset())
                scaledUnits = gd.getNextBoolean();
            if (gd.invalidNumber() || width <= 0 || height <= 0)
                return false;

            ArrayList numFields = gd.getNumericFields();
            bool newWidth = false, newHeight = false, newXY = false;
            if (e != null && !IJ.isMacro())
            {
                if (square && !prevSquare)
                {
                    width = 0.5 * (width + height);
                    height = width;
                    newWidth = true;
                    newHeight = true;
                }
                if (centered != prevCentered)
                {
                    double shiftBy = centered ? 0.5 : -0.5;
                    xRoi += shiftBy * width;
                    yRoi += shiftBy * height;
                    newXY = true;
                }
                if (square && width != height)
                {
                    if (width != prevWidth)
                    {
                        height = width;
                        newHeight = true;
                    }
                    else if (height != prevHeight)
                    {
                        width = height;
                        newWidth = true;
                    }
                }
                if (cal.scaledOrOffset() && scaledUnits != prevScaledUnits)
                {
                    if (scaledUnits)
                    {
                        width *= cal.pixelWidth;
                        height *= cal.pixelWidth;
                        xRoi = cal.getX(xRoi);
                        yRoi = cal.getY(yRoi);
                    }
                    else
                    {
                        width /= cal.pixelWidth;
                        height /= cal.pixelWidth;
                        xRoi = cal.getRawX(xRoi);
                        yRoi = cal.getRawY(yRoi);
                    }
                    newWidth = newHeight = newXY = true;
                }
            }

            prevWidth = width;
            prevHeight = height;
            prevSquare = square;
            prevCentered = centered;
            prevScaledUnits = scaledUnits;

            if (numFields != null && numFields.Count >= 4)
            {
                int digits = (scaledUnits || (int)width != width) ? 2 : 0;
                if (newWidth && numFields[WIDTH] is Control cw)
                    cw.Text = IJ.d2s(width, digits);
                if (newHeight && numFields[HEIGHT] is Control ch)
                    ch.Text = IJ.d2s(height, digits);
                digits = (scaledUnits || (int)xRoi != xRoi || (int)yRoi != yRoi) ? 2 : 0;
                if (newXY)
                {
                    if (numFields[X_ROI] is Control cx)
                        cx.Text = IJ.d2s(xRoi, digits);
                    if (numFields[Y_ROI] is Control cy)
                        cy.Text = IJ.d2s(yRoi, digits);
                }
            }

            if (stackSize > 1 && iSlice > 0 && iSlice <= stackSize)
                imp.setSlice(iSlice);
            if (!newWidth && !newHeight && !newXY)
                drawRoi();
            return true;
        }
    }
}
