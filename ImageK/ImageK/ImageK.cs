using System;
using System.Collections;
using System.ComponentModel;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Plugin;
using ImageK.Plugin.Frame;
using ImageK.Text;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using ToolBar = ImageK.Gui.ToolBar;

namespace ImageK
{
    public partial class ImageK : Form
    {
        public const string VERSION = "1.53v";
        public const string BUILD = "15";

        public static Color backgroundColor = Color.FromArgb(237, 237, 237);

        /** SansSerif, 12-point, plain font. */
        public static Font SansSerif12 = new Font("SansSerif", 12, FontStyle.Regular);
        /** SansSerif, 14-point, plain font. */
        public static Font SansSerif14 = new Font("SansSerif", 14, FontStyle.Regular);
        /** Address of socket where Image accepts commands */
        public const int DEFAULT_PORT = 57294;

        /** Run as normal application. */
        public const int STANDALONE = 0;

        /** Run embedded in another application. */
        public const int EMBEDDED = 1;

        /** Run embedded and invisible in another application. */
        public const int NO_SHOW = 2;

        /** Run as the ImageJ application. */
        public const int IMAGEJ_APP = 3;

        /** Run ImageJ in debug mode. */
        public const int DEBUG = 256;

        private const string IJ_X="ij.x",IJ_Y="ij.y";
        private static int port = DEFAULT_PORT;
        private static String[] arguments;
		private Gui.ProgressBar progressBar;

        // private JLabel statusLine;
        private bool firstTime = true;
        // private java.applet.Applet applet; // null if not running as an applet
        private object applet = null;
        // private Vector classes = new Vector();
        private bool exitWhenQuitting;

        private bool _quitting;
        private bool quitMacro;
        private long keyPressedTime, actionPerformedTime;
        private string lastKeyCommand;
        private bool embedded;
        private bool windowClosed;
        private static string commandName;
        private static bool batchMode;

        public bool hotkey;


        private ToolBar toolbar;
        public ImageK()
        {
            InitializeComponent();
            this.KeyDown += OnKeyPress;

            toolbar = new ToolBar();
            Controls.Add(toolbar);
            progressBar = new Gui.ProgressBar();
            progressBar.Alignment = ToolStripItemAlignment.Right;
            progressBar.Width = 100;
            MainStatusStrip.Items.Add(progressBar);
            MainStatusStrip.LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            AllowDrop = true;
            new DragAndDrop().attachDropTarget(this);
        }

        public static int getPort() => port;
        public static void setPort(int p) => port = p;
        public static string[]? getArgs() => arguments;
        public static void setArgs(string[]? args) => arguments = args;
        public static string? getCommandName() => commandName;
        public static bool isBatchMode() => batchMode;
        public StatusStrip getStatusBar() => MainStatusStrip;
        public ToolBar getToolBar() => toolbar;

        public void doCommand(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            commandName = name;
            new Executer(name, null);
        }


        public void showStatus(string s)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() =>
                {
                    statusLine.Text = s;
				}));
            }
            else
            {
                statusLine.Text = s;
			}
            
        }

        public Gui.ProgressBar getProgressBar()
        {
            return progressBar;
        }

        public String getInfo()
        {
            return version()+System.Runtime.InteropServices.RuntimeInformation.OSDescription+" "+System.Environment.OSVersion+"; "+IJ.freeMemory();
        }

        private String version()
        {
            return "ImageJ "+VERSION+BUILD + "; "+".NET "+Environment.Version+(IJ.is64Bit() ? " [64-bit]; " : " [32-bit]; ");
        }

        public void OnMenuItemClicked(object? sender, EventArgs eventArgs)
        {
            if (sender is ToolStripMenuItem item)
            {
                string cmd = item.Text;
                // Form frame = WindowManager.getFrontWindow();
                // if (frame != null && (frame instanceof Fitter)) {
                //     ((Fitter)frame).actionPerformed(e);
                //     return;
                // }
                commandName = cmd;
                ImagePlus imp = null;
                if (item.OwnerItem == Menus.getOpenRecentMenu())
                {
                    new RecentOpener(cmd); // open image in separate thread
                    return;
                }
                // else if (item.getParent() == Menus.getPopupMenu())
                // {
                //     Object parent = Menus.getPopupMenu().getParent();
                //     if (parent instanceof ImageCanvas)
                //     imp = ((ImageCanvas)parent).getImage();
                // }
                // int flags = e.getModifiers();
                // hotkey = false;
                // actionPerformedTime = System.currentTimeMillis();
                // long ellapsedTime = actionPerformedTime - keyPressedTime;
                // if (cmd != null && (ellapsedTime >= 200L || !cmd.Equals(lastKeyCommand)))
                // {
                //     if ((flags & Event.ALT_MASK) != 0)
                //         IJ.setKeyDown(KeyEvent.VK_ALT);
                //     if ((flags & Event.SHIFT_MASK) != 0)
                //         IJ.setKeyDown(KeyEvent.VK_SHIFT);
                    new Executer(cmd, imp);
                // }
                // lastKeyCommand = null;
                // if (IJ.debugMode) IJ.log("actionPerformed: time=" + ellapsedTime + ", " + e);
			}
        }
        public void OnKeyPress(object? sender, KeyEventArgs e)
        {
            if (e.Handled)
                return;
            Keys keyCode = e.KeyCode;
            IJ.setKeyDown(keyCode);
            hotkey = false;
            if (keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey || keyCode == Keys.Menu)
                return;
            char keyChar = keyCodeToChar(keyCode, e.Shift);
            handleKeyCommand(keyCode, e.Shift, e.Control, e.Alt, keyChar, execute: true);
        }

        private static char keyCodeToChar(Keys keyCode, bool shift)
        {
            if (keyCode >= Keys.A && keyCode <= Keys.Z)
            {
                char c = (char)('a' + (keyCode - Keys.A));
                return shift ? char.ToUpperInvariant(c) : c;
            }
            if (keyCode >= Keys.D0 && keyCode <= Keys.D9 && !shift)
                return (char)('0' + (keyCode - Keys.D0));
            return keyCode switch
            {
                Keys.Oemplus => shift ? '+' : '=',
                Keys.Add => '+',
                Keys.OemMinus or Keys.Subtract => '-',
                Keys.Oemcomma => shift ? '<' : ',',
                Keys.OemPeriod => shift ? '>' : '.',
                Keys.OemQuestion or Keys.Divide => '/',
                Keys.Back => '\b',
                Keys.Return => '\n',
                Keys.Space => ' ',
                _ => '\0'
            };
        }

        public string? handleKeyCommand(Keys keyCode, bool shift, bool control, bool alt, char keyChar = '\0', bool execute = true)
        {
            string? cmd = null;
            ImagePlus imp = WindowManager.getCurrentImage();
            bool isStack = imp != null && imp.getStackSize() > 1;

            if (imp != null && ((keyChar >= 32 && keyChar <= 255) || keyChar == '\b' || keyChar == '\n'))
            {
                Roi roi = imp.getRoi();
                if (roi is TextRoi tr)
                {
                    if (imp.getOverlay() != null && (control || alt) && (keyCode == Keys.Back || keyCode == Keys.Delete))
                    {
                        if (execute && deleteOverlayRoi(imp))
                            return null;
                    }
                    char ch = keyChar;
                    if (alt)
                    {
                        ch = ch switch
                        {
                            'u' or 'm' => IJ.micronSymbol,
                            'A' => IJ.angstromSymbol,
                            _ => ch
                        };
                    }
                    if (execute) tr.addChar(ch);
                    return null;
                }
            }

            if (!control)
            {
                var macroShortcuts = Menus.getMacroShortcuts();
                Keys lookup = shift ? (Keys)((int)keyCode + 200) : keyCode;
                if (macroShortcuts != null && macroShortcuts.TryGetValue(lookup, out string? macroCmd) && macroCmd != null)
                {
                    commandName = macroCmd;
                    if (execute) MacroInstaller.runMacroCommand(macroCmd);
                    return macroCmd;
                }
            }

            if (keyCode == Keys.Separator)
                keyCode = Keys.Decimal;
            bool functionKey = keyCode >= Keys.F1 && keyCode <= Keys.F12;
            bool numPad = keyCode == Keys.Divide || keyCode == Keys.Multiply || keyCode == Keys.Decimal
                || (keyCode >= Keys.NumPad0 && keyCode <= Keys.NumPad9);
            if ((!Prefs.requireControlKey || control || functionKey || numPad) && keyChar != '+')
            {
                var shortcuts = Menus.getShortcuts();
                Keys lookup = (shift && !functionKey) ? (Keys)((int)keyCode + 200) : keyCode;
                if (shortcuts != null && shortcuts.TryGetValue(lookup, out string? sc))
                    cmd = sc;
            }

            if (cmd == null)
            {
                cmd = keyChar switch
                {
                    '<' or ',' => isStack ? "Previous Slice [<]" : null,
                    '>' or '.' or ';' => isStack ? "Next Slice [>]" : null,
                    '+' or '=' => "In [+]",
                    '-' => "Out [-]",
                    '/' => "Reslice [/]...",
                    _ => null
                };
            }

            if (cmd == null)
            {
                switch (keyCode)
                {
                    case Keys.Tab:
                        if (execute) WindowManager.putBehind();
                        return "Window/Put Behind";
                    case Keys.Back:
                    case Keys.Delete:
                        if (!(shift || control || alt))
                        {
                            if (execute && imp != null && deleteOverlayRoi(imp))
                                return null;
                            if (imp != null && imp.getOverlay() != null && imp == GelAnalyzer.getGelImage())
                                return null;
                            cmd = "Clear";
                            hotkey = true;
                        }
                        break;
                    case Keys.Oemplus: cmd = "In [+]"; break;
                    case Keys.OemMinus: cmd = "Out [-]"; break;
                    case Keys.OemQuestion: case Keys.Divide: cmd = "Reslice [/]..."; break;
                    case Keys.Oemcomma: if (isStack) cmd = "Previous Slice [<]"; break;
                    case Keys.OemPeriod: if (isStack) cmd = "Next Slice [>]"; break;
                    case Keys.Left:
                    case Keys.Right:
                    case Keys.Up:
                    case Keys.Down:
                        if (imp == null) return null;
                        Roi roi = imp.getRoi();
                        if (shift && imp == Orthogonal_Views.getImage())
                            return null;
                        bool stackKey = imp.getStackSize() > 1 && (roi == null || shift);
                        bool zoomKey = roi == null || shift || control;
                        if (stackKey && keyCode == Keys.Right)
                            cmd = "Next Slice [>]";
                        else if (stackKey && keyCode == Keys.Left)
                            cmd = "Previous Slice [<]";
                        else if (zoomKey && keyCode == Keys.Down && ToolBar.getToolId() < ToolBar.SPARE6)
                            cmd = "Out [-]";
                        else if (zoomKey && keyCode == Keys.Up && ToolBar.getToolId() < ToolBar.SPARE6)
                            cmd = "In [+]";
                        else if (roi != null)
                        {
                            if (execute)
                            {
                                if (alt || control)
                                    roi.nudgeCorner(keyCode);
                                else
                                    roi.nudge(keyCode);
                            }
                            return "Roi.nudge";
                        }
                        break;
                    case Keys.Escape:
                        if (execute) abortPluginOrMacro(imp);
                        return "Escape";
                    case Keys.Return:
                        if (execute && !IsDisposed) BringToFront();
                        return "Enter";
                }
            }

            if (!string.IsNullOrEmpty(cmd))
            {
                commandName = cmd;
                if (execute)
                {
                    if (!control && (cmd.Equals("Fill") || cmd.Equals("Draw")))
                        hotkey = true;
                    if (cmd[0] == MacroInstaller.commandPrefix)
                        MacroInstaller.runMacroCommand(cmd);
                    else
                    {
                        doCommand(cmd);
                        keyPressedTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        lastKeyCommand = cmd;
                    }
                }
            }
            return cmd;
        }

        private static bool deleteOverlayRoi(ImagePlus? imp)
        {
            Overlay? ov = imp?.getOverlay();
            if (ov == null) return false;
            Roi? roi = imp?.getRoi();
            if (roi != null && ov.contains(roi))
            {
                ov.remove(roi);
                imp!.deleteRoi();
                return true;
            }
            return false;
        }

        private static void abortPluginOrMacro(ImagePlus? imp)
        {
            if (imp != null)
                WindowManager.setCurrentWindow(imp.getWindow());
            IJ.setKeyDown(Keys.Escape);
            Interpreter.abort();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
			//todo:
            // if (Executer.getListenerCount()>0)
            //     doCommand("Quit");
            // else
            {
                quit();
                windowClosed = true;
            }
        }

        /** Called by ImageJ when the user selects Quit. */
        public void quit()
        {
            quitMacro = IJ.MacroRunning();
            run();
            //可以不启动一个线程来处理关闭事项，否则跨线程调用和释放会有些问题
            // Thread thread = new Thread(run)
            // {
            //     Name = "Quit"
            // };
            // thread.Priority = ThreadPriority.Normal;
            // thread.Start();
            IJ.wait(10);
        }

        /** Returns true if ImageJ is exiting. */
        public bool quitting()
        {
            return _quitting;
        }

        /** Returns true if ImageJ is quitting as a result of a run("Quit") macro call. */
        public bool quittingViaMacro()
        {
            return _quitting && quitMacro;
        }

        /** Called once when ImageJ quits. */
        public void savePreferences(Dictionary<string,string> prefs)
        {
            Point loc = Location;
            prefs[IJ_X] = loc.X.ToString();
            prefs[IJ_Y] = loc.Y.ToString();
        }

        /** Quit using a separate thread, hopefully avoiding thread deadlocks. */
        public void run()
        {
            _quitting = true;
            bool changes = false;
            int[] wList = WindowManager.getIDList();
            if (wList!=null)
            {
                for (int i = 0; i<wList.Length; i++)
                {
                    ImagePlus imp = WindowManager.getImage(wList[i]);
                    if (imp!=null && imp.changes==true)
                    {
                        changes = true;
                        break;
                    }
                }
            }
            Form[] frames = WindowManager.getNonImageWindows();
            if (frames!=null)
            {
                for (int i = 0; i<frames.Length; i++)
                {
                    if (frames[i]!=null && (frames[i] is Editor)) {
                        if (((Editor)frames[i]).fileChanged())
                        {
                            changes = true;
                            break;
                        }
                    }
                }
            }
            if (windowClosed && !changes && Menus.window.DropDownItems.Count>Menus.WINDOW_MENU_ITEMS && !(IJ.MacroRunning()&&WindowManager.getImageCount()==0)) {
                GenericDialog gd = new GenericDialog("ImageJ", this);
                gd.addMessage("Are you sure you want to quit ImageJ?");
                gd.showDialog();
                _quitting = !gd.wasCanceled();
                windowClosed = false;
            }
            if (!_quitting)
                return;
            if (!WindowManager.closeAllWindows()) {
                _quitting = false;
                return;
            }
            if (applet==null)
            {
                saveWindowLocations();
                Prefs.set(ImageWindow.LOC_KEY, null); // don't save image window location
                Prefs.savePreferences();
            }
            IJ.Cleanup();
            if (!IsDisposed)
            {
                if (InvokeRequired)
                {
                    Invoke(Dispose);
                }
                else
                {
                    Dispose();
                }
            }

            if (exitWhenQuitting)
                Environment.Exit(0);
        }

        void saveWindowLocations()
        {
            Form win = WindowManager.getWindow("B&C");
            if (win!=null)
                Prefs.saveLocation(ContrastAdjuster.LOC_KEY, win.Location);
            win = WindowManager.getWindow("Threshold");
            if (win != null)
                Prefs.saveLocation(ThresholdAdjuster.LOC_KEY, win.Location);
            win = WindowManager.getWindow("Results");
            if (win!=null)
            {
                Prefs.saveLocation(TextWindow.LOC_KEY, win.Location);
                Size d = win.Size;
                Prefs.set(TextWindow.WIDTH_KEY, d.Width);
                Prefs.set(TextWindow.HEIGHT_KEY, d.Height);
            }
            win = WindowManager.getWindow("Log");
            if (win!=null)
            {
                Prefs.saveLocation(TextWindow.LOG_LOC_KEY, win.Location);
                Size d = win.Size;
                Prefs.set(TextWindow.LOG_WIDTH_KEY, d.Width);
                Prefs.set(TextWindow.LOG_HEIGHT_KEY, d.Height);
            }
            win = WindowManager.getWindow("ROI Manager");
            if (win!=null)
                Prefs.saveLocation(RoiManager.LOC_KEY, win.Location);
        }
    }
}