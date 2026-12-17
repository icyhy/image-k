using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** This plugin implements the commands in the Image/Overlay menu. */
    public class OverlayCommands : PlugIn
    {
        private static int opacity = 100;
        private static Roi defaultRoi;
        private static bool zeroTransparent;

        static OverlayCommands()
        {
            defaultRoi = new Roi(0, 0, 1, 1);
            defaultRoi.setPosition(1); // set stack positions by default
        }

        public void run(string arg)
        {
            if (arg == null)
                return;
            if (arg.Equals("add"))
                addSelection();
            else if (arg.Equals("image"))
                addImage(false);
            else if (arg.Equals("image-roi"))
                addImage(true);
            else if (arg.Equals("flatten"))
                flatten();
            else if (arg.Equals("hide"))
                hide();
            else if (arg.Equals("show"))
                show();
            else if (arg.Equals("remove"))
                remove();
            else if (arg.Equals("toggle"))
                toggle();
            else if (arg.Equals("from"))
                fromRoiManager();
            else if (arg.Equals("to"))
                toRoiManager();
            else if (arg.Equals("list"))
                list();
            else if (arg.Equals("measure"))
                measure();
            else if (arg.Equals("options"))
                options();
        }

        private void measure()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            Overlay overlay = imp.getOverlay();
            if (overlay == null)
            {
                IJ.error("Overlay required");
                return;
            }
            Roi roi0 = imp.getRoi();
            Roi roi1 = roi0;
            if (roi0 != null && !roi0.isArea())
                roi0 = null;
            bool isPoints = false;
            for (int i = 0; i < overlay.size(); i++)
            {
                Roi roi = (Roi)overlay.get(i).clone();
                if (roi0 != null && roi is PointRoi proi)
                {
                    isPoints = true;
                    PointRoi croppedRoi = proi.crop(roi0);
                    imp.setRoi(croppedRoi);
                    IJ.run(imp, "Measure", "");
                }
                else
                {
                    imp.setRoi(roi);
                    ImageStatistics stats = null;
                    if (roi0 != null)
                    {
                        ImageProcessor ip = imp.getProcessor();
                        stats = ImageStatistics.getStatistics(ip, Measurements.CENTROID, null);
                    }
                    if (stats == null || roi0.contains((int)stats.xCentroid, (int)stats.yCentroid))
                    {
                        if (stats != null)
                            roi.setFillColor(Color.Cyan);
                        IJ.run(imp, "Measure", "");
                    }
                }
            }
            imp.setRoi(roi1);
            if (roi0 != null && !IJ.isMacro() && !isPoints)
            {
                IJ.wait(3000);
                for (int i = 0; i < overlay.size(); i++)
                    overlay.get(i).setFillColor(Color.Empty);
                imp.draw();
            }
        }

        private void addSelection()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            string macroOptions = Macro.GetOptions();
            if (macroOptions != null && IJ.isMacro() && macroOptions.IndexOf("remove", StringComparison.Ordinal) != -1)
            {
                imp.setOverlay(null);
                return;
            }
            Roi roi = imp.getRoi();
            if (roi == null && imp.getOverlay() != null)
            {
                GenericDialog gd = new GenericDialog("No Selection");
                gd.addMessage("\"Overlay>Add\" requires a selection.");
                gd.setInsets(15, 40, 0);
                gd.addCheckbox("Remove existing overlay", false);
                gd.showDialog();
                if (gd.wasCanceled())
                    return;
                if (gd.getNextBoolean())
                {
                    Undo.setup(Undo.OVERLAY_ADDITION, imp);
                    imp.setOverlay(null);
                }
                return;
            }
            if (roi == null)
            {
                IJ.error("This command requires a selection.");
                return;
            }
            roi = (Roi)roi.clone();
            Overlay overlay = imp.getOverlay();
            if (!roi.isDrawingTool())
            {
                if (roi.getStroke() == null)
                    roi.setStrokeWidth(defaultRoi.getStrokeWidth());
                if (roi.getStrokeColor().IsEmpty || (Roi.getDefaultStrokeWidth() > 1 && !defaultRoi.getStrokeColor().IsEmpty))
                    roi.setStrokeColor(defaultRoi.getStrokeColor());
                if (roi.getFillColor().IsEmpty)
                    roi.setFillColor(defaultRoi.getFillColor());
            }
            setPosition(imp, roi);
            bool hasPosition = roi.getPosition() != 0 || roi.hasHyperStackPosition();
            bool points = roi is PointRoi && ((PolygonRoi)roi).getNCoordinates() > 1;
            if (IJ.altKeyDown() || (IJ.isMacro() && Macro.GetOptions() != null))
            {
                RoiProperties rp = new RoiProperties("Add to Overlay", imp, roi);
                if (!rp.showDialog())
                    return;
                bool hasPosition2 = roi.getPosition() != 0 || roi.hasHyperStackPosition();
                defaultRoi.setStrokeColor(roi.getStrokeColor());
                defaultRoi.setStrokeWidth(roi.getStrokeWidth());
                defaultRoi.setFillColor(roi.getFillColor());
                if (hasPosition2 != hasPosition)
                    defaultRoi.setPosition(hasPosition2 ? 1 : 0);
            }
            string name = roi.getName();
            bool newOverlay = name != null && name.Equals("new-overlay");
            if (roi.getStrokeColor().IsEmpty && roi.getFillColor().IsEmpty)
                roi.setStrokeColor(Roi.getColor());
            if (overlay == null || newOverlay)
                overlay = OverlayLabels.createOverlay();
            overlay.add(roi);
            imp.setOverlay(overlay);
            bool brushRoi = roi.getType() == Roi.COMPOSITE && ToolBar.getToolId() == ToolBar.OVAL && ToolBar.getBrushSize() > 0;
            if (points || (roi is ImageRoi) || (roi is Arrow && !Prefs.keepArrowSelections) || brushRoi)
                imp.deleteRoi();
            Undo.setup(Undo.OVERLAY_ADDITION, imp);
        }

        private void addImage(bool createImageRoi)
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            int[] wList = WindowManager.getIDList();
            if (wList == null || wList.Length < 2)
            {
                IJ.error("Add Image...", "The command requires at least two open images.");
                return;
            }
            string[] titles = new string[wList.Length];
            for (int i = 0; i < wList.Length; i++)
            {
                ImagePlus imp2 = WindowManager.getImage(wList[i]);
                titles[i] = imp2 != null ? imp2.getTitle() : "";
            }
            int x = 0, y = 0;
            Roi roi = imp.getRoi();
            if (roi != null && roi.isArea())
            {
                Rectangle r = roi.getBounds();
                x = r.X;
                y = r.Y;
            }
            int index = 0;
            if (wList.Length == 2)
            {
                ImagePlus i1 = WindowManager.getImage(wList[0]);
                ImagePlus i2 = WindowManager.getImage(wList[1]);
                if (i1 != null && i2 != null && i2.getWidth() < i1.getWidth() && i2.getHeight() < i1.getHeight())
                    index = 1;
            }
            else if (imp.getID() == wList[0])
                index = 1;

            string dlgTitle = createImageRoi ? "Create Image ROI" : "Add Image...";
            if (IJ.isMacro())
            {
                opacity = 100;
                zeroTransparent = false;
            }
            GenericDialog gd = new GenericDialog(dlgTitle);
            if (createImageRoi)
                gd.addChoice("Image:", titles, titles[index]);
            else
            {
                gd.addChoice("Image to add:", titles, titles[index]);
                gd.addNumericField("X location:", x, 0);
                gd.addNumericField("Y location:", y, 0);
            }
            gd.addNumericField("Opacity (0-100%):", opacity, 0);
            gd.addCheckbox("Zero transparent", zeroTransparent);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            index = gd.getNextChoiceIndex();
            if (!createImageRoi)
            {
                x = (int)gd.getNextNumber();
                y = (int)gd.getNextNumber();
            }
            opacity = (int)gd.getNextNumber();
            zeroTransparent = gd.getNextBoolean();
            ImagePlus overlayImg = WindowManager.getImage(wList[index]);
            if (wList.Length == 2)
            {
                ImagePlus i1 = WindowManager.getImage(wList[0]);
                ImagePlus i2 = WindowManager.getImage(wList[1]);
                if (i1 != null && i2 != null && i2.getWidth() < i1.getWidth() && i2.getHeight() < i1.getHeight())
                {
                    imp = i1;
                    overlayImg = i2;
                }
            }
            if (overlayImg == null || overlayImg == imp)
            {
                IJ.error("Add Image...", "Image to be added cannot be the same as\n\"" + imp.getTitle() + "\".");
                return;
            }
            if (overlayImg.getWidth() > imp.getWidth() && overlayImg.getHeight() > imp.getHeight())
            {
                IJ.error("Add Image...", "Image to be added cannnot be larger than\n\"" + imp.getTitle() + "\".");
                return;
            }
            if (createImageRoi && x == 0 && y == 0)
            {
                x = imp.getWidth() / 2 - overlayImg.getWidth() / 2;
                y = imp.getHeight() / 2 - overlayImg.getHeight() / 2;
            }
            ImageRoi imgRoi = new ImageRoi(x, y, overlayImg.getProcessor());
            imgRoi.setName(overlayImg.getShortTitle());
            if (opacity != 100)
                imgRoi.setOpacity(opacity / 100.0);
            imgRoi.setZeroTransparent(zeroTransparent);
            if (createImageRoi)
                imp.setRoi(imgRoi);
            else
            {
                setPosition(imp, imgRoi);
                Overlay overlayList = imp.getOverlay() ?? new Overlay();
                overlayList.add(imgRoi);
                imp.setOverlay(overlayList);
                Undo.setup(Undo.OVERLAY_ADDITION, imp);
            }
        }

        private static void setPosition(ImagePlus imp, Roi roi)
        {
            int stackSize = imp.getStackSize();
            if (roi.hasHyperStackPosition() && imp.isHyperStack())
                return;
            if (roi.getPosition() > 0 && stackSize > 1)
                return;
            bool setPos = defaultRoi.getPosition() != 0;
            if (setPos && stackSize > 1)
            {
                if (imp.isHyperStack() || imp.isComposite())
                {
                    int channel = imp.getChannel();
                    if (imp.getNSlices() > 1)
                        roi.setPosition(channel, imp.getSlice(), 0);
                    else if (imp.getNFrames() > 1)
                        roi.setPosition(channel, 0, imp.getFrame());
                }
                else
                    roi.setPosition(imp.getCurrentSlice());
            }
        }

        private void hide()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            imp.setHideOverlay(true);
            RoiManager rm = RoiManager.getInstance();
            if (rm != null)
                rm.runCommand("show none");
        }

        private void show()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            imp.setHideOverlay(false);
            if (imp.getOverlay() == null)
            {
                RoiManager rm = RoiManager.getInstance();
                if (rm != null && rm.getCount() > 1)
                {
                    if (!IJ.isMacro())
                        WindowManager.toFront(rm);
                    rm.runCommand("show all with labels");
                }
            }
        }

        private void remove()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null)
            {
                ImageCanvas ic = imp.getCanvas();
                if (ic != null)
                    ic.setShowAllList(null);
                Undo.setup(Undo.OVERLAY_ADDITION, imp);
                imp.setOverlay(null);
            }
        }

        private void toggle()
        {
            ImagePlus imp = IJ.getImage();
            if (imp != null)
                imp.setHideOverlay(!imp.getHideOverlay());
        }

        private void flatten()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            Roi roi = imp.getRoi();
            if (imp.getStackSize() > 1 && roi != null && (roi is PointRoi))
            {
                ImagePlus imp2 = imp.flatten();
                imp2.setTitle(WindowManager.getUniqueName(imp.getTitle()));
                imp2.Show();
                return;
            }
            Overlay overlay = imp.getOverlay();
            Overlay roiManagerOverlay = null;
            ImageCanvas ic = imp.getCanvas();
            if (ic != null)
                roiManagerOverlay = ic.getShowAllList();
            if (imp.getBitDepth() == 24 && overlay == null && imp.getRoi() == null && roiManagerOverlay == null && !imp.isComposite() && !IJ.isMacro())
            {
                IJ.error("Flatten", "Overlay or selection required to flatten RGB image");
                return;
            }
            int flags = IJ.setupDialog(imp, 0);
            if (flags == BasePlugInFilter.DONE)
                return;
            if (flags == BasePlugInFilter.DOES_STACKS && !(imp.isComposite() && overlay == null))
            {
                if (overlay == null && roiManagerOverlay == null && !imp.isComposite())
                {
                    IJ.error("Flatten", "Overlay or multi-channel image required");
                    return;
                }
                imp.flattenStack();
            }
            else
            {
                ImagePlus imp2 = imp.flatten();
                imp2.setTitle(WindowManager.getUniqueName(imp.getTitle()));
                imp2.Show();
            }
        }

        private void fromRoiManager()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            RoiManager rm = RoiManager.getInstance2();
            if (rm == null)
            {
                IJ.error("ROI Manager is not open");
                return;
            }
            Roi[] rois = rm.getRoisAsArray();
            if (rois.Length == 0)
            {
                IJ.error("ROI Manager is empty");
                return;
            }
            rm.moveRoisToOverlay(imp);
            imp.deleteRoi();
        }

        private void toRoiManager()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            Overlay overlay = imp.getOverlay();
            if (overlay == null)
            {
                IJ.error("Overlay required");
                return;
            }
            RoiManager rm = RoiManager.getInstance2();
            if (rm == null)
                rm = new RoiManager();
            if (overlay.size() >= 4 && overlay.get(3).getPosition() != 0)
                Prefs.showAllSliceOnly = true;
            rm.setOverlay(overlay);
            imp.setOverlay(null);
        }

        private void options()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            Roi roi = null;
            if (imp != null)
            {
                roi = imp.getRoi();
                if (roi != null)
                    roi = (Roi)roi.clone();
            }
            if (roi == null)
                roi = defaultRoi;
            if (roi == null)
            {
                int size = imp != null ? imp.getWidth() : 512;
                roi = new Roi(0, 0, size / 4, size / 4);
            }
            if (!roi.isDrawingTool())
            {
                if (roi.getStroke() == null)
                    roi.setStrokeWidth(defaultRoi.getStrokeWidth());
                if (roi.getStrokeColor().IsEmpty || (Roi.getDefaultStrokeWidth() > 1 && !defaultRoi.getStrokeColor().IsEmpty))
                    roi.setStrokeColor(defaultRoi.getStrokeColor());
                if (roi.getFillColor().IsEmpty)
                    roi.setFillColor(defaultRoi.getFillColor());
            }
            bool points = roi is PointRoi && ((PolygonRoi)roi).getNCoordinates() > 1;
            if (points)
                roi.setStrokeColor(Color.Red);
            roi.setPosition(defaultRoi.getPosition());
            RoiProperties rp = new RoiProperties("Overlay Options", imp, roi);
            if (!rp.showDialog())
                return;
            defaultRoi = roi;
        }

        private void list()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null)
                return;
            Overlay overlay = imp.getOverlay();
            if (overlay != null)
                listRois(overlay.toArray());
        }

        public static ResultsTable createRoiTable(Roi[] rois)
        {
            ResultsTable rt = new ResultsTable();
            rt.showRowNumbers(true);
            if (rois == null)
                return rt;
            int row = 0;
            for (int i = 0; i < rois.Length; i++)
            {
                if (rois[i] == null)
                    continue;
                Rectangle r = rois[i].getBounds();
                string color = Colors.colorToString(rois[i].getStrokeColor());
                string fill = Colors.colorToString(rois[i].getFillColor());
                double strokeWidth = rois[i].getStrokeWidth();
                int digits = strokeWidth == (int)strokeWidth ? 0 : 1;
                string sWidth = IJ.d2s(strokeWidth, digits);
                string group = "" + rois[i].getGroup();
                if (group == "0")
                    group = "none";
                int position = rois[i].getPosition();
                int c = rois[i].getCPosition();
                int z = rois[i].getZPosition();
                int t = rois[i].getTPosition();
                rt.setValue("Index", row, i);
                rt.setValue("Name", row, rois[i].getName() ?? "");
                rt.setValue("Type", row, rois[i].getTypeAsString());
                rt.setValue("Group", row, group);
                if (rois[i] is PointRoi)
                {
                    RectangleF bounds = rois[i].getFloatBounds();
                    rt.setValue("X", row, (int)Math.Round(bounds.X));
                    rt.setValue("Y", row, (int)Math.Round(bounds.Y));
                }
                else if (rois[i] is Arrow aw)
                {
                    FloatPolygon fp = aw.getFloatPoints();
                    rt.setValue("X", row, fp != null && fp.npoints >= 2 ? (int)Math.Round(fp.xpoints[1]) : r.X);
                    rt.setValue("Y", row, fp != null && fp.npoints >= 2 ? (int)Math.Round(fp.ypoints[1]) : r.Y);
                }
                else
                {
                    rt.setValue("X", row, r.X);
                    rt.setValue("Y", row, r.Y);
                }
                rt.setValue("Width", row, r.Width);
                rt.setValue("Height", row, r.Height);
                rt.setValue("Points", row, rois[i].size());
                rt.setValue("Color", row, color);
                rt.setValue("Fill", row, fill);
                rt.setValue("LWidth", row, sWidth);
                rt.setValue("Pos", row, position);
                rt.setValue("C", row, c);
                rt.setValue("Z", row, z);
                rt.setValue("T", row, t);
                row++;
            }
            return rt;
        }

        public static void listRois(Roi[] rois)
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            ResultsTable rt = createRoiTable(rois);
            string tblTitle = imp != null ? " of " + imp.getTitle() : "";
            rt.show("Overlay Elements" + tblTitle);
        }
    }
}
