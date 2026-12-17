using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Plugin.Filter
{
    /** This plugin implements the File/Page Setup and File/Print commands. */
    public class Printer : BasePlugInFilter
    {
        private ImagePlus? imp;
        private static double scaling = 100.0;
        private static bool drawBorder;
        private static bool center = true;
        private static bool label;
        private static bool printSelection;
        private static bool rotate;
        private static bool actualSize;
        private static int fontSize = 12;

        public static double getScaling() => scaling;
        public static bool isDrawBorder() => drawBorder;
        public static bool isCenter() => center;
        public static bool isLabel() => label;
        public static bool isPrintSelection() => printSelection;
        public static bool isRotate() => rotate;
        public static bool isActualSize() => actualSize;

        public static void resetDefaults()
        {
            scaling = 100.0;
            drawBorder = false;
            center = true;
            label = false;
            printSelection = false;
            rotate = false;
            actualSize = false;
        }

        public override int setup(string arg, ImagePlus imp)
        {
            if (string.Equals(arg, "setup", StringComparison.Ordinal))
            {
                pageSetup();
                return DONE;
            }
            this.imp = imp;
            IJ.register(typeof(Printer));
            return DOES_ALL + NO_CHANGES;
        }

        public override void run(ImageProcessor ip)
        {
            if (imp != null)
                print(imp);
        }

        public void pageSetup()
        {
            ImagePlus? current = WindowManager.getCurrentImage();
            Roi? roi = current != null ? current.getRoi() : null;
            bool isRoi = roi != null && roi.isArea();

            var gd = new GenericDialog("Page Setup");
            gd.addNumericField("Scale:", scaling, 0, 3, "%");
            gd.addCheckbox("Draw border", drawBorder);
            gd.addCheckbox("Center on page", center);
            gd.addCheckbox("Print title", label);
            if (isRoi)
                gd.addCheckbox("Selection only", printSelection);
            gd.addCheckbox("Rotate 90" + IJ.degreeSymbol, rotate);
            gd.addCheckbox("Print_actual size", actualSize);
            if (current != null)
                gd.enableYesNoCancel(" OK ", "Print");

            gd.showDialog();
            if (gd.wasCanceled())
                return;

            scaling = gd.getNextNumber();
            if (scaling < 5.0 || double.IsNaN(scaling))
                scaling = 5.0;
            drawBorder = gd.getNextBoolean();
            center = gd.getNextBoolean();
            label = gd.getNextBoolean();
            if (isRoi)
                printSelection = gd.getNextBoolean();
            else
                printSelection = false;
            rotate = gd.getNextBoolean();
            actualSize = gd.getNextBoolean();

            if (!gd.wasOKed() && current != null)
            {
                imp = current;
                print(current);
            }
        }

        public void print(ImagePlus imp)
        {
            this.imp = imp;
            using var doc = new PrintDocument
            {
                DocumentName = imp.getTitle()
            };
            doc.PrintPage += (_, e) =>
            {
                if (e.Graphics != null)
                {
                    Rectangle bounds = e.MarginBounds.Width > 0 && e.MarginBounds.Height > 0
                        ? e.MarginBounds
                        : e.PageBounds;
                    renderPage(e.Graphics, bounds);
                }
                e.HasMorePages = false;
            };

            if (IJ.MacroRunning() || IJ.isMacro())
            {
                imp.startTiming();
                try
                {
                    doc.Print();
                }
                catch (Exception e)
                {
                    IJ.log(e.ToString());
                }
                return;
            }

            using var dlg = new PrintDialog { Document = doc };
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                imp.startTiming();
                try
                {
                    doc.Print();
                }
                catch (Exception e)
                {
                    IJ.log(e.ToString());
                }
            }
        }

        /** Renders the image (and optional border/title) onto g within pageBounds.
            Public so tests can render directly into an off-screen Bitmap Graphics surface. */
        public void renderPage(Graphics g, Rectangle pageBounds)
        {
            if (imp == null || g == null)
                return;

            Roi? roi = imp.getRoi();
            ImagePlus imp2 = imp;
            if (imp2.getOverlay() != null && !imp2.getHideOverlay())
            {
                imp2.deleteRoi();
                imp2 = imp2.flatten();
            }

            ImageProcessor ip = imp2.getProcessor();
            if (printSelection && roi != null && roi.isArea())
            {
                ip.setRoi(roi);
                ip = ip.crop();
            }
            if (rotate)
                ip = ip.rotateLeft();

            int width = ip.getWidth();
            int height = ip.getHeight();
            int margin = drawBorder ? 1 : 0;
            double scale = scaling / 100.0;
            int dstWidth = (int)(width * scale);
            int dstHeight = (int)(height * scale);

            int pageX = pageBounds.X;
            int pageY = pageBounds.Y;
            int dstX = pageX + margin;
            int dstY = pageY + margin;
            double pageWidth = Math.Max(1.0, pageBounds.Width - 2 * margin);
            double pageHeight = Math.Max(1.0, pageBounds.Height - 2 * margin);

            if (label && pageWidth - dstWidth < fontSize + 5)
            {
                dstY += fontSize + 5;
                pageHeight = Math.Max(1.0, pageHeight - (fontSize + 5));
            }

            if (actualSize)
            {
                Calibration cal = imp.getCalibration();
                int unitIndex = ImageProperties.getUnitIndex(cal.getUnit());
                if (unitIndex != ImageProperties.OTHER_UNIT)
                {
                    double unitsPerCm = ImageProperties.getUnitsPerCm(unitIndex);
                    if (unitsPerCm > 0)
                    {
                        double widthInCm = width * cal.pixelWidth / unitsPerCm;
                        double heightInCm = height * cal.pixelHeight / unitsPerCm;
                        // PrintDocument uses 1/100 inch units (or pixels on off-screen target)
                        dstWidth = (int)(widthInCm * (72 * 0.3937) * scale);
                        dstHeight = (int)(heightInCm * (72 * 0.3937) * scale);
                    }
                }
                if (center && dstWidth < pageWidth && dstHeight < pageHeight)
                {
                    dstX += (int)((pageWidth - dstWidth) / 2);
                    dstY += (int)((pageHeight - dstHeight) / 2);
                }
            }
            else if (dstWidth > pageWidth || dstHeight > pageHeight)
            {
                double hscale = pageWidth / dstWidth;
                double vscale = pageHeight / dstHeight;
                double scale2 = Math.Min(hscale, vscale);
                dstWidth = Math.Max(1, (int)(dstWidth * scale2));
                dstHeight = Math.Max(1, (int)(dstHeight * scale2));
            }
            else if (center)
            {
                dstX += (int)((pageWidth - dstWidth) / 2);
                dstY += (int)((pageHeight - dstHeight) / 2);
            }

            using Image img = ip.createImage();
            g.DrawImage(img, new Rectangle(dstX, dstY, Math.Max(1, dstWidth), Math.Max(1, dstHeight)));

            if (drawBorder)
            {
                using var pen = new Pen(Color.Black, 1f);
                g.DrawRectangle(pen, dstX - 1, dstY - 1, Math.Max(1, dstWidth) + 1, Math.Max(1, dstHeight) + 1);
            }

            if (label)
            {
                using var font = new Font("SansSerif", fontSize, FontStyle.Regular);
                using var brush = new SolidBrush(Color.Black);
                g.DrawString(imp.getTitle(), font, brush, pageX + 5, pageY);
            }
        }
    }
}
