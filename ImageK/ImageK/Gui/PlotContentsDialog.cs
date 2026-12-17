using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Text;
using ImageK.Util;

namespace ImageK.Gui
{
    /** This class implements the Plot Window's Data>"Add from Plot", "Add form Table", "Add Fit" and
     *  "More>Contents Style" dialogs
     */
    public class PlotContentsDialog : DialogListener
    {
        /** Types of dialog (ERROR suppresses the dialog after an invalid call of a constructor) */
        public const int ERROR = -1, STYLE = 0, ADD_FROM_PLOT = 1, ADD_FROM_TABLE = 2, ADD_FROM_ARRAYS = 3, ADD_FIT = 4;
        /** Dialog headings for each dialogType >= 0 */
        private static readonly string[] HEADINGS = new string[] { "Plot Contents Style", "Add From Plot", "Plot From Table", "Add Plot Data", "Add Fit" };
        private readonly Plot plot;                     // the plot we work on
        private int dialogType;                         // determines what to do: ADD_FROM_PLOT, etc.
        private double[] savedLimits;                   // previous plot range, for undo upon cancel
        internal GenericDialog gd;
        private int currentObjectIndex = -1;
        private ComboBox objectChoice;
        private ComboBox symbolChoice;
        private TextBox colorField, color2Field, labelField, widthField;
        private CheckBox visibleCheckbox;
        private readonly bool creatingPlot;             // for creating plots; dialogType determines source
        private ComboBox plotChoice;                    // for "Add from Plot"
        private Plot[] allPlots;
        private string[] allPlotNames;
        private static Plot previousPlot;
        private static int previousPlotObjectIndex;
        private int defaultPlotIndex;
        private int currentPlotNumObjects;
        private ComboBox tableChoice;                   // for "Add from Table"
        internal const int N_COLUMNS = 4;               // number of data columns that we can have; x, y, xE, yE
        private int nColumnsToUse = N_COLUMNS;          // user may restrict to 2, for not having error bars
        private readonly ComboBox[] columnChoice = new ComboBox[N_COLUMNS];
        private static readonly string[] COLUMN_NAMES = new string[] { "X:", "Y:", "X Error:", "Y Error:" };
        private static readonly bool[] COLUMN_ALLOW_NONE = new bool[] { true, false, true, true }; // y data cannot be null
        private ResultsTable[] allTables;
        private string[] allTableNames;
        private static string previousTableName;
        private static readonly int[] previousColumns = new int[] { 1, 1, 0, 0 }; // must be N_COLUMNS elements
        private static int defaultTableIndex;
        private readonly string[] arrayHeadings;        // for "Add from Arrays"
        private readonly List<float[]> arrayData;
        private ComboBox fitDataChoice;                 // for "Add Fit"
        private ComboBox fitFunctionChoice;
        private static string lastFitFunction = CurveFitter.fitList[0];
        private string curveFitterStatusString;
        private static string previousColor = "blue", previousColor2 = "#a0a0ff", previousSymbol = "Circle";
        private static double previousLineWidth = 1;
        private static readonly string[] PLOT_COLORS = new string[] { "blue", "red", "black", "#00c0ff", "#00e000", "gray", "#c08060", "magenta" };

        private int lastPlotChoiceIndex = -1;
        private int lastObjectChoiceIndex = -1;
        private int lastTableChoiceIndex = -1;
        private int lastFitDataIndex = -1;
        private int lastFitFunctionIndex = -1;

        /** Prepares a new PlotContentsDialog for an existing plot. Use showDialog thereafter.
         *  @param dialogType may be STYLE (contents style), ADD_FROM_PLOT (add object from other plot), ADD_FROM_TABLE, and ADD_FIT */
        public PlotContentsDialog(Plot plot, int dialogType)
        {
            this.plot = plot;
            this.dialogType = plot == null ? ERROR : dialogType;
            if (plot != null) currentPlotNumObjects = plot.getNumPlotObjects();
        }

        /** Prepares a new PlotContentsDialog for creating a new plot using data from a ResultsTable.
         *  Use showDialog thereafter. */
        public PlotContentsDialog(string title, ResultsTable rt)
        {
            creatingPlot = true;
            dialogType = ADD_FROM_TABLE;
            if (rt == null || !isValid(rt))
            {
                IJ.error("Cant Create Plot", "No (results) table or no data in " + title);
                dialogType = ERROR;
            }
            plot = new Plot("Plot of " + title, "x", "y");
            allTables = new ResultsTable[] { rt };
            allTableNames = new string[] { title };
        }

        /** Prepares a new PlotContentsDialog for creating a new plot using float[] arrays as data.
         *  Each 'data' array in the List must have a corresponding element in the 'headings' array.
         *  'defaultHeadings' may contain the headings of the items selected initially for x, y, x error and y error, respectively.
         *  'defaultHeadings' and each of its entries may be null, and the array may have any length. */
        public PlotContentsDialog(string title, string[] headings, string[] defaultHeadings, List<float[]> data)
        {
            creatingPlot = true;
            dialogType = ADD_FROM_ARRAYS;
            this.arrayHeadings = headings;
            this.arrayData = data;
            plot = new Plot(title, "x", "y");
            setDefaultColumns(defaultHeadings);
        }

        /** Prepares a new PlotContentsDialog for adding data from float[] arrays to a plot.
         *  Each 'data' array in the List must have a corresponding element in the 'headings' array.
         *  'defaultHeadings' may contain the headings of the items selected initially for x, y, x error and y error, respectively.
         *  'defaultHeadings' and each of its entries may be null, and the array may have any length. */
        public PlotContentsDialog(Plot plot, string[] headings, string[] defaultHeadings, List<float[]> data)
        {
            dialogType = ADD_FROM_ARRAYS;
            this.plot = plot;
            this.arrayHeadings = headings;
            this.arrayData = data;
            setDefaultColumns(defaultHeadings);
        }

        /** Avoids showing a selection for the error bars; must be called before showDialog. */
        public void noErrorBars()
        {
            nColumnsToUse = 2; // only x, y columns can be selected
        }

        /** Shows the dialog, with a given parent Frame (may be null) */
        public void showDialog(Form parent)
        {
            if (dialogType == ERROR || plot == null) return;
            if (!creatingPlot) savedLimits = plot.getLimits();
            plot.savePlotObjects();
            string[] designations = plot.getPlotObjectDesignations();
            if (dialogType == STYLE && designations.Length == 0)
            {
                IJ.error("Empty Plot");
                return;
            }
            else if (dialogType == ADD_FROM_PLOT)
            {
                prepareAddFromPlot();
                if (allPlots == null || allPlots.Length == 0) return;
            }
            else if (dialogType == ADD_FROM_TABLE && !creatingPlot)
            {
                prepareAddFromTable();
                if (allTables == null || allTables.Length == 0) return;
            }
            if ((dialogType == ADD_FROM_TABLE || dialogType == ADD_FROM_ARRAYS) && !creatingPlot)
                suggestColor();
            if (parent == null && plot.getImagePlus() != null)
                parent = plot.getImagePlus().getWindow();
            gd = parent == null
                ? new GenericDialog(HEADINGS[dialogType])
                : new GenericDialog(HEADINGS[dialogType], parent);
            IJ.wait(100);
            if (dialogType == STYLE)
            {
                gd.addChoice("Item:", designations, designations[0]);
                objectChoice = (ComboBox)gd.getChoices()[0];
                currentObjectIndex = objectChoice.SelectedIndex;
                lastObjectChoiceIndex = currentObjectIndex;
            }
            else if (dialogType == ADD_FROM_PLOT)
            {
                gd.addChoice("Select Plot:", allPlotNames, allPlotNames[defaultPlotIndex]);
                gd.addChoice("Item to Add:", new string[] { "" }, "");
                ArrayList choicesList = gd.getChoices();
                plotChoice = (ComboBox)choicesList[0];
                objectChoice = (ComboBox)choicesList[1];
                makeSourcePlotObjects();
                lastPlotChoiceIndex = plotChoice.SelectedIndex;
                lastObjectChoiceIndex = objectChoice.SelectedIndex;
            }
            else if (dialogType == ADD_FROM_TABLE)
            {
                gd.addChoice("Select Table:", allTableNames, allTableNames[defaultTableIndex]);
                tableChoice = (ComboBox)gd.getChoices()[0];
                if (creatingPlot) tableChoice.Enabled = false;
                lastTableChoiceIndex = tableChoice.SelectedIndex;
            }
            else if (dialogType == ADD_FIT)
            {
                string[] dataSources = plot.getDataObjectDesignations();
                if (dataSources.Length == 0)
                {
                    IJ.error("No Data For Fitting");
                    return;
                }
                gd.addChoice("Fit Data Set:", dataSources, dataSources[0]);
                gd.addChoice("Fit Function:", Array.Empty<string>(), "");
                ArrayList choicesList = gd.getChoices();
                fitDataChoice = (ComboBox)choicesList[0];
                fitFunctionChoice = (ComboBox)choicesList[1];
                if (dataSources.Length == 1)
                    fitDataChoice.Enabled = false;
                for (int i = 0; i < CurveFitter.fitList.Length; i++)
                    fitFunctionChoice.Items.Add(CurveFitter.fitList[CurveFitter.sortedTypes[i]]);
                fitFunctionChoice.SelectedItem = lastFitFunction;
                if (fitFunctionChoice.SelectedIndex < 0 && fitFunctionChoice.Items.Count > 0)
                    fitFunctionChoice.SelectedIndex = 0;
                lastFitDataIndex = fitDataChoice.SelectedIndex;
                lastFitFunctionIndex = fitFunctionChoice.SelectedIndex;
            }
            if (dialogType == ADD_FROM_TABLE || dialogType == ADD_FROM_ARRAYS)
            {
                for (int i = 0; i < nColumnsToUse; i++)
                {
                    gd.addChoice(COLUMN_NAMES[i], new string[] { "" }, "");
                    ArrayList choicesList = gd.getChoices();
                    columnChoice[i] = (ComboBox)choicesList[choicesList.Count - 1];
                }
                makeSourceColumns();
                if (!creatingPlot)
                    suggestNewYColumn();
            }
            gd.addStringField("Color:", previousColor, 10);
            gd.addStringField("Secondary (fill) color:", previousColor2, 10);
            gd.addNumericField("Line width: ", previousLineWidth, 1);
            gd.addChoice("Symbol:", Plot.SORTED_SHAPES, dialogType == ADD_FIT ? "line" : previousSymbol);
            gd.addStringField("Label:", "", 20);
            gd.setInsets(10, 60, 0);
            gd.addCheckbox("Visible", true);
            ArrayList choices = gd.getChoices();
            symbolChoice = (ComboBox)choices[choices.Count - 1];
            ArrayList stringFields = gd.getStringFields();
            colorField = (TextBox)stringFields[0];
            color2Field = (TextBox)stringFields[1];
            labelField = (TextBox)stringFields[2];
            widthField = (TextBox)gd.getNumericFields()[0];
            visibleCheckbox = (CheckBox)gd.getCheckboxes()[0];
            gd.addDialogListener(this);
            IJ.wait(100);
            if (dialogType == STYLE)
                setDialogStyleFields(objectChoice.SelectedIndex);
            else if (dialogType == ADD_FROM_PLOT)
                addObjectFromPlot();
            else if (dialogType == ADD_FROM_TABLE || dialogType == ADD_FROM_ARRAYS)
                addObjectFromTable();
            else if (dialogType == ADD_FIT)
                addFitCurve();
            plot.updateImage();
            if (creatingPlot)
            {
                Recorder.suspendRecording();
                plot.show();
                Recorder.resumeRecording();
            }

            gd.showDialog();

            if (gd.wasCanceled())
            {
                if (creatingPlot)
                {
                    ImagePlus imp = plot.getImagePlus();
                    if (imp != null) imp.close();
                }
                else
                {
                    plot.restorePlotObjects();
                    if (savedLimits != null)
                        plot.setLimits(savedLimits[0], savedLimits[1], savedLimits[2], savedLimits[3]);
                    plot.updateImage();
                    plot.killPlotObjectsSnapshot();
                }
                return;
            }
            plot.killPlotObjectsSnapshot();
            if (dialogType == ADD_FROM_TABLE || dialogType == ADD_FROM_ARRAYS || dialogType == ADD_FIT)
            {
                previousColor = colorField.Text;
                previousColor2 = color2Field.Text;
                previousSymbol = symbolChoice.SelectedItem?.ToString() ?? previousSymbol;
                previousLineWidth = Tools.parseDouble(widthField.Text);
            }
            if (dialogType == ADD_FIT)
            {
                lastFitFunction = fitFunctionChoice.SelectedItem?.ToString() ?? lastFitFunction;
                if (!string.IsNullOrEmpty(curveFitterStatusString))
                    IJ.log(curveFitterStatusString);
            }
            if (IJ.recording() && !Recorder.scriptMode())
            {
                if (dialogType == ADD_FROM_PLOT)
                {
                    Recorder.recordString("Plot.addFromPlot(\"" + plotChoice.SelectedItem + "\", " + objectChoice.SelectedIndex + ");\n");
                }
                else if (dialogType == ADD_FROM_TABLE)
                {
                    if (creatingPlot)
                        Recorder.recordString("Plot.create(\"" + plot.getTitle() + "\", \"" + plot.getLabel('x') + "\", \"" + plot.getLabel('y') + "\");\n");
                    string xSource = columnChoice[0].SelectedIndex == 0 ? "" :
                        "Table.getColumn(\"" + columnChoice[0].SelectedItem + "\", \"" + tableChoice.SelectedItem + "\"), ";
                    string ySource = "Table.getColumn(\"" + columnChoice[1].SelectedItem + "\", \"" + tableChoice.SelectedItem + "\")";
                    Recorder.recordString("Plot.add(\"" + symbolChoice.SelectedItem + "\", " + xSource + ySource + ");\n");
                    if (nColumnsToUse > 2 && columnChoice[2].SelectedIndex > 0)
                        Recorder.recordString("Plot.add(\"xerror\", Table.getColumn(\"" +
                                columnChoice[2].SelectedItem + "\", \"" + tableChoice.SelectedItem + "\"));\n");
                    if (nColumnsToUse > 3 && columnChoice[3].SelectedIndex > 0)
                        Recorder.recordString("Plot.add(\"error\", Table.getColumn(\"" +
                                columnChoice[3].SelectedItem + "\", \"" + tableChoice.SelectedItem + "\"));\n");
                }
                Recorder.recordString("Plot.setStyle(" + currentObjectIndex + ", \"" + getStyleString() + "\");\n");
            }
        }

        public bool dialogItemChanged(GenericDialog gd, EventArgs e)
        {
            if (e == null)
                return true; // gets called with e=null upon OK
            bool setStyle = false;
            if (dialogType == STYLE)
            {
                int objectIndex = objectChoice.SelectedIndex;
                if (objectIndex != lastObjectChoiceIndex)
                {
                    lastObjectChoiceIndex = objectIndex;
                    setDialogStyleFields(objectIndex);
                    currentObjectIndex = objectIndex;
                }
                else
                {
                    setStyle = true;
                }
            }
            else if (dialogType == ADD_FROM_PLOT)
            {
                if (plotChoice.SelectedIndex != lastPlotChoiceIndex)
                {
                    lastPlotChoiceIndex = plotChoice.SelectedIndex;
                    makeSourcePlotObjects();
                    lastObjectChoiceIndex = objectChoice.SelectedIndex;
                    addObjectFromPlot();
                }
                else if (objectChoice.SelectedIndex != lastObjectChoiceIndex)
                {
                    lastObjectChoiceIndex = objectChoice.SelectedIndex;
                    addObjectFromPlot();
                }
                else
                {
                    setStyle = true;
                }
            }
            else if (dialogType == ADD_FROM_TABLE || dialogType == ADD_FROM_ARRAYS)
            {
                if (dialogType == ADD_FROM_TABLE && tableChoice != null && tableChoice.SelectedIndex != lastTableChoiceIndex)
                {
                    lastTableChoiceIndex = tableChoice.SelectedIndex;
                    makeSourceColumns();
                    addObjectFromTable();
                }
                else
                {
                    bool columnChanged = false;
                    for (int c = 0; c < nColumnsToUse; c++)
                    {
                        if (columnChoice[c] != null && columnChoice[c].SelectedIndex != previousColumns[c])
                        {
                            columnChanged = true;
                            break;
                        }
                    }
                    if (columnChanged)
                        addObjectFromTable();
                    else
                        setStyle = true;
                }
            }
            else if (dialogType == ADD_FIT)
            {
                if (fitDataChoice.SelectedIndex != lastFitDataIndex || fitFunctionChoice.SelectedIndex != lastFitFunctionIndex)
                {
                    lastFitDataIndex = fitDataChoice.SelectedIndex;
                    lastFitFunctionIndex = fitFunctionChoice.SelectedIndex;
                    addFitCurve();
                }
                else
                {
                    setStyle = true;
                }
            }
            if (setStyle)
                setPlotObjectStyle();
            return true;
        }

        private void setPlotObjectStyle()
        {
            if (currentObjectIndex < 0) return;
            string style = getStyleString();
            plot.setPlotObjectStyle(currentObjectIndex, style);
            if (labelField != null && labelField.Enabled)
            {
                string label = labelField.Text;
                plot.setPlotObjectLabel(currentObjectIndex, label.Length > 0 ? label : null);
            }
        }

        /** Returns the style String for Plot.setPlotObjectStyle from the dialog fields */
        private string getStyleString()
        {
            string color = colorField?.Text ?? previousColor;
            string color2 = color2Field?.Text ?? previousColor2;
            double width = Tools.parseDouble(widthField?.Text ?? "1");
            string symbol = symbolChoice?.SelectedItem?.ToString() ?? previousSymbol;
            bool visible = visibleCheckbox == null || visibleCheckbox.Checked;
            return color.Trim() + "," + color2.Trim() + "," + (float)width + "," + symbol + (visible ? "" : "hidden");
        }

        /** Sets the style fields of the dialog according to the style of the PlotObject having the
         *  index given. Does nothing with index < 0 */
        private void setDialogStyleFields(int index)
        {
            if (index < 0 || gd == null) return;
            CheckBox visibleC = (CheckBox)gd.getCheckboxes()[0];
            string styleString = plot.getPlotObjectStyle(index) ?? "";
            string designation = (plot.getPlotObjectDesignations()[index] ?? "").ToLowerInvariant();
            bool isData = designation.StartsWith("data");
            bool isText = designation.StartsWith("text");
            bool isBox = designation.StartsWith("shapes") &&
                    (designation.Contains("boxes") || designation.Contains("rectangles"));
            bool isGrid = designation.StartsWith("shapes") && designation.Contains("redraw_grid");

            string[] items = styleString.Split(',');
            if (items.Length > 0) colorField.Text = items[0];
            if (items.Length > 1) color2Field.Text = items[1];
            if (items.Length > 2) widthField.Text = items[2];
            if (items.Length >= 4)
                symbolChoice.SelectedItem = items[3];
            labelField.Text = isData ? (plot.getPlotObjectLabel(index) ?? "") : "";
            visibleC.Checked = !styleString.Contains("hidden");

            colorField.Enabled = !isGrid;
            color2Field.Enabled = isData || isBox;
            widthField.Enabled = !isText && !isGrid;
            symbolChoice.Enabled = isData;
            labelField.Enabled = isData;
        }

        /** Prepare the lists 'allPlots', 'allPlotNames' for the "Add from Plot" dialog.
         *  Also sets 'defaultPlotIndex' */
        private void prepareAddFromPlot()
        {
            int[] windowIDlist = WindowManager.getIDList();
            List<ImagePlus> plotImps = new List<ImagePlus>();
            ImagePlus currentPlotImp = null;
            if (windowIDlist != null)
            {
                foreach (int windowID in windowIDlist)
                {
                    ImagePlus imp = WindowManager.getImage(windowID);
                    if (imp == null || imp.getWindow() == null) continue;
                    Plot thePlot = imp.getProperty(Plot.PROPERTY_KEY) as Plot;
                    if (thePlot != null)
                    {
                        if (thePlot == plot)
                            currentPlotImp = imp;
                        else
                            plotImps.Add(imp);
                    }
                }
            }
            if (currentPlotImp != null)
                plotImps.Add(currentPlotImp);
            if (plotImps.Count == 0)
            {
                allPlots = Array.Empty<Plot>();
                allPlotNames = Array.Empty<string>();
                return;
            }

            allPlots = new Plot[plotImps.Count];
            allPlotNames = new string[plotImps.Count];
            defaultPlotIndex = 0;
            for (int i = 0; i < allPlots.Length; i++)
            {
                ImagePlus imp = plotImps[i];
                allPlots[i] = imp.getProperty(Plot.PROPERTY_KEY) as Plot;
                if (allPlots[i] == previousPlot)
                    defaultPlotIndex = i;
                allPlotNames[i] = imp.getWindow().Text;
                if (imp == currentPlotImp)
                    allPlotNames[i] = "THIS PLOT: " + allPlotNames[i];
            }
        }

        /** Set up the Choice of Plot objects for the source plot after selecting that plot */
        private void makeSourcePlotObjects()
        {
            int plotIndex = plotChoice.SelectedIndex;
            string[] plotObjectNames = allPlots[plotIndex].getPlotObjectDesignations();
            objectChoice.Items.Clear();
            int nPlotObjects = allPlots[plotIndex] == plot ? currentPlotNumObjects : plotObjectNames.Length;
            for (int i = 0; i < nPlotObjects; i++)
                objectChoice.Items.Add(plotObjectNames[i]);
            if (objectChoice.Items.Count > 0)
                objectChoice.SelectedIndex = Math.Max(0, Math.Min(nPlotObjects - 1, previousPlotObjectIndex));
        }

        /** For "Add from Plot", adds item to the plot according to the current Choice settings
         *  and sets the Style fields for it. */
        private void addObjectFromPlot()
        {
            int plotIndex = plotChoice.SelectedIndex;
            int objectIndex = objectChoice.SelectedIndex;
            if (plotIndex < 0 || objectIndex < 0) return;
            plot.restorePlotObjects();
            if (savedLimits != null)
                plot.setLimits(savedLimits);
            currentObjectIndex = plot.addObjectFromPlot(allPlots[plotIndex], objectIndex);
            plot.fitRangeToLastPlotObject();
            setDialogStyleFields(currentObjectIndex);
            previousPlot = allPlots[plotIndex];
            previousPlotObjectIndex = objectIndex;
        }

        /** Prepare the lists 'allTables', "allTableNames' for the "Add from Table" dialog.
         *  Also sets 'defaultTableIndex' */
        private void prepareAddFromTable()
        {
            List<TextWindow> tableWindows = new List<TextWindow>();
            Form[] windows = WindowManager.getNonImageWindows();
            if (windows != null)
            {
                foreach (Form win in windows)
                {
                    if (win is TextWindow tw)
                    {
                        ResultsTable rt = tw.getResultsTable();
                        if (isValid(rt))
                            tableWindows.Add(tw);
                    }
                }
            }
            allTables = new ResultsTable[tableWindows.Count];
            allTableNames = new string[tableWindows.Count];
            defaultTableIndex = 0;
            for (int i = 0; i < allTables.Length; i++)
            {
                TextWindow tw = tableWindows[i];
                allTables[i] = tw.getResultsTable();
                allTableNames[i] = tw.Text;
                if (allTableNames[i] != null && allTableNames[i].Equals(previousTableName))
                    defaultTableIndex = i;
            }
        }

        /** Returns whether there is at least one table that can be used for "Add from Table" */
        public static bool tableWindowExists()
        {
            Form[] windows = WindowManager.getNonImageWindows();
            if (windows == null) return false;
            foreach (Form win in windows)
            {
                if (win is TextWindow tw)
                {
                    ResultsTable rt = tw.getResultsTable();
                    if (isValid(rt)) return true;
                }
            }
            return false;
        }

        /** Set up the Choices for the source columns for "Add from Table" and "Add from Arrays" */
        private void makeSourceColumns()
        {
            string[] columnHeadings;
            if (dialogType == ADD_FROM_TABLE)
            {
                int tableIndex = Math.Max(0, tableChoice.SelectedIndex);
                ResultsTable rt = allTables[tableIndex];
                string columnHeadingStr = rt.getColumnHeadings();
                if (!columnHeadingStr.StartsWith(" \t"))
                    columnHeadingStr = " \t" + columnHeadingStr;
                columnHeadings = columnHeadingStr.Split('\t');
                int nBadColumns = 0;
                for (int i = 1; i < columnHeadings.Length; i++)
                {
                    int index = rt.getColumnIndex(columnHeadings[i]);
                    if (!rt.columnExists(index))
                    {
                        columnHeadings[i] = null;
                        nBadColumns++;
                    }
                }
                if (nBadColumns > 0)
                {
                    string[] newHeadings = new string[columnHeadings.Length - nBadColumns];
                    int i = 0;
                    foreach (string heading in columnHeadings)
                        if (heading != null)
                            newHeadings[i++] = heading;
                    columnHeadings = newHeadings;
                }
            }
            else
            {
                // ADD_FROM_ARRAYS
                columnHeadings = new string[arrayHeadings.Length + 1];
                Array.Copy(arrayHeadings, 0, columnHeadings, 1, arrayHeadings.Length);
            }
            columnHeadings[0] = "---";
            for (int c = 0; c < nColumnsToUse; c++)
            {
                columnChoice[c].Items.Clear();
                for (int i = COLUMN_ALLOW_NONE[c] ? 0 : 1; i < columnHeadings.Length; i++)
                    columnChoice[c].Items.Add(columnHeadings[i]);
                if (columnChoice[c].Items.Count > 0 && previousColumns[c] >= 0)
                    columnChoice[c].SelectedIndex = Math.Min(columnChoice[c].Items.Count - 1, previousColumns[c]);
            }
        }

        /** For "Add from Table" and "Add from Arrays" adds item to the plot according to the current Choice settings
         *  and sets the Style fields for it. */
        private void addObjectFromTable()
        {
            float[][] data = getDataArrays();
            if (data[1] == null) return;
            string label = columnChoice[1].SelectedItem?.ToString();
            int shape = Plot.toShape(symbolChoice.SelectedItem?.ToString() ?? "Circle");
            float lineWidth = (float)Tools.parseDouble(widthField.Text);
            if (lineWidth > 0)
                plot.setLineWidth(lineWidth);
            plot.restorePlotObjects();
            if (savedLimits != null)
                plot.setLimits(savedLimits);
            plot.setColor(colorField.Text, color2Field.Text);
            plot.addPoints(data[0], data[1], data[3], shape, label);
            if (data[2] != null)
                plot.addHorizontalErrorBars(data[2]);
            if (creatingPlot)
            {
                plot.setXYLabels(data[0] == null ? "x" : columnChoice[0].SelectedItem?.ToString(), label);
                plot.setLimitsToFit(false);
            }
            else
            {
                plot.fitRangeToLastPlotObject();
            }
            currentObjectIndex = plot.getNumPlotObjects() - 1;
            setDialogStyleFields(currentObjectIndex);
            if (dialogType == ADD_FROM_TABLE)
                previousTableName = allTableNames[Math.Max(0, tableChoice.SelectedIndex)];
        }

        /** For "Add from Table" and "Add from Arrays", tries to set a 'y' data column that has not been plotted yet. */
        private void suggestNewYColumn()
        {
            int nYcolumns = columnChoice[1].Items.Count;
            if (nYcolumns <= 0) return;
            int currentIndex = Math.Max(0, columnChoice[1].SelectedIndex);
            for (int i = 0; i < nYcolumns; i++)
            {
                string ySel = columnChoice[1].SelectedItem?.ToString();
                string xSel = columnChoice[0].SelectedItem?.ToString();
                if (columnChoice[0].SelectedIndex == 0 || !Equals(ySel, xSel))
                {
                    float[][] data = getDataArrays();
                    data = new float[][] { data[0], data[1] };
                    if (plot.getPlotObjectIndex(data) < 0)
                        return;
                }
                columnChoice[1].SelectedIndex = (currentIndex + i + 1) % nYcolumns;
            }
        }

        /** For "Add from Table" and "Add from Arrays", retrieves the data arrays according to the columnChoices */
        private float[][] getDataArrays()
        {
            float[][] data = new float[N_COLUMNS][];
            if (dialogType == ADD_FROM_TABLE)
            {
                ResultsTable rt = allTables[Math.Max(0, tableChoice.SelectedIndex)];
                for (int c = 0; c < N_COLUMNS; c++)
                {
                    if (columnChoice[c] == null) continue;
                    string heading = columnChoice[c].SelectedItem?.ToString();
                    int index = heading != null ? rt.getColumnIndex(heading) : -1;
                    if (index >= 0)
                        data[c] = rt.getColumn(index);
                    previousColumns[c] = columnChoice[c].SelectedIndex;
                }
            }
            else
            {
                for (int c = 0; c < nColumnsToUse; c++)
                {
                    string heading = columnChoice[c].SelectedItem?.ToString();
                    int index = heading != null ? getIndex(arrayHeadings, heading) : -1;
                    if (index >= 0 && arrayData != null && index < arrayData.Count)
                        data[c] = arrayData[index];
                    previousColumns[c] = columnChoice[c].SelectedIndex;
                }
            }
            return data;
        }

        /** Does the curve fit and adds the fit curve to the plot */
        private void addFitCurve()
        {
            plot.restorePlotObjects();
            if (savedLimits != null)
                plot.setLimits(savedLimits);
            int dataIndex = Math.Max(0, fitDataChoice.SelectedIndex);
            float[][] data = plot.getDataObjectArrays(dataIndex);
            string fitName = fitFunctionChoice.SelectedItem?.ToString() ?? CurveFitter.fitList[0];
            int fitType = getIndex(CurveFitter.fitList, fitName);
            if (fitType < 0) fitType = 0;
            CurveFitter cf = new CurveFitter(Tools.toDouble(data[0]), Tools.toDouble(data[1]));
            cf.doFit(fitType);
            string statusString = "Fit: " + Minimizer.STATUS_STRING[cf.getStatus()];
            if (cf.getStatus() == Minimizer.SUCCESS)
                statusString += ", sum residuals ^2 = " + (float)cf.getSumResidualsSqr();
            IJ.ShowStatus(statusString);
            curveFitterStatusString = "Fit for " + plot.getTitle() + ": " + fitDataChoice.SelectedItem + cf.getResultString();

            double[] plotMinMax = plot.getLimits();
            double[] dataMinMax = Tools.getMinMax(data[0]);
            double min = Math.Min(plotMinMax[0], dataMinMax[0]);
            double max = Math.Max(plotMinMax[1], dataMinMax[1]);
            double plotSpan = Math.Abs(plotMinMax[1] - plotMinMax[0]);
            double dataSpan = Math.Abs(dataMinMax[1] - dataMinMax[0]);
            double rangeFactor = dataSpan > 0 && plotSpan > 0 ? Math.Max(plotSpan / dataSpan, dataSpan / plotSpan) : 1.0;
            if (rangeFactor > 20) rangeFactor = 20;
            int nPoints = Math.Max(2, (int)(1000 * rangeFactor));
            float[] xFit = new float[nPoints];
            float[] yFit = new float[nPoints];
            for (int i = 0; i < nPoints; i++)
            {
                xFit[i] = (float)(min + i * ((max - min) / (nPoints - 1)));
                yFit[i] = (float)cf.f(xFit[i]);
            }
            plot.addPoints(xFit, yFit, Plot.LINE);
            currentObjectIndex = plot.getNumPlotObjects() - 1;
            labelField.Text = "Fit: " + fitName;
            setPlotObjectStyle();
        }

        /** Returns whether the table is non-null and has at least one non-trivial data column */
        private static bool isValid(ResultsTable rt)
        {
            if (rt == null) return false;
            string columnHeadingStr = rt.getColumnHeadings();
            if (columnHeadingStr.StartsWith(" \t"))
                return columnHeadingStr.Length >= 3;
            else
                return columnHeadingStr.Length >= 1;
        }

        /** For "Add from Arrays", sets default columns from the colums titles */
        private void setDefaultColumns(string[] defaultHeadings)
        {
            if (defaultHeadings == null || arrayHeadings == null) return;
            for (int i = 0; i < Math.Min(defaultHeadings.Length, nColumnsToUse); i++)
            {
                if (string.IsNullOrEmpty(defaultHeadings[i]))
                    previousColumns[i] = 0;
                else
                    previousColumns[i] = Math.Max(0,
                        getIndex(arrayHeadings, defaultHeadings[i]) + (COLUMN_ALLOW_NONE[i] ? 1 : 0));
            }
        }

        /** Finds the index of a searchTerm in the String array; returns -1 if not found */
        private static int getIndex(string[] strArray, string searchTerm)
        {
            if (strArray == null) return -1;
            for (int i = 0; i < strArray.Length; i++)
                if (Equals(strArray[i], searchTerm)) return i;
            return -1;
        }

        /** Sets the 'previousColor', 'previousColor2' with a suggestion for new colors */
        private void suggestColor()
        {
            bool[] colorUsed = new bool[PLOT_COLORS.Length];
            string[] designations = plot.getPlotObjectDesignations();
            for (int i = 0; i < designations.Length; i++)
            {
                if (!designations[i].ToLowerInvariant().StartsWith("data")) continue;
                string styleString = plot.getPlotObjectStyle(i);
                for (int j = 0; j < PLOT_COLORS.Length; j++)
                    if (styleString != null && styleString.StartsWith(PLOT_COLORS[j]))
                        colorUsed[j] = true;
            }
            string newColor = previousColor;
            for (int j = 0; j < PLOT_COLORS.Length; j++)
            {
                if (!colorUsed[j])
                {
                    newColor = PLOT_COLORS[j];
                    break;
                }
            }
            if (previousColor2 != null && previousColor2.Equals(previousColor))
                previousColor2 = newColor;
            else if (!Colors.decode(previousColor2, Color.Empty).IsEmpty)
            {
                Color newC = Colors.decode(newColor, Color.Black);
                Color newC2 = Color.FromArgb(makeBrighter(newC.R), makeBrighter(newC.G), makeBrighter(newC.B));
                previousColor2 = Colors.colorToString(newC2);
            }
            previousColor = newColor;
        }

        /** Creates an 8-bit color value closer to 255 */
        private static int makeBrighter(int v)
        {
            return v > 190 ? 255 : 255 - (int)(0.4 * (255 - v));
        }
    }
}
