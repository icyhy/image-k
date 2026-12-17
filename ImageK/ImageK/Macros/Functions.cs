using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Text;
using ImageK.Util;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Macros
{
    /// <summary>
    /// This class implements the built-in macro functions.
    /// </summary>
    public partial class Functions
    {
        public Interpreter interp;
        public Program pgm;
        public bool updateNeeded;
        public bool autoUpdate = true;
        public ImageProcessor? defaultIP;
        public ImagePlus? defaultImp;
        public int imageType;
        public bool fontSet;
        public Color globalColor = Color.Black;
        public double globalValue = double.NaN;
        public int globalLineWidth = 1;
        public Plot? plot;
        public static int plotID;
        public int justification = ImageProcessor.LEFT_JUSTIFY;
        public Font? font;
        public GenericDialog? gd;
        public StreamWriter? writer;
        public bool altKeyDown, shiftKeyDown;
        public bool antialiasedText;
        public StringBuilder? buffer;
        public RoiManager? roiManager;
        public CurveFitter? fitter;
        public bool resultsPending;
        public Overlay? offscreenOverlay;
        public Overlay? overlayClipboard;
        public static Roi? roiClipboard;
        public ResultsTable? currentTable;
        public ResultsTable? unUpdatedTable;
        public bool expandableArrays = true;
        public bool waitForCompletion = true;

        private int curX, curY;
        private static readonly Random rng = new Random();
        private static readonly Dictionary<string, string> listMap = new(StringComparer.Ordinal);
        private static int defaultPlotWidth = 450, defaultPlotHeight = 200;

        public Functions(Interpreter interp, Program pgm)
        {
            this.interp = interp;
            this.pgm = pgm;
        }

        public void doFunction(int type)
        {
            switch (type)
            {
                case RUN: doRun(); break;
                case SELECT: selectWindow(); break;
                case WAIT: IJ.wait((int)getArg()); break;
                case BEEP: interp.getParens(); IJ.beep(); break;
                case RESET_MIN_MAX: interp.getParens(); getImage().resetDisplayRange(); resetImage(); break;
                case RESET_THRESHOLD: interp.getParens(); IJ.resetThreshold(); resetImage(); break;
                case PRINT: case WRITE: print(); break;
                case DO_WAND: doWand(); break;
                case SET_MIN_MAX: setMinAndMax(); break;
                case SET_THRESHOLD: setThreshold(); break;
                case SET_TOOL: setTool(); break;
                case SET_FOREGROUND: setForegroundColor(); break;
                case SET_BACKGROUND: setBackgroundColor(); break;
                case SET_COLOR: setColor(); break;
                case MAKE_LINE: makeLine(); break;
                case MAKE_ARROW: makeArrow(); break;
                case MAKE_OVAL: makeOval(); break;
                case MAKE_RECTANGLE: makeRectangle(); break;
                case MAKE_ROTATED_RECT: makeRotatedRectangle(); break;
                case DUMP: interp.getParens(); interp.dump(); break;
                case LINE_TO: lineTo(); break;
                case MOVE_TO: moveTo(); break;
                case DRAW_LINE: drawLine(); break;
                case REQUIRES: requires(); break;
                case AUTO_UPDATE: autoUpdate = getBooleanArg(); break;
                case UPDATE_DISPLAY: interp.getParens(); updateNeeded = true; updateDisplay(); break;
                case DRAW_STRING: drawString(); break;
                case SET_PASTE_MODE: IJ.setPasteMode(getStringArg()); break;
                case DO_COMMAND: IJ.doCommand(getStringArg()); break;
                case SHOW_STATUS: IJ.ShowStatus(getStringArg()); interp.statusUpdated = true; break;
                case SHOW_PROGRESS: showProgress(); break;
                case SHOW_MESSAGE: showMessage(false); break;
                case SHOW_MESSAGE_WITH_CANCEL: showMessage(true); break;
                case SET_PIXEL: case PUT_PIXEL: setPixel(); break;
                case SNAPSHOT: case RESET: case FILL: doIPMethod(type); break;
                case SET_LINE_WIDTH: setLineWidth((int)getArg()); break;
                case CHANGE_VALUES: changeValues(); break;
                case SELECT_IMAGE: selectImage(); break;
                case EXIT: exit(); break;
                case SET_LOCATION: setLocation(); break;
                case GET_CURSOR_LOC: getCursorLoc(); break;
                case GET_LINE: getLine(); break;
                case GET_VOXEL_SIZE: getVoxelSize(); break;
                case GET_HISTOGRAM: getHistogram(); break;
                case GET_BOUNDING_RECT: case GET_BOUNDS: getBounds(true); break;
                case GET_LUT: getLut(); break;
                case SET_LUT: setLut(); break;
                case GET_COORDINATES: getCoordinates(); break;
                case MAKE_SELECTION: makeSelection(); break;
                case SET_RESULT: setResult(); break;
                case UPDATE_RESULTS: interp.getParens(); Analyzer.getResultsTable()?.show("Results"); resultsPending = false; break;
                case SET_BATCH_MODE: setBatchMode(); break;
                case SET_JUSTIFICATION: setJustification(); break;
                case SET_Z_COORDINATE: _ = getArg(); break;
                case GET_THRESHOLD: getThreshold(); break;
                case GET_PIXEL_SIZE: getPixelSize(); break;
                case SETUP_UNDO: interp.getParens(); Undo.setup(Undo.MACRO, getImage()); break;
                case SAVE_SETTINGS: interp.getParens(); break;
                case RESTORE_SETTINGS: interp.getParens(); break;
                case SET_KEY_DOWN: setKeyDown(); break;
                case OPEN: open(); break;
                case SET_FONT: setFont(); break;
                case GET_MIN_AND_MAX: getMinAndMax(); break;
                case CLOSE: close(); break;
                case SET_SLICE: setSlice(); break;
                case NEW_IMAGE: newImage(); break;
                case SAVE: IJ.save(getStringArg()); break;
                case SAVE_AS: saveAs(); break;
                case SET_AUTO_THRESHOLD: setAutoThreshold(); break;
                case RENAME: getImage().setTitle(getStringArg()); break;
                case GET_STATISTICS: getStatistics(true); break;
                case GET_RAW_STATISTICS: getStatistics(false); break;
                case FLOOD_FILL: floodFill(); break;
                case RESTORE_PREVIOUS_TOOL: interp.getParens(); break;
                case SET_VOXEL_SIZE: setVoxelSize(); break;
                case GET_LOCATION_AND_SIZE: getLocationAndSize(); break;
                case GET_DATE_AND_TIME: getDateAndTime(); break;
                case SET_METADATA: setMetadata(); break;
                case CALCULATOR: imageCalculator(); break;
                case SET_RGB_WEIGHTS: setRGBWeights(); break;
                case MAKE_POLYGON: makePolygon(); break;
                case SET_SELECTION_NAME: setSelectionName(); break;
                case DRAW_RECT: case FILL_RECT: case DRAW_OVAL: case FILL_OVAL: drawOrFill(type); break;
                case SET_OPTION: setOption(); break;
                case SHOW_TEXT: showText(); break;
                case SET_SELECTION_LOC: setSelectionLocation(); break;
                case GET_DIMENSIONS: getDimensions(); break;
                case WAIT_FOR_USER: waitForUser(); break;
                case MAKE_POINT: makePoint(); break;
                case MAKE_TEXT: makeText(); break;
                case MAKE_ELLIPSE: makeEllipse(); break;
                case GET_DISPLAYED_AREA: getDisplayedArea(); break;
                case TO_SCALED: toScaled(); break;
                case TO_UNSCALED: toUnscaled(); break;
                case INVERT: interp.getParens(); IJ.run("Invert"); break;
                default:
                    interp.error("Unrecognized macro function: " + type);
                    break;
            }
        }

        public double getFunctionValue(int type)
        {
            double value = 0.0;
            switch (type)
            {
                case GET_PIXEL: value = getPixel(); break;
                case ABS: value = Math.Abs(getArg()); break;
                case COS: value = Math.Cos(getArg()); break;
                case EXP: value = Math.Exp(getArg()); break;
                case FLOOR: value = Math.Floor(getArg()); break;
                case LOG: value = Math.Log(getArg()); break;
                case ROUND: value = Math.Round(getArg(), MidpointRounding.AwayFromZero); break;
                case SIN: value = Math.Sin(getArg()); break;
                case SQRT: value = Math.Sqrt(getArg()); break;
                case TAN: value = Math.Tan(getArg()); break;
                case ATAN: value = Math.Atan(getArg()); break;
                case ASIN: value = Math.Asin(getArg()); break;
                case ACOS: value = Math.Acos(getArg()); break;
                case MATH: value = doMath(); break;
                case MAX_OF: case MIN_OF: case POW: case ATAN2: value = math2(type); break;
                case GET_TIME: interp.getParens(); value = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); break;
                case GET_WIDTH: interp.getParens(); value = getImage().getWidth(); break;
                case GET_HEIGHT: interp.getParens(); value = getImage().getHeight(); break;
                case RANDOM: value = random(); break;
                case GET_COUNT: case NRESULTS: value = getResultsCount(); break;
                case GET_RESULT: value = getResult(); break;
                case GET_NUMBER: value = getNumberDialog(); break;
                case NIMAGES: interp.getParens(); value = getImageCount(); break;
                case NSLICES: interp.getParens(); value = getImage().getStackSize(); break;
                case LENGTH_OF: value = lengthOf(); break;
                case GET_ID: interp.getParens(); value = getImage().getID(); break;
                case BIT_DEPTH: interp.getParens(); value = getImage().getBitDepth(); break;
                case SELECTION_TYPE: value = getSelectionType(); break;
                case IS_OPEN: value = isOpen() ? 1.0 : 0.0; break;
                case IS_ACTIVE: value = isActive() ? 1.0 : 0.0; break;
                case INDEX_OF: value = indexOf(null); break;
                case LAST_INDEX_OF: value = getFirstString().LastIndexOf(getLastString(), StringComparison.Ordinal); break;
                case CHAR_CODE_AT: value = charCodeAt(); break;
                case GET_BOOLEAN: value = getBooleanDialog(); break;
                case STARTS_WITH: case ENDS_WITH: value = startsWithEndsWith(type); break;
                case IS_NAN: value = double.IsNaN(getArg()) ? 1.0 : 0.0; break;
                case GET_ZOOM: interp.getParens(); value = getImage().getCanvas()?.getMagnification() ?? 1.0; break;
                case PARSE_INT: value = parseInt(); break;
                case PARSE_FLOAT: value = Tools.parseDouble(getStringArg(), double.NaN); break;
                case IS_KEY_DOWN: value = isKeyDown(); break;
                case GET_SLICE_NUMBER: interp.getParens(); value = getImage().getCurrentSlice(); break;
                case SCREEN_WIDTH: interp.getParens(); value = System.Windows.Forms.Screen.PrimaryScreen?.Bounds.Width ?? 1920; break;
                case SCREEN_HEIGHT: interp.getParens(); value = System.Windows.Forms.Screen.PrimaryScreen?.Bounds.Height ?? 1080; break;
                case CALIBRATE: value = getImage().getCalibration().getCValue(getArg()); break;
                case ROI_MANAGER: value = roiManagerCall(); break;
                case TOOL_ID: interp.getParens(); value = ToolBar.getToolId(); break;
                case IS: value = isCommand(); break;
                case GET_VALUE: value = getValue(); break;
                case STACK: value = doStack(); break;
                case MATCHES: value = matches(null); break;
                case GET_STRING_WIDTH: _ = getStringArg(); value = 0.0; break;
                case FIT: value = doFit(); break;
                case OVERLAY: value = doOverlay(); break;
                case SELECTION_CONTAINS: value = selectionContains(); break;
                case PLOT: value = doPlot(); break;
                default:
                    interp.error("Numeric function expected");
                    break;
            }
            return value;
        }

        public string getStringFunction(int type)
        {
            return type switch
            {
                D2S => d2s(),
                TO_HEX => toBase(16),
                TO_BINARY => toBase(2),
                GET_TITLE => getTitleHelper(),
                GET_STRING => getStringDialog(),
                SUBSTRING => substring(null),
                FROM_CHAR_CODE => fromCharCode(),
                GET_INFO => getInfo(),
                GET_IMAGE_INFO => getImageInfoCall(),
                GET_DIRECTORY or GET_DIR => getDirectory(),
                GET_ARGUMENT => getArgumentCall(),
                TO_LOWER_CASE => getStringArg().ToLowerInvariant(),
                TO_UPPER_CASE => getStringArg().ToUpperInvariant(),
                RUN_MACRO => runMacro(false),
                EVAL => runMacro(true),
                TO_STRING => doToString(),
                REPLACE => replace(null),
                DIALOG => doDialog(),
                GET_METADATA => getMetadata(),
                FILE => doFile(),
                SELECTION_NAME => selectionName(),
                GET_VERSION => getVersionCall(),
                GET_RESULT_LABEL => getResultLabel(),
                CALL => callExtensionOrStatic(),
                STRING => doString(),
                EXT => doExt(),
                EXEC => execCommand(),
                LIST => doList(),
                DEBUG => debugCommand(),
                IJ_CALL => doIJ(),
                GET_RESULT_STRING => getResultString(),
                TRIM => getStringArg().Trim(),
                _ => throwErrorString()
            };

            string getTitleHelper() { interp.getParens(); return getImage().getTitle() ?? ""; }
            string getImageInfoCall() { interp.getParens(); return getImageInfo(); }
            string getArgumentCall() { interp.getParens(); return interp.argument ?? ""; }
            string getVersionCall() { interp.getParens(); return IJ.getVersion(); }
            string throwErrorString() { interp.error("String function expected"); return ""; }
        }

        public Variable[] getArrayFunction(int type)
        {
            return type switch
            {
                GET_PROFILE => getProfile(),
                NEW_ARRAY => newArray(),
                SPLIT => split(),
                GET_FILE_LIST => getFileList(),
                GET_FONT_LIST => getFontList(),
                NEW_MENU => newMenu(),
                GET_LIST => getList(),
                ARRAY_FUNC => doArray(),
                _ => throwErrorArray()
            };

            Variable[] throwErrorArray() { interp.error("Array function expected"); return Array.Empty<Variable>(); }
        }

        public Variable getVariableFunction(int type)
        {
            Variable? var = type switch
            {
                TABLE => doTable(),
                ROI => doRoi(),
                ROI_MANAGER2 => doRoiManager(),
                PROPERTY => doProperty(),
                IMAGE => doImage(),
                COLOR => doColor(),
                _ => throwErrorVar()
            };
            return var ?? new Variable(double.NaN);

            Variable? throwErrorVar() { interp.error("Variable function expected"); return null; }
        }

        // --- Argument readers ---
        public string getString() => interp.getString();
        public double getArg() { interp.getLeftParen(); double a = interp.getExpression(); interp.getRightParen(); return a; }
        public double getFirstArg() { interp.getLeftParen(); return interp.getExpression(); }
        public double getNextArg() { interp.getComma(); return interp.getExpression(); }
        public double getLastArg() { interp.getComma(); double a = interp.getExpression(); interp.getRightParen(); return a; }
        public string getStringArg() { interp.getLeftParen(); string a = getString(); interp.getRightParen(); return a; }
        public string getFirstString() { interp.getLeftParen(); return getString(); }
        public string getNextString() { interp.getComma(); return getString(); }
        public string getLastString() { interp.getComma(); string a = getString(); interp.getRightParen(); return a; }

        public bool getBooleanArg()
        {
            interp.getLeftParen();
            double arg = interp.getBooleanExpression();
            interp.checkBoolean(arg);
            interp.getRightParen();
            return arg != 0.0;
        }

        public Variable getVariableArg() { interp.getLeftParen(); Variable v = getVariable(); interp.getRightParen(); return v; }
        public Variable getFirstVariable() { interp.getLeftParen(); return getVariable(); }
        public Variable getNextVariable() { interp.getComma(); return getVariable(); }
        public Variable getLastVariable() { interp.getComma(); Variable v = getVariable(); interp.getRightParen(); return v; }

        public Variable getVariable()
        {
            interp.getToken();
            if (interp.token != WORD)
                interp.error("Variable expected");
            Variable? v = interp.lookupLocalVariable(interp.tokenAddress);
            v ??= interp.push(interp.tokenAddress, 0.0, null, interp);
            Variable[]? array = v.getArray();
            if (array != null)
            {
                int index = interp.getIndex();
                checkIndex(index, 0, v.getArraySize() - 1);
                v = array[index];
            }
            return v;
        }

        public Variable getFirstArrayVariable() { interp.getLeftParen(); return getArrayVariable(); }
        public Variable getNextArrayVariable() { interp.getComma(); return getArrayVariable(); }
        public Variable getLastArrayVariable() { interp.getComma(); Variable v = getArrayVariable(); interp.getRightParen(); return v; }

        public Variable getArrayVariable()
        {
            interp.getToken();
            if (interp.token != WORD)
                interp.error("Variable expected");
            Variable? v = interp.lookupLocalVariable(interp.tokenAddress);
            v ??= interp.push(interp.tokenAddress, 0.0, null, interp);
            return v;
        }

        public Variable[] getArray()
        {
            interp.getToken();
            if (interp.token == ARRAY_FUNCTION)
                return getArrayFunction(pgm.table[interp.tokenAddress].type);
            if (interp.token == WORD)
            {
                Variable? v = interp.lookupVariable();
                Variable[]? arr = v?.getArray();
                if (arr != null)
                {
                    int sz = v!.getArraySize();
                    if (sz < arr.Length)
                    {
                        Variable[] trimmed = new Variable[sz];
                        Array.Copy(arr, trimmed, sz);
                        return trimmed;
                    }
                    return arr;
                }
            }
            else if (interp.token == VARIABLE_FUNCTION)
            {
                Variable v = getVariableFunction(pgm.table[interp.tokenAddress].type);
                Variable[]? arr = v.getArray();
                if (arr != null) return arr;
            }
            interp.error("Array expected");
            return Array.Empty<Variable>();
        }

        public double[] getNumericArray()
        {
            Variable[] a1 = getArray();
            double[] a2 = new double[a1.Length];
            for (int i = 0; i < a1.Length; i++)
                a2[i] = a1[i].getValue();
            return a2;
        }

        public double[] getFirstArray() { interp.getLeftParen(); return getNumericArray(); }
        public double[] getNextArray() { interp.getComma(); return getNumericArray(); }
        public double[] getLastArray() { interp.getComma(); double[] a = getNumericArray(); interp.getRightParen(); return a; }

        public void checkIndex(int index, int lower, int upper)
        {
            if (index < lower || index > upper)
                interp.error("Index (" + index + ") is outside the " + lower + "-" + upper + " range");
        }

        // --- Core image/processor helpers ---
        public ImagePlus getImage()
        {
            ImagePlus? imp = WindowManager.getCurrentImage();
            if (imp == null)
            {
                interp.error("There are no images open");
                return new ImagePlus();
            }
            if (imp != defaultImp)
                defaultIP = null;
            defaultImp = imp;
            return imp;
        }

        public ImageProcessor getProcessor()
        {
            ImagePlus imp = getImage();
            if (defaultIP == null || defaultImp != imp)
                defaultIP = imp.getProcessor();
            return defaultIP;
        }

        public void resetImage()
        {
            defaultImp = null;
            defaultIP = null;
        }

        public void updateDisplay()
        {
            if (!updateNeeded) return;
            updateNeeded = false;
            ImagePlus? imp = WindowManager.getCurrentImage();
            if (imp != null && (!Interpreter.isBatchMode() || interp.batchMacro))
                imp.updateAndDraw();
        }

        public void closeWriter()
        {
            writer?.Dispose();
            writer = null;
        }

        public void abortDialog()
        {
            gd = null;
        }

        // --- Statement implementations ---
        private void doRun()
        {
            string arg1 = getFirstString();
            interp.getToken();
            if (interp.token == ',')
            {
                string arg2 = getString();
                interp.getRightParen();
                IJ.run(arg1, arg2);
            }
            else if (interp.token == ')')
            {
                IJ.run(arg1);
            }
            else
            {
                interp.error("',' or ')' expected");
            }
            resetImage();
        }

        private void selectWindow()
        {
            string title = getStringArg();
            if (title == "Results" || title == "Log")
                return;
            ImagePlus? imp = WindowManager.getImage(title);
            if (imp == null && Interpreter.isBatchMode())
            {
                int[] ids = Interpreter.getBatchModeImageIDs();
                foreach (int id in ids)
                {
                    ImagePlus? b = Interpreter.getBatchModeImage(id);
                    if (b != null && b.getTitle() == title)
                    {
                        imp = b;
                        break;
                    }
                }
            }
            if (imp == null)
            {
                interp.error("No window with the title \"" + title + "\" found");
                return;
            }
            if (Interpreter.isBatchMode())
            {
                Interpreter.activateImage(imp);
                WindowManager.setTempCurrentImage(imp);
            }
            else if (imp.getWindow() != null)
            {
                WindowManager.setCurrentWindow(imp.getWindow());
            }
            else
            {
                WindowManager.setTempCurrentImage(imp);
            }
            resetImage();
        }

        private void selectImage()
        {
            interp.getLeftParen();
            ImagePlus? imp = null;
            if (interp.isString(interp.pc + 1) || (interp.nextToken() == STRING_CONSTANT))
            {
                string title = getString();
                imp = WindowManager.getImage(title);
            }
            else
            {
                int id = (int)interp.getExpression();
                imp = id < 0 ? WindowManager.getImage(id) : null;
                if (imp == null && id > 0)
                {
                    int[] ids = WindowManager.getIDList();
                    if (ids != null && id <= ids.Length)
                        imp = WindowManager.getImage(ids[id - 1]);
                }
                if (imp == null && Interpreter.isBatchMode())
                    imp = Interpreter.getBatchModeImage(id);
            }
            interp.getRightParen();
            if (imp == null)
            {
                interp.error("Image not found");
                return;
            }
            if (Interpreter.isBatchMode())
                Interpreter.activateImage(imp);
            WindowManager.setTempCurrentImage(imp);
            resetImage();
        }

        private void print()
        {
            interp.inPrint = true;
            string s = getFirstString();
            if (interp.nextToken() == ',')
            {
                if (s == "~0~")
                {
                    if (writer == null)
                        interp.error("File not open");
                    string s2 = getLastString();
                    if (writer != null)
                    {
                        if (s2.EndsWith("\n", StringComparison.Ordinal))
                            writer.Write(s2);
                        else
                            writer.WriteLine(s2);
                        writer.Flush();
                    }
                    interp.inPrint = false;
                    return;
                }
                var sb = new StringBuilder(s);
                do
                {
                    sb.Append(' ').Append(getNextString());
                } while (interp.nextToken() == ',');
                s = sb.ToString();
            }
            interp.getRightParen();
            interp.log(s);
            interp.inPrint = false;
        }

        private void showProgress()
        {
            double v1 = getFirstArg();
            if (interp.nextToken() == ',')
            {
                double v2 = getLastArg();
                IJ.showProgress((int)v1, (int)v2);
            }
            else
            {
                interp.getRightParen();
                IJ.showProgress(v1);
            }
            interp.showingProgress = true;
        }

        private void showMessage(bool cancelButton)
        {
            string s1 = getFirstString();
            if (interp.nextToken() == ',')
            {
                string s2 = getLastString();
                if (cancelButton)
                {
                    if (IJ.GetInstance() != null && !IJ.showMessageWithCancel(s1, s2))
                        interp.abortMacro();
                }
                else if (IJ.GetInstance() != null)
                {
                    IJ.showMessage(s1, s2);
                }
                else
                {
                    IJ.log(s1 + ": " + s2);
                }
            }
            else
            {
                interp.getRightParen();
                if (cancelButton)
                {
                    if (IJ.GetInstance() != null && !IJ.showMessageWithCancel("Macro", s1))
                        interp.abortMacro();
                }
                else if (IJ.GetInstance() != null)
                {
                    IJ.showMessage(s1);
                }
                else
                {
                    IJ.log(s1);
                }
            }
        }

        private void showText()
        {
            string title = getFirstString();
            string text = interp.nextToken() == ',' ? getLastString() : title;
            if (text == title) interp.getRightParen();
            if (IJ.GetInstance() != null)
                new TextWindow(title, text, 450, 350);
            else
                IJ.log(text);
        }

        private void waitForUser()
        {
            string msg = "Click OK to continue";
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.nextToken() != ')')
                {
                    msg = getString();
                    if (interp.nextToken() == ',')
                        msg += "\n" + getString();
                }
                interp.getRightParen();
            }
            if (IJ.GetInstance() != null)
                _ = new WaitForUserDialog(msg).ShowDialog();
        }

        private void requires()
        {
            string ver = getStringArg();
            if (string.Compare(IJ.getVersion(), ver, StringComparison.Ordinal) < 0)
                interp.error("This macro requires ImageJ " + ver + " or later.");
        }

        private void exit()
        {
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.nextToken() != ')')
                    interp.errorMessage = getString();
                interp.getRightParen();
            }
            interp.done = true;
            if (!string.IsNullOrEmpty(interp.errorMessage))
                interp.abort(interp.errorMessage);
        }

        private void setBatchMode()
        {
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT)
                {
                    string mode = getString().ToLowerInvariant();
                    interp.getRightParen();
                    if (mode == "hide")
                    {
                        Interpreter.setBatchMode(true);
                    }
                    else if (mode == "show")
                    {
                        Interpreter.setTempShowMode(true);
                        getImage().Show();
                        Interpreter.setTempShowMode(false);
                    }
                    else if (mode == "exit and display")
                    {
                        Interpreter.setBatchMode(false);
                    }
                }
                else
                {
                    double arg = interp.getBooleanExpression();
                    interp.checkBoolean(arg);
                    interp.getRightParen();
                    Interpreter.setBatchMode(arg != 0.0);
                }
            }
        }

        private void newImage()
        {
            string title = getFirstString();
            string type = getNextString();
            int width = (int)getNextArg();
            int height = (int)getNextArg();
            int depth = (int)getLastArg();
            if (width < 1 || height < 1 || depth < 1)
            {
                interp.error("Dimensions must be >= 1");
                return;
            }
            ImagePlus imp = IJ.createImage(title, type, width, height, depth);
            if (Interpreter.isBatchMode())
            {
                Interpreter.addBatchModeImage(imp);
                WindowManager.setTempCurrentImage(imp);
            }
            else if (IJ.GetInstance() != null)
            {
                imp.Show();
            }
            else
            {
                WindowManager.setTempCurrentImage(imp);
            }
            resetImage();
        }

        private void open()
        {
            string path = "";
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.nextToken() != ')')
                    path = getString();
                interp.getRightParen();
            }
            if (string.IsNullOrEmpty(path)) return;
            ImagePlus? imp = IJ.openImage(path);
            if (imp != null)
            {
                if (Interpreter.isBatchMode())
                {
                    Interpreter.addBatchModeImage(imp);
                    WindowManager.setTempCurrentImage(imp);
                }
                else if (IJ.GetInstance() != null)
                {
                    imp.Show();
                }
                else
                {
                    WindowManager.setTempCurrentImage(imp);
                }
                resetImage();
            }
        }

        private void saveAs()
        {
            string format = getFirstString();
            string path = interp.nextToken() == ',' ? getLastString() : "";
            if (path == "") interp.getRightParen();
            IJ.saveAs(getImage(), format, path);
        }

        private void close()
        {
            string? target = null;
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.nextToken() != ')')
                    target = getString();
                interp.getRightParen();
            }
            if (target == "*")
            {
                WindowManager.closeAllWindows();
                Interpreter.setBatchMode(Interpreter.batchMode);
                WindowManager.setTempCurrentImage(null);
                resetImage();
                return;
            }
            ImagePlus? imp = target != null ? WindowManager.getImage(target) : WindowManager.getCurrentImage();
            if (imp != null)
            {
                if (Interpreter.isBatchMode())
                    Interpreter.removeBatchModeImage(imp);
                imp.close();
                if (WindowManager.getCurrentImage() == imp)
                    WindowManager.setTempCurrentImage(null);
            }
            resetImage();
        }

        private void imageCalculator()
        {
            string op = getFirstString();
            string img1 = getNextString();
            string img2 = getLastString();
            ImagePlus? imp1 = WindowManager.getImage(img1);
            ImagePlus? imp2 = WindowManager.getImage(img2);
            if (imp1 == null || imp2 == null)
            {
                interp.error("Image not found in imageCalculator");
                return;
            }
            ImagePlus? result = new ImageCalculator().run(op, imp1, imp2);
            if (result != null)
            {
                if (Interpreter.isBatchMode())
                    Interpreter.addBatchModeImage(result);
                WindowManager.setTempCurrentImage(result);
            }
            resetImage();
        }

        private int getImageCount()
        {
            return WindowManager.getImageCount() + Interpreter.getBatchModeImageCount();
        }

        private bool isOpen()
        {
            string title = getStringArg();
            if (WindowManager.getImage(title) != null || WindowManager.getFrame(title) != null)
                return true;
            foreach (int id in Interpreter.getBatchModeImageIDs())
            {
                if (Interpreter.getBatchModeImage(id)?.getTitle() == title)
                    return true;
            }
            return false;
        }

        private bool isActive()
        {
            int id = (int)getArg();
            ImagePlus? imp = WindowManager.getCurrentImage();
            return imp != null && imp.getID() == id;
        }

        private void setSlice()
        {
            int n = (int)getArg();
            ImagePlus imp = getImage();
            imp.setSlice(n);
            resetImage();
        }

        private void getDimensions()
        {
            Variable w = getFirstVariable();
            Variable h = getNextVariable();
            Variable c = getNextVariable();
            Variable s = getNextVariable();
            Variable f = getLastVariable();
            ImagePlus imp = getImage();
            w.setValue(imp.getWidth());
            h.setValue(imp.getHeight());
            c.setValue(imp.getNChannels());
            s.setValue(imp.getNSlices());
            f.setValue(imp.getNFrames());
        }

        private double getPixel()
        {
            double x = getFirstArg();
            double y = getLastArg();
            ImageProcessor ip = getProcessor();
            if (x == (int)x && y == (int)y)
                return ip.getPixelValue((int)x, (int)y);
            return ip.getInterpolatedPixel(x, y);
        }

        private void setPixel()
        {
            int x = (int)getFirstArg();
            int y = (int)getNextArg();
            double value = getLastArg();
            ImageProcessor ip = getProcessor();
            ip.putPixelValue(x, y, value);
            updateNeeded = true;
        }

        private double getValue()
        {
            interp.getLeftParen();
            if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT)
            {
                string key = getString();
                interp.getRightParen();
                ImagePlus imp = getImage();
                ImageStatistics stats = imp.getStatistics(Measurements.MEAN | Measurements.MEDIAN | Measurements.MIN_MAX | Measurements.STD_DEV | Measurements.AREA | Measurements.MODE);
                return key.ToLowerInvariant() switch
                {
                    "mean" => stats.mean,
                    "stddev" => stats.stdDev,
                    "min" => stats.min,
                    "max" => stats.max,
                    "median" => stats.median,
                    "mode" => stats.mode,
                    "area" => stats.area,
                    _ => double.NaN,
                };
            }
            int x = (int)interp.getExpression();
            int y = (int)getLastArg();
            return getProcessor().getPixelValue(x, y);
        }

        private void changeValues()
        {
            double v1 = getFirstArg();
            double v2 = getNextArg();
            double v3 = getLastArg();
            ImagePlus imp = getImage();
            ImageProcessor ip = getProcessor();
            int w = ip.getWidth(), h = ip.getHeight();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    double p = ip.getPixelValue(x, y);
                    if (p >= v1 && p <= v2)
                        ip.putPixelValue(x, y, v3);
                }
            }
            updateNeeded = true;
            imp.updateAndDraw();
        }

        private void doIPMethod(int type)
        {
            interp.getParens();
            ImageProcessor ip = getProcessor();
            switch (type)
            {
                case SNAPSHOT: ip.snapshot(); break;
                case RESET: ip.reset(); updateNeeded = true; break;
                case FILL:
                    Roi? roi = getImage().getRoi();
                    if (roi != null)
                        ip.fill(roi);
                    else
                        ip.fill();
                    updateNeeded = true;
                    break;
            }
        }

        private void getMinAndMax()
        {
            Variable minVar = getFirstVariable();
            Variable maxVar = getLastVariable();
            ImageProcessor ip = getProcessor();
            minVar.setValue(ip.getMin());
            maxVar.setValue(ip.getMax());
        }

        private void setMinAndMax()
        {
            double min = getFirstArg();
            double max = getLastArg();
            IJ.setMinAndMax(getImage(), min, max);
            resetImage();
        }

        private void setThreshold()
        {
            double lower = getFirstArg();
            double upper = getNextArg();
            string? color = interp.nextToken() == ',' ? getLastString() : null;
            if (color == null) interp.getRightParen();
            IJ.setThreshold(getImage(), lower, upper, color);
            resetImage();
        }

        private void getThreshold()
        {
            Variable lower = getFirstVariable();
            Variable upper = getLastVariable();
            ImageProcessor ip = getProcessor();
            lower.setValue(ip.getMinThreshold());
            upper.setValue(ip.getMaxThreshold());
        }

        private void setAutoThreshold()
        {
            string method = "Default";
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.nextToken() != ')')
                    method = getString();
                interp.getRightParen();
            }
            IJ.setAutoThreshold(getImage(), method);
            resetImage();
        }

        private void getVoxelSize()
        {
            Variable w = getFirstVariable();
            Variable h = getNextVariable();
            Variable d = getNextVariable();
            Variable u = getLastVariable();
            Calibration cal = getImage().getCalibration();
            w.setValue(cal.pixelWidth);
            h.setValue(cal.pixelHeight);
            d.setValue(cal.pixelDepth);
            u.setString(cal.getUnit());
        }

        private void setVoxelSize()
        {
            double w = getFirstArg();
            double h = getNextArg();
            double d = getNextArg();
            string unit = getLastString();
            Calibration cal = getImage().getCalibration();
            cal.pixelWidth = w;
            cal.pixelHeight = h;
            cal.pixelDepth = d;
            cal.setUnit(unit);
        }

        private void getPixelSize()
        {
            Variable unit = getFirstVariable();
            Variable pw = getNextVariable();
            Variable ph = getLastVariable();
            Calibration cal = getImage().getCalibration();
            unit.setString(cal.getUnit());
            pw.setValue(cal.pixelWidth);
            ph.setValue(cal.pixelHeight);
        }

        private void toScaled()
        {
            Variable x = getFirstVariable();
            Variable y = getLastVariable();
            Calibration cal = getImage().getCalibration();
            x.setValue(cal.getX(x.getValue()));
            y.setValue(cal.getY(y.getValue()));
        }

        private void toUnscaled()
        {
            Variable x = getFirstVariable();
            Variable y = getLastVariable();
            Calibration cal = getImage().getCalibration();
            x.setValue(cal.getRawX(x.getValue()));
            y.setValue(cal.getRawY(y.getValue()));
        }

        private void getLut()
        {
            Variable r = getFirstArrayVariable();
            Variable g = getNextArrayVariable();
            Variable b = getLastArrayVariable();
            ImageProcessor ip = getProcessor();
            byte[] reds = new byte[256];
            byte[] greens = new byte[256];
            byte[] blues = new byte[256];
            var cm = ip.getCurrentColorModel();
            if (cm is IndexColorModel icm)
            {
                icm.getReds(reds);
                icm.getGreens(greens);
                icm.getBlues(blues);
            }
            else
            {
                for (int i = 0; i < 256; i++)
                    reds[i] = greens[i] = blues[i] = (byte)i;
            }
            r.setArray(new Variable(reds).getArray());
            g.setArray(new Variable(greens).getArray());
            b.setArray(new Variable(blues).getArray());
        }

        private void setLut()
        {
            double[] r = getFirstArray();
            double[] g = getNextArray();
            double[] b = getLastArray();
            int len = Math.Min(256, Math.Min(r.Length, Math.Min(g.Length, b.Length)));
            byte[] reds = new byte[256];
            byte[] greens = new byte[256];
            byte[] blues = new byte[256];
            for (int i = 0; i < len; i++)
            {
                reds[i] = (byte)Math.Clamp((int)r[i], 0, 255);
                greens[i] = (byte)Math.Clamp((int)g[i], 0, 255);
                blues[i] = (byte)Math.Clamp((int)b[i], 0, 255);
            }
            getProcessor().setColorModel(new IndexColorModel(8, len, reds, greens, blues));
            updateNeeded = true;
        }

        private void setMetadata()
        {
            string a1 = getFirstString();
            if (interp.nextToken() == ',')
            {
                string a2 = getLastString();
                if (a1 == "Info")
                    getImage().setProperty("Info", a2);
                else if (a1 == "Label")
                {
                    ImagePlus imp = getImage();
                    imp.getStack().setSliceLabel(a2, imp.getCurrentSlice());
                }
            }
            else
            {
                interp.getRightParen();
                ImagePlus imp = getImage();
                if (imp.getStackSize() > 1)
                    imp.getStack().setSliceLabel(a1, imp.getCurrentSlice());
                else
                    imp.setProperty("Info", a1);
            }
        }

        private string getMetadata()
        {
            string key = getStringArg();
            ImagePlus imp = getImage();
            if (key == "Label")
                return imp.getStack().getSliceLabel(imp.getCurrentSlice()) ?? "";
            return imp.getProperty("Info")?.ToString() ?? "";
        }

        private void getStatistics(bool calibrated)
        {
            Variable area = getFirstVariable();
            Variable mean = getNextVariable();
            Variable? min = null, max = null, std = null, hist = null;
            if (interp.nextToken() == ',') min = getNextVariable();
            if (interp.nextToken() == ',') max = getNextVariable();
            if (interp.nextToken() == ',') std = getNextVariable();
            if (interp.nextToken() == ',') hist = getNextArrayVariable();
            interp.getRightParen();

            ImagePlus imp = getImage();
            int m = Measurements.AREA | Measurements.MEAN | Measurements.MIN_MAX | Measurements.STD_DEV;
            ImageStatistics stats = calibrated
                ? imp.getStatistics(m)
                : ImageStatistics.getStatistics(imp.getProcessor(), m, null);
            area.setValue(stats.area);
            mean.setValue(stats.mean);
            min?.setValue(stats.min);
            max?.setValue(stats.max);
            std?.setValue(stats.stdDev);
            hist?.setArray(new Variable(stats.Histogram).getArray());
        }

        private void getHistogram()
        {
            Variable values = getFirstArrayVariable();
            Variable counts = getNextArrayVariable();
            int nBins = (int)getNextArg();
            double hMin = double.NaN, hMax = double.NaN;
            if (interp.nextToken() == ',') hMin = getNextArg();
            if (interp.nextToken() == ',') hMax = getNextArg();
            interp.getRightParen();
            if (nBins < 1) nBins = 256;

            ImageProcessor ip = getProcessor();
            ImageStatistics stats = double.IsNaN(hMin) || double.IsNaN(hMax)
                ? ImageStatistics.getStatistics(ip, Measurements.MIN_MAX, getImage().getCalibration())
                : ImageStatistics.getStatistics(ip, Measurements.MIN_MAX, null);
            double min = double.IsNaN(hMin) ? stats.histMin : hMin;
            double max = double.IsNaN(hMax) ? stats.histMax : hMax;
            int[] cnt = new int[nBins];
            double[] binVals = new double[nBins];
            double binWidth = nBins > 0 && max > min ? (max - min) / nBins : 1.0;
            for (int i = 0; i < nBins; i++)
                binVals[i] = min + i * binWidth;
            Rectangle r = ip.getRoi();
            for (int y = r.Y; y < r.Y + r.Height; y++)
            {
                for (int x = r.X; x < r.X + r.Width; x++)
                {
                    double v = ip.getPixelValue(x, y);
                    int idx = (int)Math.Floor((v - min) / binWidth);
                    if (idx >= 0 && idx < nBins)
                        cnt[idx]++;
                }
            }
            values.setArray(new Variable(binVals).getArray());
            counts.setArray(new Variable(cnt).getArray());
        }

        private Variable[] getProfile()
        {
            interp.getParens();
            ImagePlus imp = getImage();
            if (imp.getRoi() == null)
                interp.error("Selection required");
            double[] prof = new ProfilePlot(imp).getProfile();
            return new Variable(prof).getArray()!;
        }

        // --- Selection & Drawing ---
        private void makeRectangle()
        {
            int x = (int)Math.Round(getFirstArg());
            int y = (int)Math.Round(getNextArg());
            int w = (int)Math.Round(getNextArg());
            int h = (int)Math.Round(getNextArg());
            int arcSize = 0;
            if (interp.nextToken() == ',')
                arcSize = (int)Math.Round(getNextArg());
            interp.getRightParen();
            ImagePlus imp = getImage();
            Roi roi = arcSize > 0 ? new Roi(x, y, w, h, arcSize) : new Roi(x, y, w, h);
            imp.setRoi(roi);
        }

        private void makeOval()
        {
            int x = (int)Math.Round(getFirstArg());
            int y = (int)Math.Round(getNextArg());
            int w = (int)Math.Round(getNextArg());
            int h = (int)Math.Round(getNextArg());
            interp.getRightParen();
            getImage().setRoi(new OvalRoi(x, y, w, h));
        }

        private void makeLine()
        {
            double x1 = getFirstArg();
            double y1 = getNextArg();
            double x2 = getNextArg();
            double y2 = getLastArg();
            getImage().setRoi(new Line(x1, y1, x2, y2));
        }

        private void makeArrow()
        {
            double x1 = getFirstArg();
            double y1 = getNextArg();
            double x2 = getNextArg();
            double y2 = getNextArg();
            string? styleStr = interp.nextToken() == ',' ? getString() : null;
            interp.getRightParen();
            Arrow arrow = new Arrow(x1, y1, x2, y2);
            if (!string.IsNullOrEmpty(styleStr))
            {
                for (int i = 0; i < Arrow.styles.Length; i++)
                {
                    if (styleStr.Contains(Arrow.styles[i], StringComparison.OrdinalIgnoreCase))
                        arrow.setStyle(i);
                }
            }
            getImage().setRoi(arrow);
        }

        private void makeRotatedRectangle()
        {
            double x1 = getFirstArg();
            double y1 = getNextArg();
            double x2 = getNextArg();
            double y2 = getNextArg();
            double w = getLastArg();
            getImage().setRoi(new RotatedRectRoi(x1, y1, x2, y2, w));
        }

        private void makePolygon()
        {
            interp.getLeftParen();
            List<int> coords = new();
            coords.Add((int)Math.Round(interp.getExpression()));
            while (interp.nextToken() == ',')
                coords.Add((int)Math.Round(getNextArg()));
            interp.getRightParen();
            int n = coords.Count / 2;
            int[] xs = new int[n], ys = new int[n];
            for (int i = 0; i < n; i++)
            {
                xs[i] = coords[2 * i];
                ys[i] = coords[2 * i + 1];
            }
            getImage().setRoi(new PolygonRoi(xs, ys, n, Roi.POLYGON));
        }

        private void makePoint()
        {
            interp.getLeftParen();
            List<double> coords = new();
            if (interp.nextToken() != ')')
            {
                coords.Add(interp.getExpression());
                while (interp.nextToken() == ',')
                    coords.Add(getNextArg());
            }
            interp.getRightParen();
            int n = coords.Count / 2;
            float[] xs = new float[n], ys = new float[n];
            for (int i = 0; i < n; i++)
            {
                xs[i] = (float)coords[2 * i];
                ys[i] = (float)coords[2 * i + 1];
            }
            getImage().setRoi(new PointRoi(xs, ys, n));
        }

        private void makeEllipse()
        {
            double x1 = getFirstArg();
            double y1 = getNextArg();
            double x2 = getNextArg();
            double y2 = getNextArg();
            double ratio = getLastArg();
            getImage().setRoi(new EllipseRoi(x1, y1, x2, y2, ratio));
        }

        private void makeText()
        {
            string text = getFirstString();
            int x = (int)Math.Round(getNextArg());
            int y = (int)Math.Round(getLastArg());
            getImage().setRoi(new TextRoi(x, y, text));
        }

        private void makeSelection()
        {
            string typeStr = getFirstString().ToLowerInvariant();
            double[] xs = getNextArray();
            double[] ys = getLastArray();
            int n = Math.Min(xs.Length, ys.Length);
            int[] ix = new int[n], iy = new int[n];
            for (int i = 0; i < n; i++)
            {
                ix[i] = (int)Math.Round(xs[i]);
                iy[i] = (int)Math.Round(ys[i]);
            }
            int type = typeStr switch
            {
                "polygon" => Roi.POLYGON,
                "freeroi" => Roi.FREEROI,
                "traced" => Roi.TRACED_ROI,
                "polyline" => Roi.POLYLINE,
                "freeline" => Roi.FREELINE,
                "angle" => Roi.ANGLE,
                "point" => Roi.POINT,
                _ => Roi.POLYGON,
            };
            Roi roi = type == Roi.POINT ? new PointRoi(ix, iy, n) : new PolygonRoi(ix, iy, n, type);
            getImage().setRoi(roi);
        }

        private void doWand()
        {
            int x = (int)getFirstArg();
            int y = (int)getNextArg();
            double tol = 0.0;
            string mode = "Legacy";
            if (interp.nextToken() == ',') tol = getNextArg();
            if (interp.nextToken() == ',') mode = getNextString();
            interp.getRightParen();
            ImagePlus imp = getImage();
            Wand w = new Wand(imp.getProcessor());
            w.autoOutline(x, y, tol, mode.Contains("8", StringComparison.Ordinal) ? Wand.EIGHT_CONNECTED : Wand.FOUR_CONNECTED);
            if (w.npoints > 0)
                imp.setRoi(new PolygonRoi(w.xpoints, w.ypoints, w.npoints, Roi.TRACED_ROI));
        }

        private int getSelectionType()
        {
            interp.getParens();
            Roi? roi = getImage().getRoi();
            return roi != null ? roi.getType() : -1;
        }

        private void getBounds(bool boundingRect)
        {
            Variable x = getFirstVariable();
            Variable y = getNextVariable();
            Variable w = getNextVariable();
            Variable h = getLastVariable();
            ImagePlus imp = getImage();
            Roi? roi = imp.getRoi();
            Rectangle r = roi != null ? roi.getBounds() : new Rectangle(0, 0, imp.getWidth(), imp.getHeight());
            x.setValue(r.X);
            y.setValue(r.Y);
            w.setValue(r.Width);
            h.setValue(r.Height);
        }

        private void getCoordinates()
        {
            Variable xv = getFirstArrayVariable();
            Variable yv = getLastArrayVariable();
            Roi? roi = getImage().getRoi();
            if (roi == null)
            {
                xv.setArray(Array.Empty<Variable>());
                yv.setArray(Array.Empty<Variable>());
                return;
            }
            FloatPolygon fp = roi.getFloatPolygon();
            double[] xs = new double[fp.npoints];
            double[] ys = new double[fp.npoints];
            for (int i = 0; i < fp.npoints; i++)
            {
                xs[i] = fp.xpoints[i];
                ys[i] = fp.ypoints[i];
            }
            xv.setArray(new Variable(xs).getArray());
            yv.setArray(new Variable(ys).getArray());
        }

        private double selectionContains()
        {
            int x = (int)getFirstArg();
            int y = (int)getLastArg();
            Roi? roi = getImage().getRoi();
            return roi != null && roi.contains(x, y) ? 1.0 : 0.0;
        }

        private string selectionName()
        {
            interp.getParens();
            return getImage().getRoi()?.getName() ?? "";
        }

        private void setSelectionName()
        {
            string name = getStringArg();
            Roi? roi = getImage().getRoi();
            roi?.setName(name);
        }

        private void setSelectionLocation()
        {
            double x = getFirstArg();
            double y = getLastArg();
            Roi? roi = getImage().getRoi();
            if (roi != null)
            {
                roi.setLocation(x, y);
                getImage().draw();
            }
        }

        private void setForegroundColor()
        {
            int r = (int)getFirstArg();
            int g = (int)getNextArg();
            int b = (int)getLastArg();
            ToolBar.setForegroundColor(Color.FromArgb(Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255)));
        }

        private void setBackgroundColor()
        {
            int r = (int)getFirstArg();
            int g = (int)getNextArg();
            int b = (int)getLastArg();
            ToolBar.setBackgroundColor(Color.FromArgb(Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255)));
        }

        private void setColor()
        {
            interp.getLeftParen();
            if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT)
            {
                string cName = getString();
                interp.getRightParen();
                globalColor = Colors.decode(cName, Color.White);
                getProcessor().setColor(globalColor);
                return;
            }
            double arg1 = interp.getExpression();
            if (interp.nextToken() == ',')
            {
                int r = (int)arg1;
                int g = (int)getNextArg();
                int b = (int)getLastArg();
                globalColor = Color.FromArgb(Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
                getProcessor().setColor(globalColor);
            }
            else
            {
                interp.getRightParen();
                globalValue = arg1;
                getProcessor().setValue(arg1);
            }
        }

        private void setLineWidth(int width)
        {
            globalLineWidth = Math.Max(1, width);
            if (WindowManager.getCurrentImage() != null)
                getProcessor().setLineWidth(globalLineWidth);
        }

        private void setFont()
        {
            string name = getFirstString();
            int size = (int)getNextArg();
            string style = interp.nextToken() == ',' ? getNextString() : "";
            interp.getRightParen();
            FontStyle fs = FontStyle.Regular;
            if (style.Contains("bold", StringComparison.OrdinalIgnoreCase)) fs |= FontStyle.Bold;
            if (style.Contains("italic", StringComparison.OrdinalIgnoreCase)) fs |= FontStyle.Italic;
            antialiasedText = style.Contains("anti", StringComparison.OrdinalIgnoreCase);
            font = new Font(name, Math.Max(1, size), fs);
            fontSet = true;
            if (WindowManager.getCurrentImage() != null)
                getProcessor().setFont(font);
        }

        private void setJustification()
        {
            string j = getStringArg().ToLowerInvariant();
            justification = j.Contains("right") ? ImageProcessor.RIGHT_JUSTIFY
                : j.Contains("center") ? ImageProcessor.CENTER_JUSTIFY
                : ImageProcessor.LEFT_JUSTIFY;
            if (WindowManager.getCurrentImage() != null)
                getProcessor().setJustification(justification);
        }

        private void moveTo()
        {
            curX = (int)Math.Round(getFirstArg());
            curY = (int)Math.Round(getLastArg());
            getProcessor().moveTo(curX, curY);
        }

        private void lineTo()
        {
            int x = (int)Math.Round(getFirstArg());
            int y = (int)Math.Round(getLastArg());
            getProcessor().lineTo(x, y);
            curX = x;
            curY = y;
            updateNeeded = true;
        }

        private void drawLine()
        {
            int x1 = (int)Math.Round(getFirstArg());
            int y1 = (int)Math.Round(getNextArg());
            int x2 = (int)Math.Round(getNextArg());
            int y2 = (int)Math.Round(getLastArg());
            getProcessor().drawLine(x1, y1, x2, y2);
            updateNeeded = true;
        }

        private void drawOrFill(int type)
        {
            int x = (int)Math.Round(getFirstArg());
            int y = (int)Math.Round(getNextArg());
            int w = (int)Math.Round(getNextArg());
            int h = (int)Math.Round(getLastArg());
            ImageProcessor ip = getProcessor();
            switch (type)
            {
                case DRAW_RECT: ip.drawRect(x, y, w, h); break;
                case FILL_RECT: ip.fillRect(x, y, w, h); break;
                case DRAW_OVAL: new OvalRoi(x, y, w, h).drawPixels(ip); break;
                case FILL_OVAL: ip.fill(new OvalRoi(x, y, w, h)); break;
            }
            updateNeeded = true;
        }

        private void drawString()
        {
            string s = getFirstString();
            int x = (int)Math.Round(getNextArg());
            int y = (int)Math.Round(getLastArg());
            getProcessor().drawString(s, x, y);
            updateNeeded = true;
        }

        private void floodFill()
        {
            int x = (int)Math.Round(getFirstArg());
            int y = (int)Math.Round(getNextArg());
            string mode = interp.nextToken() == ',' ? getNextString() : "4";
            interp.getRightParen();
            var ff = new FloodFiller(getProcessor());
            if (mode.Contains("8", StringComparison.Ordinal))
                ff.fill8(x, y);
            else
                ff.fill(x, y);
            updateNeeded = true;
        }

        private void setOption()
        {
            string opt = getFirstString().ToLowerInvariant();
            bool state = true;
            if (interp.nextToken() == ',')
            {
                interp.getComma();
                double b = interp.getBooleanExpression();
                interp.checkBoolean(b);
                state = b != 0.0;
            }
            interp.getRightParen();
            if (opt == "black background") Prefs.blackBackground = state;
            else if (opt == "expandablearrays") expandableArrays = state;
            else if (opt == "show all") { /* ui flag */ }
            else if (opt == "disablepopupmenu") { /* ui flag */ }
        }

        private void setTool()
        {
            interp.getLeftParen();
            if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT)
            {
                string name = getString();
                interp.getRightParen();
                ToolBar.getInstance()?.setTool(name);
            }
            else
            {
                int id = (int)interp.getExpression();
                interp.getRightParen();
                ToolBar.getInstance()?.setTool(id);
            }
        }

        private void setKeyDown()
        {
            string keys = getStringArg().ToLowerInvariant();
            if (keys.Contains("none"))
            {
                IJ.setKeyUp(System.Windows.Forms.Keys.ShiftKey);
                IJ.setKeyUp(System.Windows.Forms.Keys.Menu);
                IJ.setKeyUp(System.Windows.Forms.Keys.Space);
                interp.keysSet = false;
                return;
            }
            if (keys.Contains("shift")) IJ.setKeyDown(System.Windows.Forms.Keys.ShiftKey);
            if (keys.Contains("alt")) IJ.setKeyDown(System.Windows.Forms.Keys.Menu);
            if (keys.Contains("space")) IJ.setKeyDown(System.Windows.Forms.Keys.Space);
            interp.keysSet = true;
        }

        private double isKeyDown()
        {
            string k = getStringArg().ToLowerInvariant();
            if (k == "shift") return IJ.shiftKeyDown() ? 1.0 : 0.0;
            if (k == "alt") return IJ.altKeyDown() ? 1.0 : 0.0;
            if (k == "space") return IJ.spaceBarDown() ? 1.0 : 0.0;
            return 0.0;
        }

        // --- Results Table functions ---
        private int getResultsCount()
        {
            interp.getParens();
            return Analyzer.getResultsTable()?.size() ?? 0;
        }

        private double getResult()
        {
            string col = getFirstString();
            int row = interp.nextToken() == ',' ? (int)getLastArg() : getResultsCount() - 1;
            if (interp.token != ')') interp.getRightParen();
            ResultsTable rt = Analyzer.getResultsTable();
            if (rt == null || row < 0 || row >= rt.size()) return double.NaN;
            return rt.getValue(col, row);
        }

        private string getResultString()
        {
            string col = getFirstString();
            int row = (int)getLastArg();
            ResultsTable rt = Analyzer.getResultsTable();
            if (rt == null || row < 0 || row >= rt.size()) return "";
            return rt.getStringValue(col, row) ?? "";
        }

        private string getResultLabel()
        {
            int row = (int)getArg();
            ResultsTable rt = Analyzer.getResultsTable();
            if (rt == null || row < 0 || row >= rt.size()) return "";
            return rt.getLabel(row) ?? "";
        }

        private void setResult()
        {
            string col = getFirstString();
            int row = (int)getNextArg();
            interp.getComma();
            ResultsTable rt = Analyzer.getResultsTable();
            while (rt.size() <= row)
                rt.incrementCounter();
            if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT)
            {
                string val = getString();
                interp.getRightParen();
                if (col == "Label")
                    rt.setLabel(val, row);
                else
                    rt.setValue(col, row, val);
            }
            else
            {
                double val = interp.getExpression();
                interp.getRightParen();
                rt.setValue(col, row, val);
            }
            resultsPending = true;
        }

        // --- Math / String / Array functions ---
        private double math2(int type)
        {
            double a1 = getFirstArg();
            double a2 = getLastArg();
            return type switch
            {
                MIN_OF => Math.Min(a1, a2),
                MAX_OF => Math.Max(a1, a2),
                POW => Math.Pow(a1, a2),
                ATAN2 => Math.Atan2(a1, a2),
                _ => 0.0
            };
        }

        private double random()
        {
            if (interp.nextToken() == '(')
            {
                interp.getLeftParen();
                if (interp.nextToken() != ')')
                {
                    string mode = getString().ToLowerInvariant();
                    interp.getRightParen();
                    if (mode == "gaussian")
                    {
                        double u1 = 1.0 - rng.NextDouble();
                        double u2 = 1.0 - rng.NextDouble();
                        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
                    }
                }
                else
                {
                    interp.getRightParen();
                }
            }
            return rng.NextDouble();
        }

        private double lengthOf()
        {
            interp.getLeftParen();
            if (interp.nextToken() == WORD)
            {
                int savePC = interp.pc;
                interp.getToken();
                Variable? v = interp.lookupVariable(interp.tokenAddress);
                if (v != null && v.getArray() != null && interp.nextToken() == ')')
                {
                    interp.getRightParen();
                    return v.getArraySize();
                }
                interp.pc = savePC;
            }
            else if (interp.nextToken() == ARRAY_FUNCTION || interp.nextToken() == VARIABLE_FUNCTION)
            {
                int tok = interp.nextToken();
                if (tok == ARRAY_FUNCTION)
                {
                    Variable[] arr = getArray();
                    interp.getRightParen();
                    return arr.Length;
                }
            }
            string s = getString();
            interp.getRightParen();
            return s.Length;
        }

        private double parseInt()
        {
            string s = getFirstString();
            int radix = 10;
            if (interp.nextToken() == ',') radix = (int)getNextArg();
            interp.getRightParen();
            try
            {
                if (radix == 10 && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    return (long)d;
                return Convert.ToInt64(s.Trim(), radix);
            }
            catch
            {
                return double.NaN;
            }
        }

        private double charCodeAt()
        {
            string s = getFirstString();
            int idx = (int)getLastArg();
            checkIndex(idx, 0, s.Length - 1);
            return s[idx];
        }

        private double startsWithEndsWith(int type)
        {
            string s1 = getFirstString();
            string s2 = getLastString();
            return type == STARTS_WITH
                ? (s1.StartsWith(s2, StringComparison.Ordinal) ? 1.0 : 0.0)
                : (s1.EndsWith(s2, StringComparison.Ordinal) ? 1.0 : 0.0);
        }

        public double indexOf(string? target)
        {
            string s = target ?? getFirstString();
            string sub = target != null ? getFirstString() : getNextString();
            int from = 0;
            if (interp.nextToken() == ',') from = (int)getNextArg();
            interp.getRightParen();
            return from >= s.Length ? -1 : s.IndexOf(sub, Math.Max(0, from), StringComparison.Ordinal);
        }

        public double matches(string? target)
        {
            string s = target ?? getFirstString();
            string pattern = target != null ? getStringArg() : getLastString();
            if (target != null) { /* already consumed */ }
            return Regex.IsMatch(s, "^(?:" + pattern + ")$") ? 1.0 : 0.0;
        }

        private string d2s()
        {
            double n = getFirstArg();
            int dp = (int)getLastArg();
            return IJ.d2s(n, dp);
        }

        private string toBase(int radix)
        {
            long val = (long)getArg();
            return Convert.ToString(val, radix);
        }

        public string substring(string? target)
        {
            string s = target ?? getFirstString();
            int start = target != null ? (int)getFirstArg() : (int)getNextArg();
            if (interp.nextToken() == ',')
            {
                int end = (int)getLastArg();
                return s.Substring(start, end - start);
            }
            interp.getRightParen();
            return s.Substring(start);
        }

        public string replace(string? target)
        {
            string s = target ?? getFirstString();
            string oldStr = target != null ? getFirstString() : getNextString();
            string newStr = getLastString();
            return Regex.Replace(s, oldStr, newStr);
        }

        private string fromCharCode()
        {
            interp.getLeftParen();
            StringBuilder sb = new();
            if (interp.nextToken() != ')')
            {
                sb.Append((char)(int)interp.getExpression());
                while (interp.nextToken() == ',')
                    sb.Append((char)(int)getNextArg());
            }
            interp.getRightParen();
            return sb.ToString();
        }

        private string doToString()
        {
            double n = getFirstArg();
            int radix = 10;
            if (interp.nextToken() == ',') radix = (int)getNextArg();
            interp.getRightParen();
            if (radix == 10) return n.ToString(CultureInfo.InvariantCulture);
            return Convert.ToString((long)n, radix);
        }

        private Variable[] newArray()
        {
            interp.getLeftParen();
            if (interp.nextToken() == ')')
            {
                interp.getRightParen();
                return Array.Empty<Variable>();
            }
            int savePC = interp.pc;
            bool isSingleArg = false;
            int depth = 0;
            bool hasComma = false;
            while (!interp.done)
            {
                interp.getToken();
                if (interp.token == '(') depth++;
                else if (interp.token == ')')
                {
                    if (depth == 0) { isSingleArg = !hasComma; break; }
                    depth--;
                }
                else if (interp.token == ',' && depth == 0)
                {
                    hasComma = true;
                    break;
                }
            }
            interp.pc = savePC;
            if (isSingleArg && interp.nextToken() != STRING_CONSTANT && !interp.isString(interp.pc + 1))
            {
                int size = Math.Max(0, (int)interp.getExpression());
                interp.getRightParen();
                var arr = new Variable[size];
                for (int i = 0; i < size; i++)
                    arr[i] = new Variable(0.0);
                return arr;
            }

            List<Variable> list = new();
            while (true)
            {
                if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT || interp.nextToken() == STRING_FUNCTION)
                    list.Add(new Variable(getString()));
                else
                    list.Add(new Variable(interp.getExpression()));
                if (interp.nextToken() == ',')
                    interp.getComma();
                else
                    break;
            }
            interp.getRightParen();
            return list.ToArray();
        }

        private Variable[] split()
        {
            string s = getFirstString();
            string delim = " \t\n\r";
            if (interp.nextToken() == ',')
                delim = getNextString();
            interp.getRightParen();
            string[] parts = string.IsNullOrEmpty(delim)
                ? new[] { s }
                : s.Split(delim.ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
            Variable[] arr = new Variable[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                arr[i] = new Variable(parts[i]);
            return arr;
        }

        private Variable[] getFileList()
        {
            string dir = getStringArg();
            if (!Directory.Exists(dir)) return Array.Empty<Variable>();
            var entries = Directory.GetFileSystemEntries(dir);
            Variable[] arr = new Variable[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                string name = Path.GetFileName(entries[i]);
                if (Directory.Exists(entries[i])) name += "/";
                arr[i] = new Variable(name);
            }
            return arr;
        }

        private Variable[] getFontList()
        {
            interp.getParens();
            FontFamily[] fams = FontFamily.Families;
            Variable[] arr = new Variable[fams.Length];
            for (int i = 0; i < fams.Length; i++)
                arr[i] = new Variable(fams[i].Name);
            return arr;
        }

        private Variable[] newMenu()
        {
            _ = getFirstString();
            Variable[] items = getArray();
            interp.getRightParen();
            return items;
        }

        private Variable[] getList()
        {
            string key = getStringArg();
            if (key == "window.titles")
            {
                string[] titles = WindowManager.getImageTitles() ?? Array.Empty<string>();
                Variable[] arr = new Variable[titles.Length];
                for (int i = 0; i < titles.Length; i++) arr[i] = new Variable(titles[i]);
                return arr;
            }
            return Array.Empty<Variable>();
        }

        private string getDirectory()
        {
            string type = getStringArg().ToLowerInvariant();
            if (type == "temp") return Path.GetTempPath();
            if (type == "home") return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + Path.DirectorySeparatorChar;
            if (type == "current" || type == "cwd") return Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar;
            if (type == "macros") return Menus.getMacrosPath() ?? Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar;
            if (type == "plugins") return Menus.getPlugInsPath() ?? Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar;
            if (type == "image") return WindowManager.getCurrentImage()?.getOriginalFileInfo()?.directory ?? "";
            return IJ.getDirectory(type) ?? "";
        }

        private void getDateAndTime()
        {
            Variable yr = getFirstVariable();
            Variable mo = getNextVariable();
            Variable dw = getNextVariable();
            Variable dm = getNextVariable();
            Variable hr = getNextVariable();
            Variable mi = getNextVariable();
            Variable se = getNextVariable();
            Variable ms = getLastVariable();
            DateTime now = DateTime.Now;
            yr.setValue(now.Year);
            mo.setValue(now.Month - 1);
            dw.setValue((int)now.DayOfWeek);
            dm.setValue(now.Day);
            hr.setValue(now.Hour);
            mi.setValue(now.Minute);
            se.setValue(now.Second);
            ms.setValue(now.Millisecond);
        }

        private string getInfo()
        {
            string key = getStringArg();
            ImagePlus? imp = WindowManager.getCurrentImage();
            if (imp != null && key == "image.filename")
                return imp.getOriginalFileInfo()?.fileName ?? "";
            if (imp != null && key == "image.directory")
                return imp.getOriginalFileInfo()?.directory ?? "";
            if (key == "slice.label" && imp != null)
                return imp.getStack().getSliceLabel(imp.getCurrentSlice()) ?? "";
            if (key == "window.title" && imp != null)
                return imp.getTitle() ?? "";
            if (key == "log")
                return IJ.getLog() ?? "";
            return imp?.getProperty(key)?.ToString() ?? "";
        }

        private string getImageInfo()
        {
            return getImage().getInfoProperty() ?? "";
        }

        private string runMacro(bool evalOnly)
        {
            string codeOrName = getFirstString();
            string arg = interp.nextToken() == ',' ? getNextString() : "";
            interp.getRightParen();
            if (evalOnly)
            {
                if (codeOrName.Equals("script", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(arg))
                    codeOrName = arg;
                return new Interpreter().eval(codeOrName) ?? "";
            }
            if (File.Exists(codeOrName))
                return new Macro_Runner().runMacroFile(codeOrName, arg) ?? "";
            return new Interpreter().run(codeOrName, arg) ?? "";
        }

        private double getNumberDialog()
        {
            string prompt = getFirstString();
            double defVal = getLastArg();
            if (IJ.GetInstance() == null) return defVal;
            return IJ.getNumber(prompt, defVal);
        }

        private string getStringDialog()
        {
            string prompt = getFirstString();
            string defVal = getLastString();
            if (IJ.GetInstance() == null) return defVal;
            return IJ.getString(prompt, defVal) ?? defVal;
        }

        private double getBooleanDialog()
        {
            string msg = getStringArg();
            if (IJ.GetInstance() == null) return 1.0;
            return IJ.showMessageWithCancel("Macro", msg) ? 1.0 : 0.0;
        }

        private void getCursorLoc()
        {
            Variable x = getFirstVariable();
            Variable y = getNextVariable();
            Variable z = getNextVariable();
            Variable flags = getLastVariable();
            ImagePlus imp = getImage();
            Point loc = imp.getCanvas()?.getCursorLoc() ?? new Point(0, 0);
            x.setValue(loc.X);
            y.setValue(loc.Y);
            z.setValue(imp.getCurrentSlice() - 1);
            flags.setValue(0);
        }

        private void getLine()
        {
            Variable x1 = getFirstVariable();
            Variable y1 = getNextVariable();
            Variable x2 = getNextVariable();
            Variable y2 = getNextVariable();
            Variable lw = getLastVariable();
            Roi? roi = getImage().getRoi();
            if (roi is Line line)
            {
                x1.setValue(line.x1d);
                y1.setValue(line.y1d);
                x2.setValue(line.x2d);
                y2.setValue(line.y2d);
                lw.setValue(line.getStrokeWidth());
            }
            else
            {
                x1.setValue(-1); y1.setValue(-1); x2.setValue(-1); y2.setValue(-1); lw.setValue(1);
            }
        }

        private void setLocation()
        {
            int x = (int)getFirstArg();
            int y = (int)getNextArg();
            if (interp.nextToken() == ',')
            {
                _ = getNextArg();
                _ = getNextArg();
            }
            interp.getRightParen();
            ImageWindow? win = WindowManager.getCurrentImage()?.getWindow();
            if (win != null) win.Location = new Point(x, y);
        }

        private void getLocationAndSize()
        {
            Variable x = getFirstVariable();
            Variable y = getNextVariable();
            Variable w = getNextVariable();
            Variable h = getLastVariable();
            ImagePlus imp = getImage();
            ImageWindow? win = imp.getWindow();
            if (win != null)
            {
                x.setValue(win.Left);
                y.setValue(win.Top);
                w.setValue(win.Width);
                h.setValue(win.Height);
            }
            else
            {
                x.setValue(0); y.setValue(0); w.setValue(imp.getWidth()); h.setValue(imp.getHeight());
            }
        }

        private void getDisplayedArea()
        {
            Variable x = getFirstVariable();
            Variable y = getNextVariable();
            Variable w = getNextVariable();
            Variable h = getLastVariable();
            ImagePlus imp = getImage();
            Rectangle r = imp.getCanvas()?.getSrcRect() ?? new Rectangle(0, 0, imp.getWidth(), imp.getHeight());
            x.setValue(r.X); y.setValue(r.Y); w.setValue(r.Width); h.setValue(r.Height);
        }

        private void setRGBWeights()
        {
            double r = getFirstArg();
            double g = getNextArg();
            double b = getLastArg();
            interp.rgbWeights ??= ColorProcessor.getWeightingFactors();
            ColorProcessor.setWeightingFactors(r, g, b);
        }

        private double calibrateCheck() => 0.0;
    }
}
