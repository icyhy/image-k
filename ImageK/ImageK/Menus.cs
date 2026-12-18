#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/9 18:49:49
 * 版本：V1.0.0
 * 描述：
 *
 * ----------------------------------------------------------------
 * 修改人：
 * 时间：
 * 修改说明：
 *
 * 版本：V1.0.1
 *----------------------------------------------------------------*/
#endregion << 版 本 注 释 >>

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms.VisualStyles;
using ImageK.Gui;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace ImageK
{
    /// <summary>
    /// This class installs and updates ImageJ's menus. Note that menu labels,
    /// even in submenus, must be unique.This is because ImageJ uses a single
    /// hash table for all menu labels.If you look closely, you will see that
    /// File->Import->Text Image...and File->Save As->Text Image... do not use
    /// the same label.One of the labels has an extra space.
    /// </summary>
    public class Menus
    {
        public static char PLUGINS_MENU = 'p';
        public static char IMPORT_MENU = 'i';
        public static char SAVE_AS_MENU = 's';
        public static char SHORTCUTS_MENU = 'h'; // 'h'=hotkey
        public static char ABOUT_MENU = 'a';
        public static char FILTERS_MENU = 'f';
        public static char TOOLS_MENU = 't';
        public static char UTILITIES_MENU = 'u';

        public static int WINDOW_MENU_ITEMS = 6; // fixed items at top of Window menu

        public static int NORMAL_RETURN = 0;
        public static int COMMAND_IN_USE = -1;
        public static int INVALID_SHORTCUT = -2;
        public static int SHORTCUT_IN_USE = -3;
        public static int NOT_INSTALLED = -4;
        public static int COMMAND_NOT_FOUND = -5;

        public static int MAX_OPEN_RECENT_ITEMS = 15;

        private static Menus instance;
        private static MenuStrip mbar;

        private static ToolStripMenuItem gray8Item, gray16Item, gray32Item,
            color256Item, colorRGBItem, RGBStackItem, HSBStackItem, LabStackItem, HSB32Item;

        private static ImageK ij;

        private static string ImageJPath, pluginsPath, macrosPath;

        private static Dictionary<string, object> menus;
        private static Dictionary<string, object> menuSeparators;
        private static ToolStripMenuItem pluginsMenu, saveAsMenu, shortcutsMenu, utilitiesMenu, macrosMenu;
        public static ToolStripMenuItem window, openRecentMenu;
        private static Dictionary<string, object> _pluginsTable;
        private static int nPlugins, nMacros;
        private static Dictionary<Keys,string> shortcuts;

        private static Dictionary<Keys, string> macroShortcuts;
        private static ArrayList pluginsPrefs; // commands saved in IJ_Prefs
        static int windowMenuItems2; // non-image windows listed in Window menu + separator
        private string error;
        private string jarError;
        private string pluginError;
        private bool isJarErrorHeading;
        private static bool installingJars, duplicateCommand;
        private static ArrayList jarFiles;  // JAR files in plugins folder with "_" in their name
        private Hashtable menuEntry2jarFile = new Hashtable();
        private static ArrayList macroFiles;  // Macros and scripts in the plugins folder
        private static int userPluginsIndex; // First user plugin or submenu in Plugins menu
        private static bool addSorted;

        private static int defaultFontSize = IJ.IsWindows() ? 15 : 0;
        private static int fontSize;
        private static double scale = 1.0;
        private static Font cachedFont;

        static bool jnlp; // true when using Java WebStart
        public static int setMenuBarCount;

        

        public Menus(ImageK ijInstance)
        {
            ij = ijInstance;
            string title = ij != null ? ij.Text : null;
            instance = this;
            fontSize = Prefs.getInt(Prefs.MENU_SIZE, defaultFontSize);
        }

        public string addMenuBar()
        {
            if (Prefs.getString("new01") == null)
                Prefs.load(ij);
            mbar = null;
            menus = new Dictionary<string, object>();
            _pluginsTable = new Dictionary<string, object>();
            shortcuts = new Dictionary<Keys, string>();

            ToolStripMenuItem file = getMenu("File");
            getMenu("File>New", true);

            addPlugInItem(file, "Open...", "ImageK.Plugin.Commands(\"open\")", Keys.O, false);
            addPlugInItem(file, "Open Next", "ImageK.Plugin.NextImageOpener", Keys.O, true);
            addOpenRecentSubMenu(file);
            getMenu("File>Import", true);
            file.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(file, "Close", "ImageK.Plugin.Commands(\"close\")", Keys.W, false);
            addPlugInItem(file, "Close All", "ImageK.Plugin.Commands(\"close-all\")", Keys.W, true);
            addPlugInItem(file, "Save", "ImageK.Plugin.Commands(\"save\")", Keys.S, false);
            saveAsMenu = getMenu("File>Save As", true);

            ToolStripMenuItem edit = getMenu("Edit");
            addPlugInItem(edit, "Undo", "ImageK.Plugin.Commands(\"undo\")", Keys.Z, false);
            edit.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(edit, "Cut", "ImageK.Plugin.Clipboard(\"cut\")", Keys.X, false);
            addPlugInItem(edit, "Copy", "ImageK.Plugin.Clipboard(\"copy\")", Keys.C, false);
            addPlugInItem(edit, "Paste", "ImageK.Plugin.Clipboard(\"paste\")", Keys.V, false);
            addPlugInItem(edit, "Paste Control...", "ImageK.Plugin.Frame.PasteController", 0, false);

            edit.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(edit, "Clear", "ImageK.Plugin.Filter.Filler(\"clear\")", 0, false);
            addPlugInItem(edit, "Clear Outside", "ImageK.Plugin.Filter.Filler(\"outside\")", 0, false);
            addPlugInItem(edit, "Fill", "ImageK.Plugin.Filter.Filler(\"fill\")", Keys.F, false);
            addPlugInItem(edit, "Draw", "ImageK.Plugin.Filter.Filler(\"draw\")", Keys.D, false);
            addPlugInItem(edit, "Invert", "ImageK.Plugin.Filter.Filters(\"invert\")", Keys.I, true);
            edit.DropDownItems.Add(new ToolStripSeparator());
            getMenu("Edit>Selection", true);
            ToolStripMenuItem optionsMenu = getMenu("Edit>Options", true);

            ToolStripMenuItem image = getMenu("Image");
            ToolStripMenuItem imageType = getMenu("Image>Type");
            gray8Item = addCheckboxItem(imageType, "8-bit", "ImageK.Plugin.Converter(\"8-bit\")");
            gray16Item = addCheckboxItem(imageType, "16-bit", "ImageK.Plugin.Converter(\"16-bit\")");
            gray32Item = addCheckboxItem(imageType, "32-bit", "ImageK.Plugin.Converter(\"32-bit\")");
            color256Item = addCheckboxItem(imageType, "8-bit Color", "ImageK.Plugin.Converter(\"8-bit Color\")");
            colorRGBItem = addCheckboxItem(imageType, "RGB Color", "ImageK.Plugin.Converter(\"RGB Color\")");
            imageType.DropDownItems.Add(new ToolStripSeparator());
            RGBStackItem = addCheckboxItem(imageType, "RGB Stack", "ImageK.Plugin.Converter(\"RGB Stack\")");
            HSBStackItem = addCheckboxItem(imageType, "HSB Stack", "ImageK.Plugin.Converter(\"HSB Stack\")");
            HSB32Item = addCheckboxItem(imageType, "HSB (32-bit)", "ImageK.Plugin.Converter(\"HSB (32-bit)\")");
            LabStackItem = addCheckboxItem(imageType, "Lab Stack", "ImageK.Plugin.Converter(\"Lab Stack\")");
            image.DropDownItems.Add(new ToolStripSeparator());

            getMenu("Image>Adjust", true);
            addPlugInItem(image, "Show Info...", "ImageK.Plugin.ImageInfo", Keys.I, false);
            addPlugInItem(image, "Properties...", "ImageK.Plugin.Filter.ImageProperties", Keys.P, true);

            getMenu("Image>Color", true);
            getMenu("Image>Stacks", true);
            ToolStripMenuItem stacksMenu = getMenu("Image>Stacks");
            addPlugInItem(stacksMenu, "Plot XY Profile", "ImageK.Plugin.StackPlotter", 0, false);
            addPlugInItem(stacksMenu, "Set Label...", "ImageK.Plugin.SimpleCommands(\"set\")", 0, false);
            addPlugInItem(stacksMenu, "Remove Slice Labels", "ImageK.Plugin.SimpleCommands(\"remove\")", 0, false);
            ToolStripMenuItem stacksTools = getMenu("Image>Stacks>Tools");
            addPlugInItem(stacksTools, "Combine...", "ImageK.Plugin.StackCombiner", 0, false);
            addPlugInItem(stacksTools, "Concatenate...", "ImageK.Plugin.Concatenator", 0, false);
            addPlugInItem(stacksTools, "Reduce...", "ImageK.Plugin.StackReducer", 0, false);
            addPlugInItem(stacksTools, "Make Substack...", "ImageK.Plugin.SubstackMaker", 0, false);
            addPlugInItem(stacksTools, "Grouped Z Project...", "ImageK.Plugin.GroupedZProjector", 0, false);
            addPlugInItem(stacksTools, "Insert...", "ImageK.Plugin.StackInserter", 0, false);
            addPlugInItem(stacksTools, "Montage to Stack...", "ImageK.Plugin.StackMaker", 0, false);

            ToolStripMenuItem hyperstacks = getMenu("Image>Hyperstacks");
            addPlugInItem(hyperstacks, "New Hyperstack...", "ImageK.Plugin.HyperStackMaker", 0, false);
            addPlugInItem(hyperstacks, "Stack to Hyperstack...", "ImageK.Plugin.HyperStackConverter(\"stacktohs\")", 0, false);
            addPlugInItem(hyperstacks, "Hyperstack to Stack", "ImageK.Plugin.HyperStackConverter(\"hstostack\")", 0, false);
            addPlugInItem(hyperstacks, "Reduce Dimensionality...", "ImageK.Plugin.HyperStackReducer", 0, false);
            image.DropDownItems.Add(new ToolStripSeparator());

            addPlugInItem(image, "Crop", "ImageK.Plugin.Resizer(\"crop\")", Keys.X, true);
            addPlugInItem(image, "Duplicate...", "ImageK.Plugin.Duplicator", Keys.D, true);
            addPlugInItem(image, "Rename...", "ImageK.Plugin.SimpleCommands(\"rename\")", 0, false);
            addPlugInItem(image, "Scale...", "ImageK.Plugin.Scaler", Keys.E, false);

            getMenu("Image>Transform", true);
            ToolStripMenuItem zoomMenu = getMenu("Image>Zoom");
            addPlugInItem(zoomMenu, "In [+]", "ImageK.Plugin.Zoom(\"in\")", 0, false);
            addPlugInItem(zoomMenu, "Out [-]", "ImageK.Plugin.Zoom(\"out\")", 0, false);
            addPlugInItem(zoomMenu, "Original Scale", "ImageK.Plugin.Zoom(\"orig\")", 0, false);
            addPlugInItem(zoomMenu, "View 100%", "ImageK.Plugin.Zoom(\"100%\")", 0, false);
            addPlugInItem(zoomMenu, "To Selection", "ImageK.Plugin.Zoom(\"to\")", 0, false);
            addPlugInItem(zoomMenu, "Set...", "ImageK.Plugin.Zoom(\"set\")", 0, false);
            addPlugInItem(zoomMenu, "Maximize", "ImageK.Plugin.Zoom(\"max\")", 0, false);
            addPlugInItem(zoomMenu, "Scale to Fit", "ImageK.Plugin.Zoom(\"scale\")", 0, false);

            ToolStripMenuItem overlayMenu = getMenu("Image>Overlay");
            addPlugInItem(overlayMenu, "Add Selection...", "ImageK.Plugin.OverlayCommands(\"add\")", Keys.B, false);
            addPlugInItem(overlayMenu, "Add Image...", "ImageK.Plugin.OverlayCommands(\"image\")", 0, false);
            addPlugInItem(overlayMenu, "Hide Overlay", "ImageK.Plugin.OverlayCommands(\"hide\")", Keys.B, true);
            addPlugInItem(overlayMenu, "Show Overlay", "ImageK.Plugin.OverlayCommands(\"show\")", 0, false);
            addPlugInItem(overlayMenu, "Remove Overlay", "ImageK.Plugin.OverlayCommands(\"remove\")", 0, false);
            addPlugInItem(overlayMenu, "Flatten", "ImageK.Plugin.OverlayCommands(\"flatten\")", Keys.F, true);
            addPlugInItem(overlayMenu, "From ROI Manager", "ImageK.Plugin.OverlayCommands(\"from\")", 0, false);
            addPlugInItem(overlayMenu, "To ROI Manager", "ImageK.Plugin.OverlayCommands(\"to\")", 0, false);
            overlayMenu.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(overlayMenu, "Labels...", "ImageK.Plugin.OverlayLabels", 0, false);
            addPlugInItem(overlayMenu, "Overlay Options...", "ImageK.Plugin.OverlayCommands(\"options\")", 0, false);
            addPlugInItem(overlayMenu, "List Elements", "ImageK.Plugin.OverlayCommands(\"list\")", 0, false);
            addPlugInItem(overlayMenu, "Measure Overlay", "ImageK.Plugin.OverlayCommands(\"measure\")", 0, false);

            image.DropDownItems.Add(new ToolStripSeparator());
            getMenu("Image>Lookup Tables", true);

            ToolStripMenuItem process = getMenu("Process");
            addPlugInItem(process, "Smooth", "ImageK.Plugin.Filter.Filters(\"smooth\")", Keys.S, true);
            addPlugInItem(process, "Sharpen", "ImageK.Plugin.Filter.Filters(\"sharpen\")", 0, false);
            addPlugInItem(process, "Find Edges", "ImageK.Plugin.Filter.Filters(\"edge\")", 0, false);
            addPlugInItem(process, "Find Maxima...", "ImageK.Plugin.Filter.MaximumFinder", 0, false);
            addPlugInItem(process, "Enhance Contrast...", "ImageK.Plugin.ContrastEnhancer", 0, false);

            getMenu("Process>Noise", true);
            getMenu("Process>Shadows", true);
            getMenu("Process>Binary", true);
            getMenu("Process>Math", true);
            ToolStripMenuItem fftMenu = getMenu("Process>FFT");
            addPlugInItem(fftMenu, "FFT", "ImageK.Plugin.FFT(\"fft\")", 0, false);
            addPlugInItem(fftMenu, "Inverse FFT", "ImageK.Plugin.FFT(\"inverse\")", 0, false);
            addPlugInItem(fftMenu, "Redisplay Power Spectrum", "ImageK.Plugin.FFT(\"redisplay\")", 0, false);
            addPlugInItem(fftMenu, "FFT Options...", "ImageK.Plugin.FFT(\"options\")", 0, false);
            fftMenu.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(fftMenu, "Bandpass Filter...", "ImageK.Plugin.Filter.FFTFilter", 0, false);
            addPlugInItem(fftMenu, "Custom Filter...", "ImageK.Plugin.Filter.FFTCustomFilter", 0, false);
            addPlugInItem(fftMenu, "FD Math...", "ImageK.Plugin.FFTMath", 0, false);
            addPlugInItem(fftMenu, "Swap Quadrants", "ImageK.Plugin.FFT(\"swap\")", 0, false);
            addPlugInItem(fftMenu, "Make Circular Selection...", "ImageK.Plugin.CircularRoiMaker", 0, false);
            getMenu("Process>Filters", true);
            getMenu("Process>Batch", true);
            process.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(process, "Image Calculator...", "ImageK.Plugin.ImageCalculator", 0, false);
            addPlugInItem(process, "Subtract Background...", "ImageK.Plugin.Filter.BackgroundSubtracter", 0, false);

            ToolStripMenuItem analyzeMenu = getMenu("Analyze");
            addPlugInItem(analyzeMenu, "Measure", "ImageK.Plugin.Filter.Analyzer", Keys.M, false);
            addPlugInItem(analyzeMenu, "Analyze Particles...", "ImageK.Plugin.Filter.ParticleAnalyzer", 0, false);
            addPlugInItem(analyzeMenu, "Summarize", "ImageK.Plugin.Filter.Analyzer(\"sum\")", 0, false);
            addPlugInItem(analyzeMenu, "Distribution...", "ImageK.Plugin.Distribution", 0, false);
            addPlugInItem(analyzeMenu, "Label", "ImageK.Plugin.Filter.Filler(\"label\")", 0, false);
            addPlugInItem(analyzeMenu, "Clear Results", "ImageK.Plugin.Filter.Analyzer(\"clear\")", 0, false);
            addPlugInItem(analyzeMenu, "Set Measurements...", "ImageK.Plugin.Filter.Analyzer(\"set\")", 0, false);
            analyzeMenu.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(analyzeMenu, "Set Scale...", "ImageK.Plugin.Filter.ScaleDialog", 0, false);
            addPlugInItem(analyzeMenu, "Calibrate...", "ImageK.Plugin.Filter.Calibrator", 0, false);
            addPlugInItem(analyzeMenu, "Histogram", "ImageK.Plugin.Histogram", Keys.H, false);
            addPlugInItem(analyzeMenu, "Plot Profile", "ImageK.Plugin.Profiler(\"plot\")", Keys.K, false);
            addPlugInItem(analyzeMenu, "Surface Plot...", "ImageK.Plugin.SurfacePlotter", 0, false);
            ToolStripMenuItem gelsMenu = getMenu("Analyze>Gels");
            addPlugInItem(gelsMenu, "Select First Lane", "ImageK.Plugin.GelAnalyzer(\"first\")", 0, false);
            addPlugInItem(gelsMenu, "Select Next Lane", "ImageK.Plugin.GelAnalyzer(\"next\")", 0, false);
            addPlugInItem(gelsMenu, "Plot Lanes", "ImageK.Plugin.GelAnalyzer(\"plot\")", 0, false);
            addPlugInItem(gelsMenu, "Re-plot Lanes", "ImageK.Plugin.GelAnalyzer(\"replot\")", 0, false);
            addPlugInItem(gelsMenu, "Label Peaks", "ImageK.Plugin.GelAnalyzer(\"label\")", 0, false);
            addPlugInItem(gelsMenu, "Outline Lanes", "ImageK.Plugin.GelAnalyzer(\"draw\")", 0, false);
            addPlugInItem(gelsMenu, "Reset", "ImageK.Plugin.GelAnalyzer(\"reset\")", 0, false);
            addPlugInItem(gelsMenu, "Gel Analyzer Options...", "ImageK.Plugin.GelAnalyzer(\"options\")", 0, false);
            addPlugInItem(gelsMenu, "Display Percentages", "ImageK.Plugin.GelAnalyzer(\"percent\")", 0, false);
            getMenu("Analyze>Tools", true);

            // the plugins will be added later, after a separator
            addPluginsMenu();

            ToolStripMenuItem windowMenu = getMenu("Window");
            addPlugInItem(windowMenu, "Show All", "ImageK.Plugin.WindowOrganizer(\"show\")", Keys.OemCloseBrackets, false);
            string mainKey = IJ.IsWindows() ? "enter" : "return";
            addPlugInItem(windowMenu, "Main Window [" + mainKey + "]", "ImageK.Plugin.WindowOrganizer(\"imagej\")", 0, false);
            addPlugInItem(windowMenu, "Put Behind [tab]", "ImageK.Plugin.Commands(\"tab\")", 0, false);
            addPlugInItem(windowMenu, "Cascade", "ImageK.Plugin.WindowOrganizer(\"cascade\")", 0, false);
            addPlugInItem(windowMenu, "Tile", "ImageK.Plugin.WindowOrganizer(\"tile\")", 0, false);
            windowMenu.DropDownItems.Add(new ToolStripSeparator());

            // make	sure "Quit" is the last item in the File menu
            file.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(file, "Page Setup...", "ImageK.Plugin.Filter.Printer(\"setup\")", 0, false);
            addPlugInItem(file, "Print...", "ImageK.Plugin.Filter.Printer", Keys.P, false);
            file.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(file, "Quit", "ImageK.Plugin.Commands(\"quit\")", 0, false);

            ToolStripMenuItem helpMenu = getMenu("Help");
            addPlugInItem(helpMenu, "ImageJ Website...", "ImageK.Plugin.BrowserLauncher(\"http://imagej.nih.gov/ij/\")", 0, false);
            addPlugInItem(helpMenu, "Documentation...", "ImageK.Plugin.BrowserLauncher(\"http://imagej.nih.gov/ij/docs/\")", 0, false);
            helpMenu.DropDownItems.Add(new ToolStripSeparator());
            addPlugInItem(helpMenu, "About ImageJ...", "ImageK.Plugin.AboutBox", 0, false);

            if (fontSize != 0 || scale > 1.0)
            {
                //todo:
            }
            if (ij != null)
            {
                ij.Controls.Add(mbar);
                Menus.setMenuBarCount++;
            }

            return "";
        }

        private static ToolStripMenuItem getMenu(string menuPath)
        {
            return getMenu(menuPath, false);
        }

        public static ToolStripMenuItem getImageJMenu(string menuPath)
        {
            return menus != null && menus.TryGetValue(menuPath, out var obj) ? obj as ToolStripMenuItem : getMenu(menuPath);
        }

        private static ToolStripMenuItem getMenu(string menuName, bool readFromProps)
        {
            if (menuName.EndsWith(">"))
                menuName = menuName.Substring(0, menuName.Length - 1);
            ToolStripMenuItem result;
            if (!menus.ContainsKey(menuName))
            {
                int offset = menuName.LastIndexOf('>');
                if (offset < 0)
                {
                    //todo:
                    result = new ToolStripMenuItem(menuName);
                    if (mbar == null)
                        mbar = new MenuStrip();
                    if (menuName.Equals("Help"))
                        mbar.Items.Add(result);
                    else
                        mbar.Items.Add(result);
                    if (menuName.Equals("Window"))
                        window = result;
                    else if (menuName.Equals("Plugins"))
                        pluginsMenu = result;
                }
                else
                {
                    string parentName = menuName.Substring(0, offset);
                    string menuItemName = menuName.Substring(offset + 1);
                    ToolStripMenuItem parentMenu = getMenu(parentName);
                    result = new ToolStripMenuItem(menuItemName);
                    // addPluginSeparatorIfNeeded(parentMenu);
                    if (readFromProps)
                        result = addSubMenu(parentMenu, menuItemName);
                    else if (parentName.StartsWith("Plugins") && menuSeparators != null)
                    {
                        //todo:
                        // addItemSorted(parentMenu, result, parentName.Equals("Plugins") ? userPluginsIndex : 0);
                    }
                    else
                        parentMenu.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[]{result});
                    if (menuName.Equals("File>Open Recent"))
                        openRecentMenu = result;
                }
                menus.Add(menuName, result);
            }
            else
            {
                result = (ToolStripMenuItem)menus[menuName];
            }
            //System.out.println("menuName: "+menuName);
            //todo:
            // if (IJ.IsWindows() && menuName != null && menuName.Contains(">"))
            //     fixFontSize(result);
            return result;
        }


        static ToolStripMenuItem addSubMenu(ToolStripMenuItem menu, string name)
        {
            string value;
            string key = name.ToLower();
            int index;
            ToolStripMenuItem submenu = new ToolStripMenuItem(name.Replace('_', ' '));
            index = key.IndexOf(' ');
            if (index > 0)
                key = key.Substring(0, index);
            for (int count = 1; count < 100; count++)
            {
                value = Prefs.getString(key + (count / 10) % 10 + count % 10);
                if (value == null)
                    break;
                if (count == 1)
                {
                    menu.DropDownItems.AddRange(new ToolStripItem[]{submenu});
                }
                if (value.Equals("-"))
                {
                    submenu.DropDownItems.Add(new ToolStripSeparator());
                }
                else
                {
                    addPluginItem(submenu, value);
                }
            }
            //todo:
            // if (name.Equals("Lookup Tables") && applet == null)
            //     addLuts(submenu);
            // fixFontSize(submenu);
            return submenu;
        }

        void addOpenRecentSubMenu(ToolStripMenuItem menu)
        {
            openRecentMenu = getMenu("File>Open Recent");
            for (int i = 0; i<MAX_OPEN_RECENT_ITEMS; i++)
            {
                string path = Prefs.getString("recent" + (i/10)%10 + i%10);
                if (path==null) break;
                ToolStripMenuItem item = new ToolStripMenuItem(path);
                openRecentMenu.DropDownItems.Add(item);
                item.Click+= MenuItemOnClick;
            }
            menu.DropDownItems.Add(openRecentMenu);
        }

        static void addItem(ToolStripMenuItem menu, string label, Keys shortcut, bool shift)
        {
            if (menu == null)
                return;
            ToolStripMenuItem item;
            if (shortcut == Keys.None)
                item = new ToolStripMenuItem(label);
            else
            {
                if (shift)
                {
                    item = new ToolStripMenuItem(label);
                    shortcuts[shortcut | Keys.Shift] = label;
                }
                else
                {
                    item = new ToolStripMenuItem(label);
                    shortcuts[shortcut] = label;
                }
            }
            // if (addSorted)
            // {
            //     if (menu == pluginsMenu)
            //         addItemSorted(menu, item, userPluginsIndex);
            //     else
            //         addOrdered(menu, item);
            // }
            // else
            {
                menu.DropDownItems.Add(item);
            }
                
            item.Click += MenuItemOnClick;
            // fixFontSize(item);
        }

        private static void MenuItemOnClick(object? sender, EventArgs e)
        {
            ij?.OnMenuItemClicked(sender, e);
        }

        ToolStripMenuItem addCheckboxItem(ToolStripMenuItem menu, string label, string className)
        {
            _pluginsTable[label] = className;
            nPlugins++;
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            menu?.DropDownItems.Add(item);
            item.Click += MenuItemOnClick;
            return item;
        }

        void addPlugInItem(ToolStripMenuItem menu, string label, string className, Keys shortcut, bool shift)
        {
            _pluginsTable[label] = className;
            nPlugins++;
            addItem(menu, label, shortcut, shift);
        }

        public static int convertShortcutToCode(string shortcut)
        {
            int code = 0;
            if (string.IsNullOrEmpty(shortcut))
                return 0;
            int len = shortcut.Length;
            if (len == 2 && shortcut[0] == 'F')
            {
                code = (int)Keys.F1 + shortcut[1] - '1';
                if (code >= (int)Keys.F1 && code <= (int)Keys.F9)
                    return code;
                return 0;
            }
            if (len == 3 && shortcut[0] == 'F')
            {
                code = (int)Keys.F10 + shortcut[2] - '0';
                if (code >= (int)Keys.F10 && code <= (int)Keys.F12)
                    return code;
                return 0;
            }
            if (len == 2 && shortcut[0] == 'N')
            {
                if (shortcut[1] >= '0' && shortcut[1] <= '9')
                    return (int)Keys.NumPad0 + (shortcut[1] - '0');
                return shortcut[1] switch
                {
                    '/' => (int)Keys.Divide,
                    '*' => (int)Keys.Multiply,
                    '-' => (int)Keys.Subtract,
                    '+' => (int)Keys.Add,
                    '.' => (int)Keys.Decimal,
                    _ => 0,
                };
            }
            if (len != 1)
                return 0;
            int c = shortcut[0];
            if (c >= 'A' && c <= 'Z')
                code = c + 200;
            else if (c >= 'a' && c <= 'z')
                code = c - 32;
            else if (c >= '0' && c <= '9')
                code = c;
            else
            {
                code = c switch
                {
                    '+' or '=' => (int)Keys.Oemplus,
                    '-' => (int)Keys.OemMinus,
                    '[' => (int)Keys.OemOpenBrackets,
                    ']' => (int)Keys.OemCloseBrackets,
                    '/' => (int)Keys.OemQuestion,
                    '\\' => (int)Keys.OemPipe,
                    _ => 0,
                };
            }
            return code;
        }

        static void addPluginItem(ToolStripMenuItem submenu, string s)
        {
            if (s.StartsWith("\"-\""))
            {
                addSeparator(submenu);
                return;
            }
            int lastComma = s.LastIndexOf(',');
            if (lastComma <= 0)
                return;
            string command = s.Substring(1, lastComma - 2);
            int keyCode = 0;
            bool shift = false;
            if (command.EndsWith("]"))
            {
                int openBracket = command.LastIndexOf('[');
                if (openBracket > 0)
                {
                    var tmpLen = (command.Length - 1) - (openBracket + 1);
                    string shortcut = command.Substring(openBracket + 1, tmpLen);
                    keyCode = convertShortcutToCode(shortcut);
                    bool functionKey = keyCode >= (int)Keys.F1 && keyCode <= (int)Keys.F12;
                    if (keyCode > 0 && !functionKey)
                        command = command.Substring(0, openBracket);
                }
            }
            Keys tmpKey = Keys.None;
            if (keyCode >= (int)Keys.F1 && keyCode <= (int)Keys.F12)
            {
                shortcuts[(Keys)keyCode] = command;
                keyCode = 0;
            }
            else if (keyCode >= 265 && keyCode <= 290)
            {
                keyCode -= 200;
                shift = true;
            }
            if (keyCode > 0)
                tmpKey = (Keys)keyCode;
            addItem(submenu, command, tmpKey, shift);
            while (s[lastComma + 1] == ' ' && lastComma + 2 < s.Length)
                lastComma++; // remove leading spaces
            string className = s.Substring(lastComma + 1);
            _pluginsTable[command] = className;
            nPlugins++;
        }

        void addPluginsMenu()
        {
            String value, label, className;
            int index;
            //pluginsMenu = new Menu("Plugins");
            pluginsMenu = getMenu("Plugins");
            for (int count = 1; count<100; count++)
            {
                value = Prefs.getString("plug-in" + (count/10)%10 + count%10);
                if (value==null)
                    break;
                char firstChar = value[0];
                if (firstChar=='-')
                    pluginsMenu.DropDownItems.Add(new ToolStripSeparator());
                else if (firstChar=='>')
                {
                    string submenu = value.Substring(2, value.Length-3);
                    //Menu menu = getMenu("Plugins>" + submenu, true);
                    ToolStripMenuItem menu = addSubMenu(pluginsMenu, submenu);
                    if (submenu.Equals("Shortcuts"))
                        shortcutsMenu = menu;
                    else if (submenu.Equals("Utilities"))
                        utilitiesMenu = menu;
                    else if (submenu.Equals("Macros"))
                        macrosMenu = menu;
                }
                else
                    addPluginItem(pluginsMenu, value);
            }
            userPluginsIndex = pluginsMenu.DropDownItems.Count;
            if (userPluginsIndex<0) userPluginsIndex = 0;
        }

        static void addSeparator(ToolStripMenuItem menu)
        {
            menu.DropDownItems.Add(new ToolStripSeparator());
        }

        public static MenuStrip? getMenuBar()
        {
            return mbar;
        }

        /** Adds one image to the end of the Window menu. */
        public static void addWindowMenuItem(ImagePlus imp)
        {
            if (window == null || imp == null)
                return;
            string name = imp.getTitle();
            string size = ImageWindow.getImageSize(imp);
            ToolStripMenuItem item = new ToolStripMenuItem(name + " " + size);
            item.Tag = imp.getID();
            window.DropDownItems.Add(item);
            item.Click += MenuItemOnClick;
        }

        /** Removes the specified item from the Window menu. */
        public static void removeWindowMenuItem(int index)
        {
            if (window == null)
                return;
            try
            {
                if (index >= 0 && WINDOW_MENU_ITEMS + index < window.DropDownItems.Count)
                {
                    window.DropDownItems.RemoveAt(WINDOW_MENU_ITEMS + index);
                    if (index < windowMenuItems2)
                    {
                        windowMenuItems2--;
                        if (windowMenuItems2 == 1 && WINDOW_MENU_ITEMS < window.DropDownItems.Count)
                        {
                            window.DropDownItems.RemoveAt(WINDOW_MENU_ITEMS);
                            windowMenuItems2 = 0;
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        /** Changes the name of an item in the Window menu. */
        public static void updateWindowMenuItem(string oldLabel, string newLabel)
        {
            updateWindowMenuItem(null, oldLabel, newLabel);
        }

        /** Changes the name of an item in the Window menu. */
        public static void updateWindowMenuItem(ImagePlus? imp, string oldLabel, string newLabel)
        {
            if (window == null || oldLabel == null || newLabel == null)
                return;
            int first = WINDOW_MENU_ITEMS;
            int count = window.DropDownItems.Count;
            try
            {
                for (int i = first; i < count; i++)
                {
                    if (window.DropDownItems[i] is not ToolStripMenuItem item)
                        continue;
                    string label = item.Text ?? "";
                    string cmd = item.Tag?.ToString() ?? "";
                    if (imp != null)
                    {
                        int index = label.LastIndexOf(" ", StringComparison.Ordinal);
                        if (index > -1)
                            label = label.Substring(0, index);
                    }
                    if (label.Equals(oldLabel) && (imp == null || imp.getID().ToString().Equals(cmd)))
                    {
                        string size = imp != null ? " " + ImageWindow.getImageSize(imp) : "";
                        item.Text = newLabel + size;
                        return;
                    }
                }
            }
            catch (Exception) { }
        }

        public static ToolStripMenuItem getOpenRecentMenu()
        {
            return openRecentMenu;
        }

        public int getMacroCount()
        {
            return nMacros;
        }

        public int getPluginCount()
        {
            return nPlugins;
        }

        static int RGB_STACK = 10, HSB_STACK = 11, LAB_STACK = 12, HSB32_STACK = 13;

        /// <summary>
        /// Updates the Image/Type and Window menus.
        /// </summary>
        public static void updateMenus()
        {
            if (gray8Item == null) return;
            gray8Item.Checked = false;
            gray16Item.Checked = false;
            gray32Item.Checked = false;
            color256Item.Checked = false;
            colorRGBItem.Checked = false;
            RGBStackItem.Checked = false;
            HSBStackItem.Checked = false;
            LabStackItem.Checked = false;
            HSB32Item.Checked = false;

            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp == null)
                return;

            int type = imp.getType();
            if (imp.getStackSize() > 1)
            {
                ImageStack stack = imp.getStack();
                if (stack.isRGB())
                    type = RGB_STACK;
                else if (stack.isHSB())
                    type = HSB_STACK;
                else if (stack.isLab())
                    type = LAB_STACK;
                else if (stack.isHSB32())
                    type = HSB32_STACK;
            }
            switch (type)
            {
                case ImagePlus.GRAY8:
                    gray8Item.Checked = true;
                    break;
                case ImagePlus.GRAY16:
                    gray16Item.Checked = true;
                    break;
                case ImagePlus.GRAY32:
                    gray32Item.Checked = true;
                    break;
                case ImagePlus.COLOR_256:
                    color256Item.Checked = true;
                    break;
                case ImagePlus.COLOR_RGB:
                    colorRGBItem.Checked = true;
                    break;
                default:
                    if (type == RGB_STACK)
                        RGBStackItem.Checked = true;
                    else if (type == HSB_STACK)
                        HSBStackItem.Checked = true;
                    else if (type == LAB_STACK)
                        LabStackItem.Checked = true;
                    else if (type == HSB32_STACK)
                        HSB32Item.Checked = true;
                    break;
            }

            if (window == null)
                return;
            int nItems = window.DropDownItems.Count;
            int start = WINDOW_MENU_ITEMS + windowMenuItems2;
            int currentIndex = WindowManager.getCurrentIndex();
            int targetIndex = currentIndex >= 0 ? start + currentIndex : -1;
            try
            {
                for (int i = start; i < nItems; i++)
                {
                    if (window.DropDownItems[i] is ToolStripMenuItem menuItem)
                        menuItem.Checked = (i == targetIndex);
                }
            }
            catch (Exception) { }
        }

        /** Use Prefs.getImageJDir() to get the path to the ImageJ directory. */
        public static String getImageJPath()
        {
            return ImageJPath;
        }

        /** Returns the path to the user plugins directory or
            null if the plugins directory was not found. */
        public static String getPlugInsPath()
        {
            return pluginsPath;
        }

        /** Returns the path to the macros directory or
            null if the macros directory was not found. */
        public static String getMacrosPath()
        {
            return macrosPath;
        }

        /** Returns the hashtable that associates commands with plugins. */
        public static Dictionary<string, object> getCommands()
        {
            // if (_pluginsTable == null)
            //     IJ.Init();
            return _pluginsTable;
        }

        /** Returns an array of installed plugin names, or null if none. */
        public static string[]? getPlugins()
        {
            if (_pluginsTable == null || _pluginsTable.Count == 0)
                return null;
            var list = new string[_pluginsTable.Count];
            _pluginsTable.Keys.CopyTo(list, 0);
            return list;
        }

        /** Returns the hashtable that associates shortcuts with commands. The keys
        in the hashtable are Integer keycodes, or keycode+200 for uppercase. */
        public static Dictionary<Keys, string> getShortcuts()
        {
            return shortcuts;
        }

        public static Dictionary<Keys, string> getMacroShortcuts()
        {
            macroShortcuts ??= new Dictionary<Keys, string>();
            return macroShortcuts;
        }

        public static ToolStripMenuItem? getMacrosMenu()
        {
            return macrosMenu;
        }

        /** Called once when ImageJ quits. */
        public static void savePreferences(Dictionary<string,string> prefs)
        {
            //todo:
            // if (pluginsPrefs==null)
            //     return;
            // int index = 0;
            // for (Enumeration en = pluginsPrefs.elements(); en.hasMoreElements();)
            // {
            //     String key = "plugin" + (index/10)%10 + index%10;
            //     String value = (String)en.nextElement();
            //     prefs.put(key, value);
            //     index++;
            // }
            int n = openRecentMenu.DropDownItems.Count;
            for (int i = 0; i<n; i++)
            {
                string key = ""+i;
                if (key.Length==1) key = "0"+key;
                key = "recent"+key;
                prefs[key] = openRecentMenu.DropDownItems[i].Text;
            }
            prefs[Prefs.MENU_SIZE] = fontSize.ToString();
        }

        /** Adds a file path to the beginning of the File/Open Recent submenu. */
        public static void addOpenRecentItem(string path)
        {
            if (ij==null) return;
            int count = openRecentMenu.DropDownItems.Count;
            for (int i = 0; i<count;)
            {
                if (openRecentMenu.DropDownItems[i].Text.Equals(path))
                {
                    openRecentMenu.DropDownItems.RemoveAt(i);
                    count--;
                }
                else
                    i++;
            }
            if (count==MAX_OPEN_RECENT_ITEMS)
                openRecentMenu.DropDownItems.RemoveAt(MAX_OPEN_RECENT_ITEMS-1);
            ToolStripMenuItem item = new ToolStripMenuItem(path);
            openRecentMenu.DropDownItems.Insert(0, item);
            item.Click += MenuItemOnClick;
        }


        // public static Font getCachedFont()
        // {
        //     if (cachedFont==null)
        //         cachedFont = getFont(false);
        //     return cachedFont;
        // }

        /** Called once when ImageJ quits. */
        // public static void savePreferences(Properties prefs)
        // {
        //     if (pluginsPrefs==null)
        //         return;
        //     int index = 0;
        //     for (Enumeration en = pluginsPrefs.elements(); en.hasMoreElements();)
        //     {
        //         String key = "plugin" + (index/10)%10 + index%10;
        //         String value = (String)en.nextElement();
        //         prefs.put(key, value);
        //         index++;
        //     }
        //     int n = openRecentMenu.getItemCount();
        //     for (int i = 0; i<n; i++)
        //     {
        //         String key = ""+i;
        //         if (key.length()==1) key = "0"+key;
        //         key = "recent"+key;
        //         prefs.put(key, openRecentMenu.getItem(i).getLabel());
        //     }
        //     prefs.put(Prefs.MENU_SIZE, Integer.toString(fontSize));
        // }
        //
        // public static void updateImageJMenus()
        // {
        //     jarFiles = macroFiles = null;
        //     Menus m = new Menus(IJ.GetInstance(), IJ.getApplet());
        //     String err = m.addMenuBar();
        //     if (err!=null) IJ.error(err);
        //     m.installStartupMacroSet();
        //     IJ.resetClassLoader();
        //     //IJ.runPlugIn("ij.plugin.ClassChecker", "");
        //     IJ.ShowStatus("Menus updated: "+m.nPlugins + " commands, " + m.nMacros + " macros");
        // }
        //
        // public static void updateFont()
        // {
        //     scale = (int)Math.round(Prefs.getGuiScale());
        //     Font font = getFont();
        //     mbar.setFont(font);
        //     if (ij!=null)
        //         ij.setMenuBar(mbar);
        //     popup.setFont(font);
        // }

        public static int getFontSize()
        {
            return IJ.isMacintosh() ? 0 : fontSize;
        }

        public static void setFontSize(int size)
        {
            if (size >= 9 && size <= 24)
            {
                fontSize = size;
                Prefs.set(Prefs.MENU_SIZE, fontSize);
                cachedFont = null;
            }
        }

        private static bool tryConvertShortcutKey(string shortcut, out Keys key)
        {
            int code = convertShortcutToCode(shortcut);
            if (code <= 0)
            {
                key = Keys.None;
                return false;
            }
            if (code >= 265 && code <= 290)
                key = (Keys)(code - 200) | Keys.Shift;
            else
                key = (Keys)code;
            return true;
        }

        /** Returns true if the specified shortcut is already in use. */
        public static bool shortcutInUse(string shortcut)
        {
            if (shortcuts == null || !tryConvertShortcutKey(shortcut, out Keys key))
                return false;
            return shortcuts.ContainsKey(key);
        }

        internal static void ensureInitialized()
        {
            if (_pluginsTable == null)
            {
                var m = new Menus(null);
                Prefs.load(m);
                m.addMenuBar();
            }
        }

        /** Installs a plugin or hotkey command dynamically in the specified menu. */
        public static int installPlugin(string plugin, char menuCode, string command, string shortcut, ImageK ijInstance)
        {
            if (_pluginsTable == null)
                ensureInitialized();
            if (_pluginsTable == null)
                return COMMAND_NOT_FOUND;
            if (_pluginsTable.ContainsKey(command))
                return COMMAND_IN_USE;
            if (!tryConvertShortcutKey(shortcut, out Keys fullKey))
                return INVALID_SHORTCUT;
            if (shortcuts != null && shortcuts.ContainsKey(fullKey))
                return SHORTCUT_IN_USE;

            _pluginsTable[command] = plugin;
            if (shortcuts != null)
                shortcuts[fullKey] = command;

            bool shift = (fullKey & Keys.Shift) == Keys.Shift;
            Keys baseKey = fullKey & ~Keys.Shift;
            ToolStripMenuItem targetMenu = menuCode == SHORTCUTS_MENU
                ? (shortcutsMenu ?? pluginsMenu)
                : (menuCode == UTILITIES_MENU ? utilitiesMenu : pluginsMenu);
            if (targetMenu != null)
                addItem(targetMenu, command, baseKey, shift);
            nPlugins++;
            return NORMAL_RETURN;
        }

        /** Uninstalls a dynamically installed command or hotkey from Menus. */
        public static int uninstallPlugin(string command)
        {
            if (string.IsNullOrEmpty(command) || _pluginsTable == null)
                return COMMAND_NOT_FOUND;
            bool removed = _pluginsTable.Remove(command);
            if (shortcuts != null)
            {
                var keysToRemove = new List<Keys>();
                foreach (var kv in shortcuts)
                {
                    if (string.Equals(kv.Value, command, StringComparison.Ordinal))
                        keysToRemove.Add(kv.Key);
                }
                foreach (var k in keysToRemove)
                {
                    shortcuts.Remove(k);
                    removed = true;
                }
            }
            if (shortcutsMenu != null)
            {
                for (int i = shortcutsMenu.DropDownItems.Count - 1; i >= 0; i--)
                {
                    if (shortcutsMenu.DropDownItems[i] is ToolStripMenuItem item &&
                        string.Equals(item.Text, command, StringComparison.Ordinal))
                    {
                        shortcutsMenu.DropDownItems.RemoveAt(i);
                        removed = true;
                    }
                }
            }
            return removed ? NORMAL_RETURN : NOT_INSTALLED;
        }

        /** Adds a command to the ImageJ menu bar. */
        public static void add(String menuPath, String plugin)
        {
            if (_pluginsTable==null)
                return;
            int index = menuPath.LastIndexOf(">");
            if (index==-1 || index==menuPath.Length-1)
                return;
            String label = menuPath.Substring(index + 1);
            menuPath = menuPath.Substring(0, index);
            _pluginsTable[label] = plugin;
            addItem(getMenu(menuPath), label, 0, false);
        }

        /** Work around Windows bug that limits menu bar sub-menu to 17 points. */
        // private static void fixFontSize(ToolStripMenuItem item)
        // {
        //     if (IJ.IsWindows() && item!=null)
        //         item.Font = getCachedFont();
        // }
    }
}
