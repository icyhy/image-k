using System;
using System.Collections;
using System.ComponentModel;
using ImageK.Gui;
using ImageK.IO;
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
			if (keyCode == Keys.Control|| keyCode == Keys.Shift)
				return;
			//todo:
			// char keyChar = e.getKeyChar();
			// int flags = e.getModifiers();
			// if (IJ.debugMode) IJ.log("keyPressed: code=" + keyCode + " (" + KeyEvent.getKeyText(keyCode)
			// 	+ "), char=\"" + keyChar + "\" (" + (int)keyChar + "), flags="
			// 	+ KeyEvent.getKeyModifiersText(flags));
			// bool shift = (flags & KeyEvent.SHIFT_MASK) != 0;
			// bool control = (flags & KeyEvent.CTRL_MASK) != 0;
			// bool alt = (flags & KeyEvent.ALT_MASK) != 0;
			// bool meta = (flags & KeyEvent.META_MASK) != 0;
			// if (keyCode == KeyEvent.VK_H && meta && IJ.isMacOSX())
			// 	return; // Allow macOS to run ImageJ>Hide ImageJ command
			// string cmd = null;
			// ImagePlus imp = WindowManager.getCurrentImage();
			// boolean isStack = (imp != null) && (imp.getStackSize() > 1);
			//
			// if (imp != null && !meta && ((keyChar >= 32 && keyChar <= 255) || keyChar == '\b' || keyChar == '\n'))
			// {
			// 	Roi roi = imp.getRoi();
			// 	if (roi != null && roi is TextRoi) {
			// 		if (imp.getOverlay() != null && (control || alt || meta)
			// 		&& (keyCode == KeyEvent.VK_BACK_SPACE || keyCode == KeyEvent.VK_DELETE))
			// 		{
			// 			if (deleteOverlayRoi(imp))
			// 				return;
			// 		}
			// 		if ((flags & KeyEvent.META_MASK) != 0 && IJ.isMacOSX())
			// 			return;
			// 		if (alt)
			// 		{
			// 			switch (keyChar)
			// 			{
			// 				case 'u': case 'm': keyChar = IJ.micronSymbol; break;
			// 				case 'A': keyChar = IJ.angstromSymbol; break;
			// 				default:
			// 			}
			// 		}
			// 		  ((TextRoi)roi).addChar(keyChar);
			// 		return;
			// 	}
			// }
			//
			// // Handle one character macro shortcuts
			// if (!control && !meta)
			// {
			// 	Hashtable macroShortcuts = Menus.getMacroShortcuts();
			// 	if (macroShortcuts.size() > 0)
			// 	{
			// 		if (shift)
			// 			cmd = (String)macroShortcuts.get(Integer.valueOf(keyCode + 200));
			// 		else
			// 			cmd = (String)macroShortcuts.get(Integer.valueOf(keyCode));
			// 		if (cmd != null)
			// 		{
			// 			commandName = cmd;
			// 			MacroInstaller.runMacroShortcut(cmd);
			// 			return;
			// 		}
			// 	}
			// }
			//
			// if (keyCode == KeyEvent.VK_SEPARATOR)
			// 	keyCode = KeyEvent.VK_DECIMAL;
			// boolean functionKey = keyCode >= KeyEvent.VK_F1 && keyCode <= KeyEvent.VK_F12;
			// boolean numPad = keyCode == KeyEvent.VK_DIVIDE || keyCode == KeyEvent.VK_MULTIPLY
			// 	|| keyCode == KeyEvent.VK_DECIMAL
			// 	|| (keyCode >= KeyEvent.VK_NUMPAD0 && keyCode <= KeyEvent.VK_NUMPAD9);
			// if ((!Prefs.requireControlKey || control || meta || functionKey || numPad) && keyChar != '+')
			// {
			// 	Hashtable shortcuts = Menus.getShortcuts();
			// 	if (shift && !functionKey)
			// 		cmd = (String)shortcuts.get(Integer.valueOf(keyCode + 200));
			// 	else
			// 		cmd = (String)shortcuts.get(Integer.valueOf(keyCode));
			// }
			//
			// if (cmd == null)
			// {
			// 	switch (keyChar)
			// 	{
			// 		case '<': case ',': if (isStack) cmd = "Previous Slice [<]"; break;
			// 		case '>': case '.': case ';': if (isStack) cmd = "Next Slice [>]"; break;
			// 		case '+': case '=': cmd = "In [+]"; break;
			// 		case '-': cmd = "Out [-]"; break;
			// 		case '/': cmd = "Reslice [/]..."; break;
			// 		default:
			// 	}
			// }
			//
			// if (cmd == null)
			// {
			// 	switch (keyCode)
			// 	{
			// 		case KeyEvent.VK_TAB: WindowManager.putBehind(); return;
			// 		case KeyEvent.VK_BACK_SPACE:
			// 		case KeyEvent.VK_DELETE:
			// 			if (!(shift || control || alt || meta))
			// 			{
			// 				if (deleteOverlayRoi(imp))
			// 					return;
			// 				if (imp != null && imp.getOverlay() != null && imp == GelAnalyzer.getGelImage())
			// 					return;
			// 				cmd = "Clear";
			// 				hotkey = true;
			// 			}
			// 			break;
			// 		//case KeyEvent.VK_BACK_SLASH: cmd=IJ.altKeyDown()?"Animation Options...":"Start Animation"; break;
			// 		case KeyEvent.VK_EQUALS: cmd = "In [+]"; break;
			// 		case KeyEvent.VK_MINUS: cmd = "Out [-]"; break;
			// 		case KeyEvent.VK_SLASH: case 0xbf: cmd = "Reslice [/]..."; break;
			// 		case KeyEvent.VK_COMMA: case 0xbc: if (isStack) cmd = "Previous Slice [<]"; break;
			// 		case KeyEvent.VK_PERIOD: case 0xbe: if (isStack) cmd = "Next Slice [>]"; break;
			// 		case KeyEvent.VK_LEFT:
			// 		case KeyEvent.VK_RIGHT:
			// 		case KeyEvent.VK_UP:
			// 		case KeyEvent.VK_DOWN: // arrow keys
			// 			if (imp == null) return;
			// 			Roi roi = imp.getRoi();
			// 			if (shift && imp == Orthogonal_Views.getImage())
			// 				return;
			// 			if (IJ.isMacOSX() && IJ.isJava18())
			// 			{
			// 				RoiManager rm = RoiManager.getInstance();
			// 				boolean rmActive = rm != null && rm == WindowManager.getActiveWindow();
			// 				if (rmActive && (keyCode == KeyEvent.VK_DOWN || keyCode == KeyEvent.VK_UP))
			// 					rm.repaint();
			// 			}
			// 			boolean stackKey = imp.getStackSize() > 1 && (roi == null || shift);
			// 			boolean zoomKey = roi == null || shift || control;
			// 			if (stackKey && keyCode == KeyEvent.VK_RIGHT)
			// 				cmd = "Next Slice [>]";
			// 			else if (stackKey && keyCode == KeyEvent.VK_LEFT)
			// 				cmd = "Previous Slice [<]";
			// 			else if (zoomKey && keyCode == KeyEvent.VK_DOWN && !ignoreArrowKeys(imp) && Toolbar.getToolId() < Toolbar.SPARE6)
			// 				cmd = "Out [-]";
			// 			else if (zoomKey && keyCode == KeyEvent.VK_UP && !ignoreArrowKeys(imp) && Toolbar.getToolId() < Toolbar.SPARE6)
			// 				cmd = "In [+]";
			// 			else if (roi != null)
			// 			{
			// 				if ((flags & KeyEvent.ALT_MASK) != 0 || (flags & KeyEvent.CTRL_MASK) != 0)
			// 					roi.nudgeCorner(keyCode);
			// 				else
			// 					roi.nudge(keyCode);
			// 				return;
			// 			}
			// 			break;
			// 		case KeyEvent.VK_ESCAPE:
			// 			abortPluginOrMacro(imp);
			// 			return;
			// 		case KeyEvent.VK_ENTER: WindowManager.toFront(this); return;
			// 		default: break;
			// 	}
			// }
			//
			// if (cmd != null && !cmd.Equals(""))
			// {
			// 	commandName = cmd;
			// 	if (!control && !meta && (cmd.equals("Fill") || cmd.equals("Draw")))
			// 		hotkey = true;
			// 	if (cmd.charAt(0) == MacroInstaller.commandPrefix)
			// 		MacroInstaller.runMacroShortcut(cmd);
			// 	else
			// 	{
			// 		doCommand(cmd);
			// 		keyPressedTime = System.currentTimeMillis();
			// 		lastKeyCommand = cmd;
			// 	}
			// }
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
            //todo:
            // win = WindowManager.getWindow("Threshold");
            // if (win!=null)
            //     Prefs.saveLocation(ThresholdAdjuster.LOC_KEY, win.Location);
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