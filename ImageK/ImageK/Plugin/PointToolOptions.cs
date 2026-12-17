using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Point Tool command. */
    public class PointToolOptions : PlugIn, DialogListener
    {
        private static GenericDialog gd = null;
        private bool multipointTool;
        private bool isMacro;

        public const string help = "<html>"
            + "<h1>Point Tool</h1>"
            + "<font size=+1>"
            + "<ul>"
            + "<li> Click on a point and drag to move it.<br>"
            + "<li> Alt-click, or control-click, on a point to delete it.<br>"
            + "<li> To delete multiple points, create an area selection while holding down the alt key.<br>"
            + "<li> Press 'alt+y' (<i>Edit&gt;Selection&gt;Properties</i> plus alt key) to display the counts in a results table.<br>"
            + "<li> Press 'm' (<i>Analyze&gt;Measure</i>) to list the counter and stack position associated with each point.<br>"
            + "</ul><br></font>";

        public void run(string arg)
        {
            if (gd != null && !gd.IsDisposed && gd.Visible && !IJ.isMacro())
            {
                gd.BringToFront();
                update();
            }
            else
            {
                showDialog();
            }
        }

        private void showDialog()
        {
            string options = IJ.isMacro() ? Macro.GetOptions() : null;
            isMacro = options != null;
            bool legacyMacro = false;
            if (isMacro)
            {
                options = options.Replace("selection=", "color=");
                options = options.Replace("marker=", "size=");
                options = options.Replace("type=Crosshair", "type=Cross");
                Macro.setOptions(options);
                legacyMacro = options.Contains("auto-") || options.Contains("add");
            }
            multipointTool = ToolBar.getMultiPointMode() && !legacyMacro;
            if (isMacro && !legacyMacro)
                multipointTool = true;
            Color sc = Roi.getColor();
            string sname = Colors.getColorName(sc, "Yellow");
            string type = PointRoi.types[PointRoi.getDefaultType()];
            string size = PointRoi.sizes[PointRoi.getDefaultSize()];
            gd = GUI.newNonBlockingDialog("Point Tool");
            gd.setInsets(5, 0, 2);
            gd.addChoice("Type:", PointRoi.types, type);
            gd.addChoice("Color:", Colors.getColors(), sname);
            gd.addChoice("Size:", PointRoi.sizes, size);
            if (!multipointTool)
            {
                gd.addCheckbox("Auto-measure", Prefs.pointAutoMeasure);
                gd.addCheckbox("Auto-next slice", Prefs.pointAutoNextSlice);
                gd.addCheckbox("Add_to overlay", Prefs.pointAddToOverlay);
                gd.addCheckbox("Add to ROI Manager", Prefs.pointAddToManager);
            }
            gd.setInsets(5, 20, 0);
            gd.addCheckbox("Label points", !Prefs.noPointLabels);
            gd.addCheckbox("Show on all slices", Prefs.showAllPoints);
            if (multipointTool)
            {
                gd.setInsets(15, 0, 5);
                string[] choices = PointRoi.getCounterChoices();
                gd.addChoice("Counter:", choices, choices[getCounter()]);
                gd.setInsets(2, 75, 0);
                gd.addMessage(getCount(getCounter()) + "    ");
            }
            gd.addHelp(help);
            gd.addDialogListener(this);
            gd.showDialog();
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            bool redraw = false;
            int typeIndex = gd.getNextChoiceIndex();
            if (typeIndex != PointRoi.getDefaultType())
            {
                PointRoi.setDefaultType(typeIndex);
                redraw = true;
            }
            string selectionColor = gd.getNextChoice();
            Color sc = Colors.getColor(selectionColor, Color.Yellow);
            if (sc != Roi.getColor())
            {
                Roi.setColor(sc);
                redraw = true;
                ToolBar tb = ToolBar.getInstance();
                if (tb != null) tb.Invalidate();
            }
            int sizeIndex = gd.getNextChoiceIndex();
            if (sizeIndex != PointRoi.getDefaultSize())
            {
                PointRoi.setDefaultSize(sizeIndex);
                redraw = true;
            }
            if (!multipointTool)
            {
                Prefs.pointAutoMeasure = gd.getNextBoolean();
                Prefs.pointAutoNextSlice = gd.getNextBoolean();
                Prefs.pointAddToOverlay = gd.getNextBoolean();
                Prefs.pointAddToManager = gd.getNextBoolean();
                if (Prefs.pointAddToOverlay)
                    Prefs.pointAddToManager = false;
                if (Prefs.pointAutoNextSlice && !Prefs.pointAddToManager)
                    Prefs.pointAutoMeasure = true;
            }
            bool updateLabels = false;
            bool noPointLabels = !gd.getNextBoolean();
            if (noPointLabels != Prefs.noPointLabels)
            {
                redraw = true;
                updateLabels = true;
            }
            Prefs.noPointLabels = noPointLabels;
            bool showAllPoints = gd.getNextBoolean();
            if (showAllPoints != Prefs.showAllPoints)
                redraw = true;
            Prefs.showAllPoints = showAllPoints;
            if (multipointTool)
            {
                int counter = gd.getNextChoiceIndex();
                if (counter == 0 || counter != getCounter())
                {
                    setCounter(counter);
                    redraw = true;
                }
            }
            if (isMacro)
            {
                PointRoi roi = getPointRoi();
                if (roi != null)
                {
                    roi.setPointType(typeIndex);
                    roi.setStrokeColor(sc);
                    roi.setSize(sizeIndex);
                    redraw = true;
                }
            }
            if (redraw)
            {
                ImagePlus imp = null;
                bool impHasPointRoi = false;
                PointRoi roi = getPointRoi();
                if (roi != null)
                {
                    roi.setShowLabels(!Prefs.noPointLabels);
                    imp = roi.getImage();
                    impHasPointRoi = true;
                }
                if (updateLabels)
                {
                    imp = WindowManager.getCurrentImage();
                    Overlay overlay = imp != null ? imp.getOverlay() : null;
                    if (overlay != null)
                    {
                        for (int i = 0; i < overlay.size(); i++)
                        {
                            Roi r = overlay.get(i);
                            if (r is PointRoi pr)
                            {
                                pr.setShowLabels(!Prefs.noPointLabels);
                                impHasPointRoi = true;
                            }
                        }
                    }
                }
                if (imp != null && impHasPointRoi)
                    imp.draw();
            }
            return true;
        }

        private static int getCounter()
        {
            PointRoi roi = getPointRoi();
            return roi != null ? roi.getCounter() : 0;
        }

        private static void setCounter(int counter)
        {
            PointRoi roi = getPointRoi();
            if (roi != null)
                roi.setCounter(counter);
            PointRoi.setDefaultCounter(counter);
        }

        private static PointRoi getPointRoi()
        {
            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
                return null;
            Roi roi = imp.getRoi();
            return roi as PointRoi;
        }

        private static int getCount(int counter)
        {
            PointRoi roi = getPointRoi();
            return roi != null ? roi.getCount(counter) : 0;
        }

        public static void update()
        {
            if (gd != null && !gd.IsDisposed && gd.Visible)
            {
                ArrayList choices = gd.getChoices();
                if (choices == null || choices.Count < 4)
                    return;
                if (choices[3] is ComboBox counterChoice)
                {
                    int counter = getCounter();
                    int count = getCount(counter);
                    if (counter >= 0 && counter < counterChoice.Items.Count)
                        counterChoice.SelectedIndex = counter;
                    if (gd.getMessage() is Label lbl)
                        lbl.Text = "" + count;
                }
            }
        }
    }
}
