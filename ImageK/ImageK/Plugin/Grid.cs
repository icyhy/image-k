using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This class implements the Analyze/Tools/Grid command. */
    public class Grid : PlugIn, DialogListener
    {
        private const string OPTIONS = "grid.options";
        private const string GRID = "|GRID|";
        private const double crossSize = 0.1;
        private static readonly string[] colors = { "Red", "Green", "Blue", "Magenta", "Cyan", "Yellow", "Orange", "Black", "White" };
        private const int LINES = 0, HLINES = 1, CROSSES = 2, POINTS = 3, CIRCLES = 4;
        private static readonly string[] types = { "Lines", "Horizontal Lines", "Crosses", "Points", "Circles", "None" };
        private readonly Random random = new Random();
        private ImagePlus imp;
        private double tileWidth, tileHeight;
        private int xstart, ystart;
        private int linesV, linesH;
        private double pixelWidth = 1.0, pixelHeight = 1.0;
        private string units = "pixels";
        private bool isMacro;
        private Roi gridOnEntry;

        private string type = types[LINES];
        private double areaPerPoint;
        private static double saveAreaPerPoint;
        private string color = "Cyan";
        private bool bold;
        private bool randomOffset;
        private bool centered;
        private CheckBox centerCheckbox, randomCheckbox;

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null)
                return;
            Overlay overlay = imp.getOverlay();
            int index = overlay != null ? overlay.getIndex(GRID) : -1;
            if (index >= 0)
                gridOnEntry = overlay.get(index);
            if (showDialog() && !isMacro)
                saveSettings();
        }

        private void drawCircles(double size)
        {
            double R = size * tileWidth;
            if (R < 1) R = 1;
            if (bold && type.Equals(types[POINTS])) R *= 1.5;
            const double kappa = 0.5522847498;
            GeneralPath path = new GeneralPath();
            for (int h = 0; h < linesV; h++)
            {
                for (int v = 0; v < linesH; v++)
                {
                    double x = xstart + h * tileWidth;
                    double y = ystart + v * tileHeight;
                    path.moveTo((float)x, (float)(y - R));
                    path.curveTo((float)(x + R * kappa), (float)(y - R), (float)(x + R), (float)(y - R * kappa), (float)(x + R), (float)y);
                    path.curveTo((float)(x + R), (float)(y + R * kappa), (float)(x + R * kappa), (float)(y + R), (float)x, (float)(y + R));
                    path.curveTo((float)(x - R * kappa), (float)(y + R), (float)(x - R), (float)(y + R * kappa), (float)(x - R), (float)y);
                    path.curveTo((float)(x - R), (float)(y - R * kappa), (float)(x - R * kappa), (float)(y - R), (float)x, (float)(y - R));
                    path.closePath();
                }
            }
            drawGrid(path);
        }

        private void drawCrosses()
        {
            GeneralPath path = new GeneralPath();
            double arm = crossSize * tileWidth;
            if (arm < 3) arm = 3;
            for (int h = 0; h < linesV; h++)
            {
                for (int v = 0; v < linesH; v++)
                {
                    double x = xstart + h * tileWidth;
                    double y = ystart + v * tileHeight;
                    path.moveTo((float)(x - arm), (float)y);
                    path.lineTo((float)(x + arm), (float)y);
                    path.moveTo((float)x, (float)(y - arm));
                    path.lineTo((float)x, (float)(y + arm));
                }
            }
            drawGrid(path);
        }

        private void drawLines()
        {
            GeneralPath path = new GeneralPath();
            int width = imp.getWidth();
            int height = imp.getHeight();
            for (int i = 0; i < linesV; i++)
            {
                float xoff = (float)(xstart + i * tileWidth);
                path.moveTo(xoff, 0f);
                path.lineTo(xoff, height);
            }
            for (int i = 0; i < linesH; i++)
            {
                float yoff = (float)(ystart + i * tileHeight);
                path.moveTo(0f, yoff);
                path.lineTo(width, yoff);
            }
            drawGrid(path);
        }

        private void drawHorizontalLines()
        {
            GeneralPath path = new GeneralPath();
            int width = imp.getWidth();
            for (int i = 0; i < linesH; i++)
            {
                float yoff = (float)(ystart + i * tileHeight);
                path.moveTo(0f, yoff);
                path.lineTo(width, yoff);
            }
            drawGrid(path);
        }

        private void drawGrid(Shape shape)
        {
            if (shape == null)
            {
                Overlay overlay = imp.getOverlay();
                if (overlay != null)
                {
                    if (overlay.size() > 1)
                    {
                        overlay.remove(GRID);
                        imp.draw();
                    }
                    else
                    {
                        imp.setOverlay(null);
                    }
                }
            }
            else
            {
                Roi roi = new ShapeRoi(shape);
                roi.setStrokeColor(Colors.getColor(color, Color.Cyan));
                if (bold && linesV * linesH < 5000)
                {
                    ImageCanvas ic = imp.getCanvas();
                    double mag = ic != null ? ic.getMagnification() : 1.0;
                    double width = 2.0;
                    if (mag < 1.0)
                        width = width / mag;
                    roi.setStrokeWidth(width);
                }
                IJ.ShowStatus((linesV * linesH) + " nodes");
                Overlay overlay = imp.getOverlay();
                if (overlay != null)
                    overlay.remove(GRID);
                else
                    overlay = new Overlay();
                overlay.add(roi, GRID);
                imp.setOverlay(overlay);
            }
        }

        private bool showDialog()
        {
            isMacro = Macro.GetOptions() != null;
            if (!isMacro)
                getSettings();
            int width = imp.getWidth();
            int height = imp.getHeight();
            Calibration cal = imp.getCalibration();
            int places;
            if (cal.scaled())
            {
                pixelWidth = cal.pixelWidth;
                pixelHeight = cal.pixelHeight;
                units = cal.getUnits();
                places = 2;
            }
            else
            {
                pixelWidth = 1.0;
                pixelHeight = 1.0;
                units = "pixels";
                places = 0;
            }
            if (areaPerPoint == 0.0)
                areaPerPoint = (width * cal.pixelWidth * height * cal.pixelHeight) / 81.0;

            GenericDialog gd = new GenericDialog("Grid...");
            gd.addChoice("Grid type:", types, type);
            gd.addNumericField("Area per point:", areaPerPoint, places, 6, units + "^2");
            gd.addChoice("Color:", colors, color);
            gd.addCheckbox("Bold", bold);
            gd.addCheckbox("Center grid on image", centered);
            gd.addCheckbox("Random offset", randomOffset);
            gd.addDialogListener(this);
            if (!isMacro)
            {
                ArrayList cbs = gd.getCheckboxes();
                if (cbs != null && cbs.Count >= 3)
                {
                    centerCheckbox = cbs[1] as CheckBox;
                    randomCheckbox = cbs[2] as CheckBox;
                }
            }
            dialogItemChanged(gd, EventArgs.Empty);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                Overlay overlay = imp.getOverlay();
                if (overlay != null && gridOnEntry != null)
                {
                    overlay.remove(GRID);
                    overlay.add(gridOnEntry);
                    imp.draw();
                }
                else
                {
                    drawGrid(null);
                }
                return false;
            }
            return true;
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            int width = imp.getWidth();
            int height = imp.getHeight();
            type = gd.getNextChoice();
            areaPerPoint = gd.getNextNumber();
            color = gd.getNextChoice();
            bold = gd.getNextBoolean();
            centered = gd.getNextBoolean();
            randomOffset = gd.getNextBoolean();
            if (randomOffset)
            {
                centered = false;
                if (centerCheckbox != null)
                    centerCheckbox.Checked = false;
            }
            double minArea = (width * height) / 50000.0;
            if (type.Equals(types[CROSSES]) && minArea < 50.0)
                minArea = 50.0;
            else if (minArea < 16)
                minArea = 16.0;
            if (areaPerPoint / (pixelWidth * pixelHeight) < minArea)
            {
                string err = "\"Area per Point\" too small";
                if (gd.wasOKed())
                    IJ.error("Grid", err);
                else
                    IJ.ShowStatus(err);
                return true;
            }
            double tileSize = Math.Sqrt(areaPerPoint);
            tileWidth = tileSize / pixelWidth;
            tileHeight = tileSize / pixelHeight;
            if (centered)
            {
                xstart = (int)Math.Round((width % tileWidth) / 2.0, MidpointRounding.AwayFromZero);
                ystart = (int)Math.Round((height % tileHeight) / 2.0, MidpointRounding.AwayFromZero);
            }
            else if (randomOffset)
            {
                xstart = (int)(random.NextDouble() * tileWidth);
                ystart = (int)(random.NextDouble() * tileHeight);
            }
            else
            {
                xstart = (int)(tileWidth / 2.0 + 0.5);
                ystart = (int)(tileHeight / 2.0 + 0.5);
            }
            linesV = (int)((width - xstart) / tileWidth) + 1;
            linesH = (int)((height - ystart) / tileHeight) + 1;
            if (gd.invalidNumber())
                return true;
            drawGrid();
            return true;
        }

        private void drawGrid()
        {
            if (type.Equals(types[LINES]))
                drawLines();
            else if (type.Equals(types[HLINES]))
                drawHorizontalLines();
            else if (type.Equals(types[CROSSES]))
                drawCrosses();
            else if (type.Equals(types[POINTS]))
                drawCircles(0.01);
            else if (type.Equals(types[CIRCLES]))
                drawCircles(0.1);
            else
                drawGrid(null);
        }

        private void getSettings()
        {
            string prefs = Prefs.get(OPTIONS, "Lines,Cyan,-");
            string[] options = Tools.split(prefs, ",");
            if (options.Length >= 3)
            {
                type = options[0];
                if ("None".Equals(type))
                    type = types[LINES];
                areaPerPoint = saveAreaPerPoint;
                color = options[1];
                bold = options[2].Contains("bold");
                centered = options[2].Contains("centered");
                randomOffset = options[2].Contains("random");
                if (centered)
                    randomOffset = false;
            }
        }

        private void saveSettings()
        {
            string options = type + "," + color + ",";
            string options2 = (bold ? "bold " : "") + (centered ? "centered " : "") + (randomOffset ? "random " : "");
            if (options2.Length == 0)
                options2 = "-";
            Prefs.set(OPTIONS, options + options2);
            saveAreaPerPoint = areaPerPoint;
        }
    }
}
