using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Process;
using ImageK.Text;
using ImageK.Util;

namespace ImageK.Gui
{
    /** Displays a dialog that allows the user to specify ROI properties such as color and line width. */
    public class RoiProperties
    {
        private ImagePlus imp;
        private readonly Roi roi;
        private readonly Overlay overlay;
        private readonly string title;
        private readonly bool showName = true;
        private readonly bool showListCoordinates;
        private readonly bool addToOverlay;
        private readonly bool overlayOptions;
        private bool setPositions;
        private bool listCoordinates;
        private bool listProperties;
        private bool showPointCounts;
        private static readonly string[] justNames = { "Left", "Center", "Right" };
        private readonly int nProperties;
        private TextBox groupField, colorField;
        private Control groupName;

        public RoiProperties(string title, ImagePlus imp, Roi roi)
        {
            if (roi == null)
                throw new ArgumentException("ROI is null");
            this.title = title;
            this.imp = imp;
            this.roi = roi;
            showName = title.StartsWith("Prop");
            showListCoordinates = showName && title.EndsWith(" ");
            nProperties = showListCoordinates ? roi.getPropertyCount() : 0;
            addToOverlay = title.Equals("Add to Overlay");
            overlayOptions = title.Equals("Overlay Options");
            if (overlayOptions)
            {
                this.imp = WindowManager.getCurrentImage();
                overlay = this.imp != null ? this.imp.getOverlay() : null;
                setPositions = roi.getPosition() != 0;
            }
        }

        public RoiProperties(string title, Roi roi)
            : this(title, WindowManager.getCurrentImage(), roi)
        {
        }

        /** Displays the dialog box and returns 'false' if the user cancels it. */
        public bool showDialog()
        {
            string name = roi.getName();
            bool isRange = name != null && name.StartsWith("range:");
            string nameLabel = isRange ? "Range:" : "Name:";
            if (isRange) name = name.Substring(7);
            if (name == null) name = "";
            if (!isRange && (roi is ImageRoi) && !overlayOptions)
                return showImageDialog(name);

            Color strokeColor = roi.getStrokeColor();
            Color fillColor = roi.getFillColor();
            double strokeWidth = roi.getStrokeWidth();
            double strokeWidth2 = strokeWidth;
            bool isText = roi is TextRoi;
            bool isLine = roi.isLine();
            bool isPoint = roi is PointRoi;
            int justification = TextRoi.LEFT;
            double angle = 0.0;
            bool antialias = true;
            if (isText)
            {
                TextRoi troi = (TextRoi)roi;
                Font font = troi.getCurrentFont();
                if (font != null)
                    strokeWidth = font.Size;
                angle = troi.getAngle();
                justification = troi.getJustification();
                antialias = troi.getAntialiased();
            }
            string position = "" + roi.getPosition();
            if (roi.hasHyperStackPosition())
                position = roi.getCPosition() + "," + roi.getZPosition() + "," + roi.getTPosition();
            if (position == "0")
                position = "none";
            string group = "" + roi.getGroup();
            if (group == "0")
                group = "none";
            string linec = Colors.colorToString(strokeColor);
            string origLinec = linec;
            string fillc = Colors.colorToString(fillColor);
            if (IJ.isMacro())
            {
                fillc = "none";
                setPositions = false;
            }
            int digits = (int)strokeWidth == strokeWidth ? 0 : 1;
            GenericDialog gd = new GenericDialog(title);
            if (showName)
            {
                gd.addStringField(nameLabel, name, 20);
                string label = "Position:";
                if (position.Contains(",") || (imp != null && imp.isHyperStack()))
                    label = "Position (c,z,t):";
                gd.addStringField(label, position, 20);
                gd.addStringField("Group:", group);
                gd.addToSameRow();
                string initGroupName = Roi.getGroupName(roi.getGroup());
                gd.addMessage(initGroupName != null ? " " + initGroupName : "");
            }
            if (isText)
            {
                gd.addStringField("Stroke color:", linec);
                gd.addNumericField("Font size:", strokeWidth, digits, 4, "points");
                digits = (int)angle == angle ? 0 : 1;
                gd.addNumericField("Angle:", angle, digits, 4, "degrees");
                gd.setInsets(0, 0, 0);
                int justIdx = Math.Max(0, Math.Min(justNames.Length - 1, justification));
                gd.addChoice("Justification:", justNames, justNames[justIdx]);
            }
            else
            {
                if (isPoint)
                    gd.addStringField("Stroke (point) color:", linec);
                else
                {
                    gd.addStringField("Stroke color:", linec);
                    gd.addNumericField("Width:", strokeWidth, digits);
                }
            }
            groupName = gd.getMessage() as Control;
            if (showName && !IJ.isMacro())
            {
                ArrayList v = gd.getStringFields();
                if (v != null && v.Count >= 2)
                {
                    groupField = v[v.Count - 2] as TextBox;
                    colorField = v[v.Count - 1] as TextBox;
                    if (groupField != null)
                        groupField.TextChanged += onGroupTextChanged;
                }
            }

            if (!isLine)
            {
                if (isPoint)
                {
                    PointRoi proi = (PointRoi)roi;
                    int index = Math.Max(0, Math.Min(PointRoi.types.Length - 1, proi.getPointType()));
                    gd.addChoice("Point type:", PointRoi.types, PointRoi.types[index]);
                    index = Math.Max(0, Math.Min(PointRoi.sizes.Length - 1, proi.getSize()));
                    gd.addChoice("Size:", PointRoi.sizes, PointRoi.sizes[index]);
                }
                else
                {
                    gd.addMessage("");
                    gd.addStringField("Fill color:", fillc);
                }
            }
            bool askShowOnAllSlices = addToOverlay && imp != null && imp.getNSlices() > 1;
            if (askShowOnAllSlices)
                gd.addCheckbox("Show on all Slices", roi.getPosition() == 0 && !roi.hasHyperStackPosition());
            if (addToOverlay)
                gd.addCheckbox("New overlay", false);
            if (overlayOptions)
            {
                gd.addCheckbox("Set stack positions", setPositions);
                if (overlay != null)
                {
                    int size = overlay.size();
                    gd.setInsets(15, 20, 0);
                    if (imp != null && imp.getHideOverlay())
                        gd.addMessage("Current overlay is hidden", null, Color.DarkGray);
                    else
                        gd.addMessage("Current overlay has " + size + " element" + (size > 1 ? "s" : ""), null, Color.DarkGray);
                    gd.setInsets(0, 30, 0);
                    gd.addCheckbox("Apply", false);
                    gd.setInsets(0, 30, 0);
                    gd.addCheckbox("Show labels", overlay.getDrawLabels());
                    gd.setInsets(0, 30, 0);
                    gd.addCheckbox("Hide", imp != null && imp.getHideOverlay());
                }
                else
                    gd.addMessage("No overlay", null, Color.DarkGray);
            }
            if (isText)
                gd.addCheckbox("Antialiased text", antialias);
            if (showListCoordinates)
            {
                if ((roi is PointRoi) && ToolBar.getMultiPointMode())
                    showPointCounts = true;
                if (showPointCounts)
                    gd.addCheckbox("Show point counts (shortcut: alt+y)", listCoordinates);
                else
                    gd.addCheckbox("List coordinates (" + roi.size() + ")", listCoordinates);
                if (nProperties > 0)
                    gd.addCheckbox("List properties (" + nProperties + ")", listProperties);
                else
                {
                    gd.setInsets(5, 20, 0);
                    gd.addMessage("No properties");
                }
            }
            if (isText && !isRange)
            {
                string text = ((TextRoi)roi).getText() ?? "";
                int nLines = Tools.split(text, "\n").Length + 1;
                gd.addTextAreas(text, null, Math.Min(nLines + 1, 5), 30);
            }
            gd.showDialog();
            if (gd.wasCanceled())
                return false;

            string position2 = "";
            string group2 = "";
            if (showName)
            {
                name = gd.getNextString() ?? "";
                if (!isRange)
                    roi.setName(name.Length > 0 ? name : null);
                position2 = gd.getNextString() ?? "";
                group2 = gd.getNextString() ?? "";
            }
            linec = gd.getNextString();
            if (!isPoint)
                strokeWidth2 = gd.getNextNumber();
            if (isText)
            {
                angle = gd.getNextNumber();
                justification = gd.getNextChoiceIndex();
            }
            if (!isLine)
            {
                if (isPoint)
                {
                    int index = gd.getNextChoiceIndex();
                    ((PointRoi)roi).setPointType(index);
                    index = gd.getNextChoiceIndex();
                    ((PointRoi)roi).setSize(index);
                }
                else
                    fillc = gd.getNextString();
            }
            if (askShowOnAllSlices)
            {
                bool overlayOnAllSlices = gd.getNextBoolean();
                if (overlayOnAllSlices)
                    roi.setPosition(0);
                else if (roi.getPosition() == 0)
                    roi.setPosition(imp);
            }
            bool applyToOverlay = false;
            bool newOverlay = addToOverlay && gd.getNextBoolean();
            if (overlayOptions)
            {
                setPositions = gd.getNextBoolean();
                if (overlay != null)
                {
                    applyToOverlay = gd.getNextBoolean();
                    bool labels = gd.getNextBoolean();
                    bool hideOverlay = gd.getNextBoolean();
                    if (hideOverlay && imp != null)
                    {
                        if (!imp.getHideOverlay())
                            imp.setHideOverlay(true);
                    }
                    else
                    {
                        overlay.drawLabels(labels);
                        Analyzer.drawLabels(labels);
                        overlay.drawBackgrounds(true);
                        if (imp != null && imp.getHideOverlay())
                            imp.setHideOverlay(false);
                        if (!applyToOverlay && imp != null)
                            imp.draw();
                    }
                }
                roi.setPosition(setPositions ? 1 : 0);
            }
            if (isText)
                antialias = gd.getNextBoolean();
            if (showListCoordinates)
            {
                listCoordinates = gd.getNextBoolean();
                if (nProperties > 0)
                    listProperties = gd.getNextBoolean();
            }
            strokeColor = Colors.decode(linec, Color.Empty);
            fillColor = Colors.decode(fillc, Color.Empty);
            if (isText)
            {
                TextRoi troi = (TextRoi)roi;
                Font font = troi.getCurrentFont();
                if (strokeWidth2 != strokeWidth && strokeWidth2 > 0 && font != null)
                {
                    font = new Font(font.Name, (float)strokeWidth2, font.Style);
                    troi.setCurrentFont(font);
                }
                troi.setAngle(angle);
                if (justification != troi.getJustification())
                    troi.setJustification(justification);
                troi.setAntialiased(antialias);
                if (!isRange)
                {
                    string nextText = gd.getTextArea1()?.Text;
                    if (nextText != null)
                        troi.setText(nextText);
                }
            }
            else if (strokeWidth2 != strokeWidth)
                roi.setStrokeWidth((float)strokeWidth2);

            roi.setFillColor(fillColor);
            if (showName)
            {
                setPosition(roi, position, position2);
                setGroup(roi, group, group2);
            }
            if (group == group2 || !string.Equals(linec, origLinec, StringComparison.OrdinalIgnoreCase))
                roi.setStrokeColor(strokeColor);
            if (newOverlay)
                roi.setName("new-overlay");
            if (applyToOverlay)
            {
                if (imp == null || overlay == null)
                    return true;
                Undo.setup(Undo.OVERLAY_ADDITION, imp);
                Roi[] rois = overlay.toArray();
                for (int i = 0; i < rois.Length; i++)
                {
                    if (!strokeColor.IsEmpty)
                        rois[i].setStrokeColor(strokeColor);
                    if (strokeWidth2 != strokeWidth)
                        rois[i].setStrokeWidth((float)strokeWidth2);
                    rois[i].setFillColor(fillColor);
                    if (setPositions)
                    {
                        if (rois[i].getPosition() == 0 && !rois[i].hasHyperStackPosition())
                            rois[i].setPosition(imp);
                    }
                    else
                        rois[i].setPosition(0);
                }
                imp.draw();
                imp.getProcessor();
            }
            if (listCoordinates)
            {
                if (showPointCounts && (roi is PointRoi proi))
                    proi.displayCounts();
                else
                    showCoordinatesTable(roi);
            }
            if (listProperties && nProperties > 0)
                showPropertiesWindow(roi);
            return true;
        }

        private static void setPosition(Roi roi, string pos1, string pos2)
        {
            if (pos1 == pos2)
                return;
            if (pos2 == "none" || pos2 == "0")
            {
                roi.setPosition(0);
                return;
            }
            string[] positions = Tools.split(pos2, " ,");
            if (positions.Length == 1)
            {
                double stackPos = Tools.parseDouble(positions[0]);
                if (!double.IsNaN(stackPos))
                    roi.setPosition((int)stackPos);
                return;
            }
            if (positions.Length == 3)
            {
                int[] pos = new int[3];
                for (int i = 0; i < 3; i++)
                {
                    double dpos = Tools.parseDouble(positions[i]);
                    if (double.IsNaN(dpos))
                        return;
                    pos[i] = (int)dpos;
                }
                roi.setPosition(pos[0], pos[1], pos[2]);
            }
        }

        private static void setGroup(Roi roi, string group1, string group2)
        {
            if (group1 == group2)
                return;
            if (group2 == "none" || group2 == "0")
            {
                roi.setGroup(0);
                return;
            }
            double group = Tools.parseDouble(group2);
            if (!double.IsNaN(group))
                roi.setGroup((int)group);
        }

        public bool showImageDialog(string name)
        {
            ImageRoi iRoi = (ImageRoi)roi;
            bool zeroTransparent = iRoi.getZeroTransparent();
            GenericDialog gd = new GenericDialog("Image ROI Properties");
            gd.addStringField("Name:", name, 15);
            gd.addNumericField("Opacity (0-100%):", iRoi.getOpacity() * 100.0, 0);
            gd.addCheckbox("Transparent background", zeroTransparent);
            if (addToOverlay)
                gd.addCheckbox("New Overlay", false);
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            name = gd.getNextString() ?? "";
            roi.setName(name.Length > 0 ? name : null);
            double opacity = gd.getNextNumber() / 100.0;
            iRoi.setOpacity(opacity);
            bool zeroTransparent2 = gd.getNextBoolean();
            if (zeroTransparent != zeroTransparent2)
                iRoi.setZeroTransparent(zeroTransparent2);
            bool newOverlay = addToOverlay && gd.getNextBoolean();
            if (newOverlay)
                roi.setName("new-overlay");
            return true;
        }

        private static void showCoordinatesTable(Roi roi)
        {
            if (roi == null)
                return;
            bool allIntegers = true;
            FloatPolygon fp = roi.getFloatPolygon();
            if (fp == null)
                return;
            ImagePlus imp = roi.getImage();
            string tblTitle = "Coordinates";
            if (imp != null)
            {
                Calibration cal = imp.getCalibration();
                int height = imp.getHeight();
                for (int i = 0; i < fp.npoints; i++)
                {
                    fp.xpoints[i] = (float)cal.getX(fp.xpoints[i]);
                    fp.ypoints[i] = (float)cal.getY(fp.ypoints[i], height);
                }
                if (cal.pixelWidth != 1.0 || cal.pixelHeight != 1.0)
                    allIntegers = false;
                tblTitle = imp.getTitle();
            }
            if (allIntegers)
            {
                for (int i = 0; i < fp.npoints; i++)
                {
                    if ((int)fp.xpoints[i] != fp.xpoints[i] || (int)fp.ypoints[i] != fp.ypoints[i])
                    {
                        allIntegers = false;
                        break;
                    }
                }
            }
            ResultsTable rt = new ResultsTable();
            rt.setPrecision(allIntegers ? 0 : Analyzer.getPrecision());
            for (int i = 0; i < fp.npoints; i++)
            {
                rt.incrementCounter();
                rt.addValue("X", fp.xpoints[i]);
                rt.addValue("Y", fp.ypoints[i]);
            }
            rt.show("XY_" + tblTitle);
        }

        private static void showPropertiesWindow(Roi roi)
        {
            string props = roi.getProperties();
            if (props == null)
                return;
            props = props.Replace(": ", "\t");
            new TextWindow("Properties", "Key\tValue", props, 300, 300);
        }

        private void onGroupTextChanged(object sender, EventArgs e)
        {
            if (groupName == null || !(sender is TextBox tf))
                return;
            double group = Tools.parseDouble(tf.Text, double.NaN);
            if (!double.IsNaN(group) && group >= 0 && group <= 255)
            {
                roi.setGroup((int)group);
                string gname = Roi.getGroupName((int)group) ?? "unnamed";
                if ((int)group == 0)
                    gname = "";
                groupName.Text = " " + gname;
                if (colorField != null)
                    colorField.Text = Colors.colorToString(roi.getStrokeColor());
            }
            else
                groupName.Text = "";
        }
    }
}
