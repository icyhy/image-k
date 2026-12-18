using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Util;
using ToolBar = ImageK.Gui.ToolBar;

namespace ImageK.Plugin.Frame
{
    /** This is ImageJ's macro recorder. */
    public class Recorder : PlugInFrame, PlugIn, ImageListener
    {
        /** This variable is true if the recorder is running. */
        public static bool OnRecord;

        /** Set this variable true to allow recording within IJ.run() calls. */
        public static bool recordInMacros;

        private const int MACRO = 0, JAVASCRIPT = 1, BEANSHELL = 2, PYTHON = 3, JAVA = 4;
        private static readonly string[] modes = { "Macro", "JavaScript", "BeanShell", "Python", "Java" };
        private ComboBox? mode;
        private Button? makeMacro, help;
        private TextBox? fileName;
        private string fitTypeStr = CurveFitter.fitList[0];
        private static TextBox? textArea;
        private static Recorder? instance;
        private static string? commandName;
        private static string? commandOptions;
        private static string defaultName = "Macro.ijm";
        private static bool _recordPath = true;
        private static bool _scriptMode;
        private static bool _imageUpdated;
        private static int imageID;
        private static bool fgColorSet, bgColorSet;
        private static bool bbSet;
        private static string currentModeName = "Macro";

        private static readonly StringBuilder headlessBuffer = new StringBuilder();

        public Recorder() : this(IJ.GetInstance() != null)
        {
        }

        public Recorder(bool showFrame) : base("Recorder")
        {
            instance = this;
            if (!showFrame)
                return;
            Width = 560;
            Height = 300;
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34 };
            mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
            mode.Items.AddRange(modes);
            mode.SelectedIndex = 0;
            mode.SelectedIndexChanged += (_, _) => setFileName();

            fileName = new TextBox { Text = defaultName, Width = 120 };
            makeMacro = new Button { Text = "Create", AutoSize = true };
            makeMacro.Click += (_, _) => createMacro();
            help = new Button { Text = "?", AutoSize = true };
            help.Click += (_, _) => showHelp();

            top.Controls.Add(makeMacro);
            top.Controls.Add(mode);
            top.Controls.Add(fileName);
            top.Controls.Add(help);

            textArea = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                Font = new Font(FontFamily.GenericMonospace, 10f)
            };
            Controls.Add(textArea);
            Controls.Add(top);
            OnRecord = true;
            fgColorSet = bgColorSet = false;
            bbSet = false;
        }

        public static void setRecording(bool enabled)
        {
            OnRecord = enabled;
            if (enabled)
            {
                headlessBuffer.Clear();
                commandName = null;
                commandOptions = null;
            }
        }

        private static bool _savedOnRecord;

        public static void suspendRecording()
        {
            _savedOnRecord = OnRecord;
            OnRecord = false;
        }

        public static void resumeRecording()
        {
            OnRecord = _savedOnRecord;
        }

        private static bool isActive => textArea != null || OnRecord;

        private static void appendRecorded(string line)
        {
            if (textArea != null)
                textArea.AppendText(line);
            if (OnRecord || textArea != null)
                headlessBuffer.Append(line);
        }

        public static void setMode(string modeName)
        {
            if (string.IsNullOrEmpty(modeName)) return;
            foreach (string m in modes)
            {
                if (m.Equals(modeName, StringComparison.OrdinalIgnoreCase))
                {
                    currentModeName = m;
                    _scriptMode = !m.Equals(modes[MACRO], StringComparison.Ordinal);
                    if (instance?.mode != null)
                        instance.mode.SelectedItem = m;
                    defaultName = m switch
                    {
                        "JavaScript" => "Script.js",
                        "BeanShell" => "Script.bsh",
                        "Python" => "Script.py",
                        "Java" => "My_Plugin.java",
                        _ => "Macro.ijm"
                    };
                    if (instance?.fileName != null)
                        instance.fileName.Text = defaultName;
                    fgColorSet = bgColorSet = false;
                    bbSet = false;
                    break;
                }
            }
        }

        public static string getMode() => currentModeName;

        public static void record(string method)
        {
            if (!isActive) return;
            appendRecorded(method + "();\n");
        }

        public static void recordPath(string key, string path)
        {
            if (key == null || !_recordPath)
            {
                _recordPath = true;
                return;
            }
            key = trimKey(key);
            path = fixPath(path ?? "");
            path = addQuotes(path);
            if (commandOptions != null && commandOptions.Contains(key + "=" + path, StringComparison.Ordinal))
                return;
            checkForDuplicate(key + "=", path);
            if (string.IsNullOrEmpty(commandOptions) || commandOptions == " ")
                commandOptions = key + "=" + path;
            else
                commandOptions += " " + key + "=" + path;
        }

        /** Starts recording a command. Does nothing if the recorder is
            not open or the command being recorded has called IJ.run(). */
        public static void setCommand(string? command)
        {
            string threadName = Thread.CurrentThread.Name ?? "";
            bool isMacro = IJ.isMacro() || (threadName.StartsWith("Run$_", StringComparison.Ordinal) && !threadName.Equals("Run$_main", StringComparison.Ordinal));
            if (threadName.Contains("Popup Menu", StringComparison.Ordinal) || threadName.Contains("Developer Menu", StringComparison.Ordinal))
                isMacro = false;
            if (!isActive || (isMacro && !recordInMacros))
                return;
            commandName = command;
            commandOptions = null;
            _recordPath = true;
            _imageUpdated = false;
            imageID = 0;
            if (_scriptMode)
            {
                ImagePlus imp = WindowManager.getCurrentImage();
                imageID = imp != null ? imp.getID() : 0;
                if (imageID != 0 && instance != null)
                    ImagePlus.addImageListener(instance);
            }
        }

        /** Returns the name of the command currently being recorded, or null. */
        public static string? getCommand() => commandName;

        /** Replaces '\' characters with '/'. */
        public static string fixPath(string path)
        {
            if (path == null)
                path = "";
            if (!IJ.IsWindows())
                return path;
            var sb = new StringBuilder(path.Length);
            for (int i = 0; i < path.Length; i++)
                sb.Append(path[i] == '\\' ? '/' : path[i]);
            return sb.ToString();
        }

        /** Replaces special characters in a String for creation of a quoted macro String. Does not add quotes. */
        public static string fixString(string str)
        {
            if (str == null) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                if (c == '\\' || c == '"')
                    sb.Append('\\').Append(c);
                else if (c == '\n')
                    sb.Append("\\n");
                else if (c < ' ' || (c > '~' && c < 0xa0))
                {
                    sb.Append('\\');
                    sb.Append(Convert.ToString(c, 8).PadLeft(3, '0'));
                }
                else
                    sb.Append(c);
            }
            return sb.ToString();
        }

        public static void record(string method, string arg)
        {
            if (!isActive) return;
            if (method.Equals("save", StringComparison.Ordinal) && arg.StartsWith("save=", StringComparison.Ordinal))
                return;
            if (IJ.debugMode) IJ.log("Recorder.record: " + method + " " + arg);
            if (_scriptMode && method.Equals("roiManager", StringComparison.Ordinal))
                appendRecorded("rm.runCommand(\"" + arg + "\");\n");
            else if (_scriptMode && method.Equals("run", StringComparison.Ordinal))
                appendRecorded("IJ.run(\"" + arg + "\");\n");
            else
            {
                if (method.Equals("saveAs", StringComparison.Ordinal))
                    method = "save";
                appendRecorded(method + "(\"" + fixPath(arg) + "\");\n");
            }
        }

        public static void record(string method, string arg1, string arg2)
        {
            if (!isActive) return;
            if (arg1.Equals("Open", StringComparison.Ordinal) || arg1.Equals("Save", StringComparison.Ordinal) || method.Equals("saveAs", StringComparison.Ordinal))
                arg2 = fixPath(arg2);
            if (_scriptMode && method.Equals("roiManager", StringComparison.Ordinal))
                appendRecorded("rm.runCommand(\"" + arg1 + "\", \"" + arg2 + "\");\n");
            else
            {
                if (_scriptMode && method.Equals("saveAs", StringComparison.Ordinal))
                    method = "IJ." + method;
                appendRecorded(method + "(\"" + arg1 + "\", \"" + arg2 + "\");\n");
            }
        }

        public static void record(string method, string arg1, string arg2, string arg3)
        {
            if (!isActive) return;
            appendRecorded(method + "(\"" + arg1 + "\", \"" + arg2 + "\",\"" + arg3 + "\");\n");
        }

        public static void record(string method, int a1)
        {
            if (!isActive) return;
            appendRecorded(method + "(" + a1 + ");\n");
        }

        public static void record(string method, int a1, int a2)
        {
            if (!isActive) return;
            appendRecorded(method + "(" + a1 + ", " + a2 + ");\n");
        }

        public static void record(string method, int a1, int a2, string a3)
        {
            if (!isActive) return;
            appendRecorded(method + "(" + a1 + ", " + a2 + ", \"" + a3 + "\");\n");
        }

        public static void record(string method, double a1, double a2)
        {
            if (!isActive) return;
            int places = Math.Abs(a1) < 0.0001 || Math.Abs(a2) < 0.0001 ? 9 : 4;
            appendRecorded(method + "(" + IJ.d2s(a1, places) + ", " + IJ.d2s(a2, places) + ");\n");
        }

        public static void record(string method, int a1, int a2, int a3)
        {
            if (!isActive) return;
            if (_scriptMode && method.EndsWith("groundColor", StringComparison.Ordinal))
                method = "IJ." + method;
            appendRecorded(method + "(" + a1 + ", " + a2 + ", " + a3 + ");\n");
        }

        public static void record(string method, string a1, int a2)
        {
            if (!isActive) return;
            appendRecorded(method + "(\"" + a1 + "\", " + a2 + ");\n");
        }

        public static void record(string method, string args, int a1, int a2)
        {
            if (!isActive) return;
            appendRecorded(method + "(\"" + args + "\", " + a1 + ", " + a2 + ");\n");
        }

        public static void record(string method, int a1, int a2, int a3, int a4)
        {
            if (!isActive) return;
            if (_scriptMode && method.StartsWith("make", StringComparison.Ordinal))
            {
                if (method.Equals("makeRectangle", StringComparison.Ordinal))
                    recordString("imp.setRoi(" + a1 + "," + a2 + "," + a3 + "," + a4 + ");\n");
                else if (method.Equals("makeOval", StringComparison.Ordinal))
                    recordString("imp.setRoi(new OvalRoi(" + a1 + "," + a2 + "," + a3 + "," + a4 + "));\n");
                else if (method.Equals("makeLine", StringComparison.Ordinal))
                    recordString("imp.setRoi(new Line(" + a1 + "," + a2 + "," + a3 + "," + a4 + "));\n");
                else if (method.Equals("makeArrow", StringComparison.Ordinal))
                    recordString("imp.setRoi(new Arrow(" + a1 + "," + a2 + "," + a3 + "," + a4 + "));\n");
                return;
            }
            if (method.Equals("makeArrow", StringComparison.Ordinal))
            {
                ImagePlus imp = WindowManager.getCurrentImage();
                Roi roi = imp != null ? imp.getRoi() : null;
                if (roi is Arrow arrow)
                {
                    string options = Arrow.styles[arrow.getStyle()];
                    if (arrow.getOutline()) options += " outline";
                    if (arrow.getDoubleHeaded()) options += " double";
                    if (arrow.getHeadSize() <= 5) options += " small";
                    else if (arrow.getHeadSize() >= 15) options += " large";
                    options = options.ToLowerInvariant();
                    int strokeWidth = (int)arrow.getStrokeWidth();
                    appendRecorded(method + "(" + a1 + ", " + a2 + ", " + a3 + ", " + a4 + ", \"" + options + "\");\n");
                    if (strokeWidth != 1)
                        appendRecorded("Roi.setStrokeWidth(" + strokeWidth + ");\n");
                    Color color = arrow.getStrokeColor();
                    if (!color.IsEmpty)
                        appendRecorded("Roi.setStrokeColor(\"" + Colors.colorToString(color) + "\");\n");
                    return;
                }
            }
            appendRecorded(method + "(" + a1 + ", " + a2 + ", " + a3 + ", " + a4 + ");\n");
        }

        public static void record(string method, int a1, int a2, int a3, int a4, int a5)
        {
            if (!isActive) return;
            appendRecorded(method + "(" + a1 + ", " + a2 + ", " + a3 + ", " + a4 + ", " + a5 + ");\n");
        }

        public static void record(string method, int a1, int a2, int a3, int a4, double a5)
        {
            if (!isActive) return;
            appendRecorded(method + "(" + a1 + ", " + a2 + ", " + a3 + ", " + a4 + ", " + IJ.d2s(a5, 2) + ");\n");
        }

        public static void record(string method, string path, string args, int a1, int a2, int a3, int a4, int a5)
        {
            if (!isActive) return;
            path = fixPath(path);
            method = "//" + method;
            appendRecorded(method + "(\"" + path + "\", \"" + args + "\", " + a1 + ", " + a2 + ", " + a3 + ", " + a4 + ", " + a5 + ");\n");
        }

        public static void recordString(string str)
        {
            if (!isActive) return;
            appendRecorded(str);
        }

        public static void disableCommandRecording()
        {
            commandName = null;
        }

        public static void recordCall(string call)
        {
            recordCall(call, false);
        }

        public static void recordCall(string call, bool recordCommand)
        {
            if (IJ.debugMode) IJ.log("recordCall: " + call + "  " + commandName);
            string threadName = Thread.CurrentThread.Name ?? "";
            bool isMacro = IJ.isMacro() || (threadName.StartsWith("Run$_", StringComparison.Ordinal) && !threadName.Equals("Run$_main", StringComparison.Ordinal));
            if (!isActive || (!recordCommand && isMacro && !recordInMacros))
                return;
            if (!string.IsNullOrEmpty(call))
            {
                if (!call.EndsWith(";", StringComparison.Ordinal))
                    call += ";";
                appendRecorded(call + "\n");
                if (!recordCommand)
                    commandName = null;
            }
        }

        public static void recordStringLegacy(string s) => recordString(s);

        public static void recordCall(string className, string call)
        {
            recordCall(javaMode() ? className + " " + call : call);
        }

        public static void recordRoi(Roi roi)
        {
            if (roi == null) return;
            Polygon polygon = roi.getPolygon();
            recordRoi(polygon, roi.getType());
        }

        public static void recordRoi(Polygon p, int type)
        {
            if (!isActive || p == null || p.npoints == 0) return;
            if (_scriptMode)
            {
                recordScriptRoi(p, type);
                return;
            }
            if (type == Roi.ANGLE || type == Roi.POINT)
            {
                var xarr = new StringBuilder("newArray(");
                var yarr = new StringBuilder("newArray(");
                for (int i = 0; i < p.npoints; i++)
                {
                    if (i > 0) { xarr.Append(','); yarr.Append(','); }
                    xarr.Append(p.xpoints[i]);
                    yarr.Append(p.ypoints[i]);
                }
                xarr.Append(')');
                yarr.Append(')');
                string typeStr = type == Roi.ANGLE ? "angle" : "point";
                appendRecorded("makeSelection(\"" + typeStr + "\"," + xarr + "," + yarr + ");\n");
            }
            else
            {
                string method = type >= Roi.LINE && type <= Roi.FREELINE ? "makeLine" : "makePolygon";
                var args = new StringBuilder();
                for (int i = 0; i < p.npoints; i++)
                {
                    args.Append(p.xpoints[i]).Append(',').Append(p.ypoints[i]);
                    if (i != p.npoints - 1) args.Append(',');
                }
                appendRecorded(method + "(" + args + ");\n");
            }
        }

        public static void recordScriptRoi(Polygon p, int type)
        {
            if (!isActive || p == null) return;
            var x = new StringBuilder();
            var y = new StringBuilder();
            for (int i = 0; i < p.npoints; i++)
            {
                if (i > 0) { x.Append(','); y.Append(','); }
                x.Append(p.xpoints[i]);
                y.Append(p.ypoints[i]);
            }
            if (javaMode())
            {
                appendRecorded("int[] xpoints = {" + x + "};\n");
                appendRecorded("int[] ypoints = {" + y + "};\n");
            }
            else
            {
                appendRecorded("xpoints = [" + x + "];\n");
                appendRecorded("ypoints = [" + y + "];\n");
            }
            string typeStr = type switch
            {
                Roi.POLYLINE => "Roi.POLYLINE",
                Roi.ANGLE => "Roi.ANGLE",
                _ => "Roi.POLYGON"
            };
            if (javaMode())
            {
                if (type == Roi.POINT)
                    appendRecorded("imp.setRoi(new PointRoi(xpoints,ypoints," + p.npoints + "));\n");
                else
                    appendRecorded("imp.setRoi(new PolygonRoi(xpoints,ypoints," + p.npoints + "," + typeStr + "));\n");
            }
            else
            {
                if (type == Roi.POINT)
                    appendRecorded("imp.setRoi(new PointRoi(xpoints,ypoints));\n");
                else
                    appendRecorded("imp.setRoi(new PolygonRoi(xpoints,ypoints," + typeStr + "));\n");
            }
        }

        private static bool javaMode()
        {
            return currentModeName.Equals(modes[BEANSHELL], StringComparison.Ordinal)
                || currentModeName.Equals(modes[JAVA], StringComparison.Ordinal);
        }

        public static void recordOption(string key, string value)
        {
            if (key == null) return;
            key = fixString(key);
            key = trimKey(key);
            value = addQuotes(value);
            checkForDuplicate(key + "=", value);
            if (commandOptions == null)
                commandOptions = key + "=" + value;
            else
                commandOptions += " " + key + "=" + value;
        }

        public static void recordOpen(string path)
        {
            if (!OnRecord || path == null) return;
            path = fixPath(path);
            string s = _scriptMode ? "imp = IJ.openImage" : "open";
            bool openingLut = false;
            if (_scriptMode)
            {
                if (isTextOrTable(path))
                    s = "IJ.open";
                else if (path.EndsWith(".lut", StringComparison.OrdinalIgnoreCase))
                {
                    s = "lut = Opener.openLut";
                    openingLut = true;
                }
            }
            appendRecorded(s + "(\"" + path + "\");\n");
            ImagePlus imp = WindowManager.getCurrentImage();
            if (openingLut && imp != null && !imp.getTitle().EndsWith(".lut", StringComparison.OrdinalIgnoreCase))
                appendRecorded("imp.setLut(lut);\n");
        }

        public static void recordOption(string key)
        {
            if (key == null) return;
            if (commandOptions == null && key.Equals(" ", StringComparison.Ordinal))
            {
                commandOptions = " ";
            }
            else
            {
                key = trimKey(key);
                checkForDuplicate(" " + key, "");
                if (commandOptions == null || commandOptions == " ")
                    commandOptions = key;
                else
                    commandOptions += " " + key;
            }
        }

        private static void checkForDuplicate(string key, string value)
        {
            if (commandOptions != null && commandName != null &&
                commandOptions.IndexOf(key, StringComparison.Ordinal) != -1 &&
                (value.Equals("", StringComparison.Ordinal) || commandOptions.IndexOf(value, StringComparison.Ordinal) == -1))
            {
                if (key.EndsWith("=", StringComparison.Ordinal))
                    key = key.Substring(0, key.Length - 1);
                IJ.log("Recorder duplicate keyword: " + key + " in command " + commandName);
            }
        }

        private static string trimKey(string key)
        {
            int index = key.IndexOf(' ');
            if (index > -1) key = key.Substring(0, index);
            index = key.IndexOf(':');
            if (index > -1) key = key.Substring(0, index);
            return key.ToLower(CultureInfo.InvariantCulture);
        }

        /** Writes the current command and options to the Recorder window. */
        public static void saveCommand()
        {
            string? name = commandName;
            ImagePlus imp = WindowManager.getCurrentImage();
            if (name != null)
            {
                if (name.Equals("Duplicate Image...", StringComparison.Ordinal))
                    name = "Duplicate...";
                if (name.Equals("Make Binary", StringComparison.Ordinal) && imp != null && imp.getStackSize() == 1)
                {
                    name = "Convert to Mask";
                    commandOptions = null;
                }
                if (commandOptions == null && (name.Equals("Fill", StringComparison.Ordinal) || name.Equals("Clear", StringComparison.Ordinal) || name.Equals("Draw", StringComparison.Ordinal)))
                {
                    Roi roi = imp != null ? imp.getRoi() : null;
                    if (!(roi != null && roi is TextRoi) && (name.Equals("Fill", StringComparison.Ordinal) || name.Equals("Draw", StringComparison.Ordinal)))
                        commandOptions = "slice";
                }
                if (!fgColorSet && (name.Equals("Fill", StringComparison.Ordinal) || name.Equals("Draw", StringComparison.Ordinal)))
                    setForegroundColor(ToolBar.getForegroundColor());
                else if (!bgColorSet && (name.Equals("Clear", StringComparison.Ordinal) || name.Equals("Clear Outside", StringComparison.Ordinal)))
                    setBackgroundColor(ToolBar.getBackgroundColor());
                if (!bbSet && (name.Equals("Convert to Mask", StringComparison.Ordinal) || name.Equals("Erode", StringComparison.Ordinal)
                    || name.Equals("Dilate", StringComparison.Ordinal) || name.Equals("Skeletonize", StringComparison.Ordinal)))
                    setBlackBackground();
                if (name.Equals("Add Shortcut by Name... ", StringComparison.Ordinal))
                    name = "Add Shortcut... ";
                if (commandOptions != null)
                {
                    if (name.Equals("Open...", StringComparison.Ordinal) || name.Equals("URL...", StringComparison.Ordinal))
                    {
                        recordOpen(strip(commandOptions));
                    }
                    else if (name.Equals("TIFF Virtual Stack...", StringComparison.Ordinal) && _scriptMode)
                    {
                        appendRecorded("imp = IJ.openVirtual(\"" + strip(commandOptions) + "\");\n");
                    }
                    else if (isSaveAs())
                    {
                        if (name.EndsWith("...", StringComparison.Ordinal))
                            name = name.Substring(0, name.Length - 3);
                        if (name.Equals("Save", StringComparison.Ordinal))
                            name = "Tiff";
                        string path = strip(commandOptions);
                        string s = _scriptMode ? "IJ.saveAs(imp, " : "saveAs(";
                        appendRecorded(s + "\"" + name + "\", \"" + path + "\");\n");
                    }
                    else if (name.Equals("Image...", StringComparison.Ordinal))
                        appendNewImage(false);
                    else if (name.Equals("Hyperstack...", StringComparison.Ordinal) || name.Equals("New Hyperstack...", StringComparison.Ordinal))
                        appendNewImage(true);
                    else if (name.Equals("Set Slice...", StringComparison.Ordinal))
                        appendRecorded((_scriptMode ? "imp." : "") + "setSlice(" + strip(commandOptions) + ");\n");
                    else if (name.Equals("Rename...", StringComparison.Ordinal))
                        appendRecorded((_scriptMode ? "imp.setTitle" : "rename") + "(\"" + strip(commandOptions) + "\");\n");
                    else if (name.Equals("Wand Tool...", StringComparison.Ordinal))
                        appendRecorded("//run(\"" + name + "\", \"" + commandOptions + "\");\n");
                    else if (name.Equals("Results... ", StringComparison.Ordinal) && commandOptions.IndexOf(".txt", StringComparison.Ordinal) == -1)
                        appendRecorded((_scriptMode ? "IJ." : "") + "open(\"" + strip(commandOptions) + "\");\n");
                    else if (name.Equals("Results...", StringComparison.Ordinal) || name.Equals("Run...", StringComparison.Ordinal))
                        { }
                    else
                    {
                        if (name.Equals("Calibrate...", StringComparison.Ordinal))
                        {
                            if (commandOptions.StartsWith("function=None unit=[Gray Value]", StringComparison.Ordinal))
                                commandOptions = commandOptions.Substring(0, 13);
                            else if (commandOptions.StartsWith("function=None", StringComparison.Ordinal))
                            {
                                int index = commandOptions.IndexOf(" text1=", StringComparison.Ordinal);
                                if (index > 0) commandOptions = commandOptions.Substring(0, index);
                            }
                        }
                        string prefix = "run(";
                        if (_scriptMode)
                        {
                            bool addImp = _imageUpdated || (WindowManager.getCurrentImage() != null
                                && (name.Equals("Properties... ", StringComparison.Ordinal) || name.Equals("Fit Spline", StringComparison.Ordinal) || commandOptions.Contains("save=", StringComparison.Ordinal)));
                            if (commandOptions.Contains("open=", StringComparison.Ordinal))
                                addImp = false;
                            prefix = addImp ? "IJ.run(imp, " : "IJ.run(";
                        }
                        appendRecorded(prefix + "\"" + name + "\", \"" + commandOptions + "\");\n");
                    }
                }
                else
                {
                    Roi roi = imp != null ? imp.getRoi() : null;
                    if (name.Equals("Threshold...", StringComparison.Ordinal) || name.Equals("Fonts...", StringComparison.Ordinal)
                        || name.Equals("Brightness/Contrast...", StringComparison.Ordinal) || name.Equals("Channels Tool...", StringComparison.Ordinal))
                        appendRecorded((_scriptMode ? "//IJ." : "//") + "run(\"" + name + "\");\n");
                    else if (name.Equals("Start Animation [\\]", StringComparison.Ordinal))
                        appendRecorded("doCommand(\"Start Animation [\\\\]\");\n");
                    else if (name.Equals("Blobs", StringComparison.Ordinal))
                        appendRecorded("run(\"Blobs (25K)\");\n");
                    else if (name.Equals("Split Channels", StringComparison.Ordinal) && _scriptMode)
                        appendRecorded((javaMode() ? "ImagePlus[] " : "") + "channels = ChannelSplitter.split(imp);\n");
                    else if (name.Equals("Add to Manager", StringComparison.Ordinal) || name.Equals("Find Commands...", StringComparison.Ordinal)
                        || (_scriptMode && name.Equals("Create Mask", StringComparison.Ordinal)))
                        { }
                    else if (roi is TextRoi tr && (name.Equals("Draw", StringComparison.Ordinal) || name.Equals("Add Selection...", StringComparison.Ordinal)))
                        appendRecorded(tr.getMacroCode(name, imp));
                    else
                    {
                        if (IJ.altKeyDown() && (name.Equals("Open Next", StringComparison.Ordinal) || name.Equals("Plot Profile", StringComparison.Ordinal)))
                            appendRecorded("setKeyDown(\"alt\"); ");
                        if (_scriptMode)
                        {
                            bool addImp = _imageUpdated || (imp != null && (name.Equals("Select None", StringComparison.Ordinal)
                                || name.Equals("Draw", StringComparison.Ordinal) || name.Equals("Fit Spline", StringComparison.Ordinal) || name.Equals("Add Selection...", StringComparison.Ordinal)));
                            appendRecorded((addImp ? "IJ.run(imp, " : "IJ.run(") + "\"" + name + "\", \"\");\n");
                        }
                        else
                        {
                            appendRecorded("run(\"" + name + "\");\n");
                        }
                    }
                }
            }
            commandName = null;
            commandOptions = null;
            if (imageID != 0 && instance != null)
            {
                ImagePlus.removeImageListener(instance);
                imageID = 0;
            }
        }

        private static bool isTextOrTable(string path)
        {
            return path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".xls", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase);
        }

        private static bool isSaveAs()
        {
            return commandName == "Tiff..."
                || commandName == "Gif..."
                || commandName == "Jpeg..."
                || commandName == "Text Image..."
                || commandName == "ZIP..."
                || commandName == "Raw Data..."
                || commandName == "BMP..."
                || commandName == "PNG..."
                || commandName == "PGM..."
                || commandName == "FITS..."
                || commandName == "LUT..."
                || commandName == "Selection..."
                || commandName == "XY Coordinates..."
                || commandName == "Text... "
                || commandName == "Save";
        }

        private static void appendNewImage(bool hyperstack)
        {
            string options = (getCommandOptions() ?? "") + " ";
            string title = Macro.getValue(options, "name", "Untitled");
            string type = Macro.getValue(options, "type", "8-bit");
            string fill = Macro.getValue(options, "fill", "");
            if (!string.IsNullOrEmpty(fill))
                type = type + " " + fill.ToLowerInvariant();
            if (hyperstack)
            {
                string modeStr = Macro.getValue(options, "display", "");
                if (!string.IsNullOrEmpty(modeStr))
                    type = type + " " + modeStr.ToLowerInvariant() + "-mode";
                if (options.Contains(" label", StringComparison.Ordinal))
                    type = type + " label";
            }
            int width = (int)Tools.parseDouble(Macro.getValue(options, "width", "512"));
            int height = (int)Tools.parseDouble(Macro.getValue(options, "height", "512"));
            string d1 = ", " + (int)Tools.parseDouble(Macro.getValue(options, "slices", "1"));
            string d2 = "", d3 = "";
            if (hyperstack)
            {
                d1 = ", " + (int)Tools.parseDouble(Macro.getValue(options, "channels", "1"));
                d2 = ", " + (int)Tools.parseDouble(Macro.getValue(options, "slices", "1"));
                d3 = ", " + (int)Tools.parseDouble(Macro.getValue(options, "frames", "1"));
            }
            appendRecorded((_scriptMode ? "imp = IJ.createImage" : "newImage")
                + "(\"" + title + "\", \"" + type + "\", " + width + ", " + height + d1 + d2 + d3 + ");\n");
        }

        private static string strip(string value)
        {
            int index = value.IndexOf('=');
            if (index >= 0) value = value.Substring(index + 1);
            if (value.StartsWith("[", StringComparison.Ordinal))
            {
                int index2 = value.IndexOf(']');
                if (index2 == -1) index2 = value.Length;
                value = value.Substring(1, index2 - 1);
            }
            else
            {
                index = value.IndexOf(' ');
                if (index != -1) value = value.Substring(0, index);
            }
            return value;
        }

        private static string addQuotes(string? value)
        {
            value ??= "";
            if (value.IndexOf(' ') > -1)
                return "[" + value + "]";
            return value;
        }

        /** Used by GenericDialog to determine if any options have been recorded. */
        public static string? getCommandOptions() => commandOptions;

        /** Used by GenericDialog.notifyListeners() to clear the command options. */
        public static void resetCommandOptions() => commandOptions = null;

        /** Temporarily disables path recording. */
        public static void disablePathRecording() => _recordPath = false;

        public static bool scriptMode() => _scriptMode;

        private void setFileName()
        {
            if (mode?.SelectedItem is string name)
                setMode(name);
        }

        public void imageUpdated(ImagePlus imp)
        {
            if (imp != null && imp.getID() == imageID)
                _imageUpdated = true;
        }

        public void imageOpened(ImagePlus imp) { }
        public void imageClosed(ImagePlus imp) { }

        private void showHelp()
        {
            IJ.showMessage("Recorder",
                "Click \"Create\" to open recorded commands\nas a macro in an editor window.");
        }

        public override void close()
        {
            base.close();
            OnRecord = false;
            textArea = null;
            commandName = null;
            if (instance == this) instance = null;
        }

        public new string getText()
        {
            if (textArea != null)
                return textArea.Text;
            return headlessBuffer.ToString();
        }

        public Editor createMacro()
        {
            string name = fileName != null && !string.IsNullOrEmpty(fileName.Text) ? fileName.Text : defaultName;
            Editor ed = new Editor(name);
            ed.createMacro(name, getText());
            fgColorSet = bgColorSet = false;
            bbSet = false;
            return ed;
        }

        public static Recorder? getInstance() => instance;

        public static void setForegroundColor(Color c)
        {
            record("setForegroundColor", c.R, c.G, c.B);
            fgColorSet = true;
        }

        public static void setBackgroundColor(Color c)
        {
            record("setBackgroundColor", c.R, c.G, c.B);
            bgColorSet = true;
        }

        public static void setBlackBackground()
        {
            string bb = Prefs.blackBackground ? "true" : "false";
            if (_scriptMode)
                recordString("Prefs.blackBackground = " + bb + ";\n");
            else
                recordString("setOption(\"BlackBackground\", " + bb + ");\n");
            bbSet = true;
        }

        public override void run(string arg)
        {
            if (!Visible && IJ.GetInstance() != null)
                Show();
        }
    }
}
