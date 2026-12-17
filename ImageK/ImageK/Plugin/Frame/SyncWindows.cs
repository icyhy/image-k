using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;

namespace ImageK.Plugin.Frame
{
    public interface DisplayChangeListener
    {
        void displayChanged(DisplayChangeEvent e);
    }

    public class DisplayChangeEvent : EventArgs
    {
        public const int X = 1;
        public const int Y = 2;
        public const int Z = 3;
        public const int ZOOM = 4;
        public const int T = 5;
        public const int CHANNEL = 6;

        private readonly object source;
        private int type;
        private int val;

        public DisplayChangeEvent(object source, int type, int value)
        {
            this.source = source;
            this.type = type;
            val = value;
        }

        public object getSource() => source;
        public int getType() => type;
        public void setType(int t) => type = t;
        public int getValue() => val;
        public void setValue(int v) => val = v;
    }

    /**
     * This class "synchronizes" mouse input and stack/hyperstack navigation in multiple windows.
     */
    public class SyncWindows : PlugInFrame, DisplayChangeListener, ImageListener, CommandListener
    {
        protected List<int> vwins = new List<int>();
        private readonly Dictionary<int, ImagePlus> _directImages = new Dictionary<int, ImagePlus>();
        protected int oldX, oldY;
        protected int x = 0, y = 0;

        protected ListBox wList;
        protected Panel panel;
        protected CheckBox cCursor, cSlice, cChannel, cFrame, cCoords, cScaling;
        protected Button bSyncAll, bUnsyncAll;
        protected List<int> vListMap = new List<int>();

        private double currentMag = 1.0;
        private System.Drawing.Rectangle currentSrcRect = new System.Drawing.Rectangle(0, 0, 400, 400);

        private const int RSZ = 16;
        private const int SZ = RSZ / 2;
        private const int SCALE = 3;

        private static SyncWindows instance;
        private static Point? location;
        private bool _updatingList;

        public SyncWindows()
            : this("Synchronize Windows")
        {
        }

        public SyncWindows(string s)
            : base(s)
        {
            if (instance != null && !instance.IsDisposed)
            {
                WindowManager.toFront(instance);
                return;
            }
            instance = this;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            panel = controlPanel();
            Controls.Add(panel);

            if (location.HasValue)
            {
                StartPosition = FormStartPosition.Manual;
                Location = location.Value;
            }
            else
            {
                StartPosition = FormStartPosition.CenterScreen;
            }

            WindowManager.addWindow(this);
            ImagePlus.addImageListener(this);
            Executer.addCommandListener(this);

            FormClosing += (sender, e) =>
            {
                removeAllWindows();
                ImagePlus.removeImageListener(this);
                Executer.removeCommandListener(this);
            };

            if (IJ.GetInstance() != null)
                Show();
        }

        public static SyncWindows getInstance() => instance;

        public static void setC(ImageWindow source, int channel)
        {
            SyncWindows sw = instance;
            if (sw == null || !sw.synced(source))
                return;
            sw.displayChanged(new DisplayChangeEvent(source, DisplayChangeEvent.CHANNEL, channel));
        }

        public static void setZ(ImageWindow source, int slice)
        {
            SyncWindows sw = instance;
            if (sw == null || !sw.synced(source))
                return;
            sw.displayChanged(new DisplayChangeEvent(source, DisplayChangeEvent.Z, slice));
        }

        public static void setT(ImageWindow source, int frame)
        {
            SyncWindows sw = instance;
            if (sw == null || !sw.synced(source))
                return;
            sw.displayChanged(new DisplayChangeEvent(source, DisplayChangeEvent.T, frame));
        }

        private bool synced(ImageWindow source)
        {
            if (source == null || vwins == null)
                return false;
            ImagePlus imp = source.getImagePlus();
            return imp != null && vwins.Contains(imp.getID());
        }

        /** Programmatic registration of images to synchronize (works with or without open ImageWindows). */
        public void syncImages(params ImagePlus[] images)
        {
            if (images == null) return;
            var ids = new List<int>();
            foreach (ImagePlus imp in images)
            {
                if (imp == null) continue;
                _directImages[imp.getID()] = imp;
                ids.Add(imp.getID());
            }
            addWindows(ids);
        }

        public void setSyncOptions(bool cursor = true, bool zSlice = true, bool channel = true, bool tFrame = true, bool coords = true, bool scaling = false)
        {
            if (cCursor != null) cCursor.Checked = cursor;
            if (cSlice != null) cSlice.Checked = zSlice;
            if (cChannel != null) cChannel.Checked = channel;
            if (cFrame != null) cFrame.Checked = tFrame;
            if (cCoords != null) cCoords.Checked = coords;
            if (cScaling != null) cScaling.Checked = scaling;
        }

        public void propagatePosition(ImagePlus sourceImp, int type, int value)
        {
            if (sourceImp == null || vwins == null || !vwins.Contains(sourceImp.getID()))
                return;
            applyPositionSync(sourceImp, type, value);
        }

        public void displayChanged(DisplayChangeEvent e)
        {
            if (vwins == null || e == null)
                return;
            object source = e.getSource();
            int type = e.getType();
            int value = e.getValue();

            if (source is ImageWindow srcWin)
            {
                ImagePlus current = WindowManager.getCurrentImage();
                if (current != null && current.getWindow() != null && !Equals(current.getWindow(), srcWin))
                    return;
                applyPositionSync(srcWin.getImagePlus(), type, value);
                if (srcWin.getCanvas() != null)
                    storeCanvasState(srcWin.getCanvas());
            }
            else if (source is ImagePlus srcImp)
            {
                applyPositionSync(srcImp, type, value);
            }
        }

        private void applyPositionSync(ImagePlus sourceImp, int type, int value)
        {
            if (sourceImp == null || vwins == null)
                return;
            for (int n = 0; n < vwins.Count; n++)
            {
                ImagePlus imp = getImageFromVector(n);
                if (imp == null || imp == sourceImp)
                    continue;
                if (cChannel != null && cChannel.Checked && type == DisplayChangeEvent.CHANNEL)
                {
                    imp.setC(Math.Clamp(value, 1, Math.Max(1, imp.getNChannels())));
                }
                else if (cSlice != null && cSlice.Checked && type == DisplayChangeEvent.Z)
                {
                    if (imp.getNSlices() == 1 && imp.getNFrames() > 1)
                        imp.setT(Math.Clamp(value, 1, imp.getNFrames()));
                    else
                        imp.setZ(Math.Clamp(value, 1, Math.Max(1, imp.getNSlices())));
                }
                else if (cFrame != null && cFrame.Checked && type == DisplayChangeEvent.T)
                {
                    imp.setT(Math.Clamp(value, 1, Math.Max(1, imp.getNFrames())));
                }
            }
        }

        private void onCanvasMouseMove(object sender, MouseEventArgs e)
        {
            if (cCursor == null || !cCursor.Checked || vwins == null)
                return;
            if (!(sender is ImageCanvas icc))
                return;
            oldX = x; oldY = y;
            x = e.X; y = e.Y;
            storeCanvasState(icc);

            for (int n = 0; n < vwins.Count; n++)
            {
                ImagePlus imp = getImageFromVector(n);
                if (imp == null) continue;
                ImageCanvas ic = imp.getCanvas();
                Point p = (cCoords != null && cCoords.Checked && ic != null && ic != icc)
                    ? getMatchingCoords(ic, icc, x, y)
                    : new Point(x, y);
                Roi roi = imp.getRoi();
                if (!(roi is PolygonRoi && roi.getState() == Roi.CONSTRUCTING))
                    drawSyncCursor(imp, p.X, p.Y);
            }
        }

        private void onCanvasMouseLeave(object sender, EventArgs e)
        {
            if (vwins == null) return;
            for (int n = 0; n < vwins.Count; n++)
            {
                ImagePlus imp = getImageFromVector(n);
                if (imp != null)
                    setCursor(imp, null);
            }
        }

        protected Panel controlPanel()
        {
            var p = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                Padding = new Padding(8)
            };
            p.Controls.Add(buildWindowList());
            p.Controls.Add(buildControlPanel());
            return p;
        }

        protected Control buildWindowList()
        {
            int[] imageIDs = WindowManager.getIDList();
            if (imageIDs != null && imageIDs.Length > 0)
            {
                wList = new ListBox
                {
                    SelectionMode = SelectionMode.MultiExtended,
                    Width = 220,
                    Height = Math.Min(160, Math.Max(60, imageIDs.Length * 18 + 8))
                };
                vListMap = new List<int>();
                _updatingList = true;
                try
                {
                    for (int n = 0; n < imageIDs.Length; n++)
                    {
                        ImagePlus imp = WindowManager.getImage(imageIDs[n]);
                        if (imp == null) continue;
                        vListMap.Add(imageIDs[n]);
                        int idx = wList.Items.Add(imp.getTitle());
                        if (vwins != null && vwins.Contains(imageIDs[n]))
                            wList.SetSelected(idx, true);
                    }
                }
                finally
                {
                    _updatingList = false;
                }
                wList.SelectedIndexChanged += (s, e) =>
                {
                    if (_updatingList) return;
                    detachAllCanvases();
                    vwins.Clear();
                    addSelections();
                };
                return wList;
            }

            wList = null;
            vListMap = new List<int>();
            return new Label { Text = "No windows to select.", AutoSize = true, Padding = new Padding(2, 4, 2, 6) };
        }

        protected Panel buildControlPanel()
        {
            var grid = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 4,
                AutoSize = true
            };

            cCursor = new CheckBox { Text = "Sync cursor", Checked = true, AutoSize = true };
            cSlice = new CheckBox { Text = "Sync z-slices", Checked = true, AutoSize = true };
            cChannel = new CheckBox { Text = "Sync channels", Checked = true, AutoSize = true };
            cFrame = new CheckBox { Text = "Sync t-frames", Checked = true, AutoSize = true };
            cCoords = new CheckBox { Text = "Image coordinates", Checked = true, AutoSize = true };
            cScaling = new CheckBox { Text = "Image scaling", Checked = false, AutoSize = true };

            cCoords.CheckedChanged += (s, e) => { if (!cCoords.Checked && cScaling != null) cScaling.Checked = false; };
            cScaling.CheckedChanged += (s, e) => { if (cScaling.Checked && cCoords != null) cCoords.Checked = true; };

            bSyncAll = new Button { Text = "Synchronize All", AutoSize = true };
            bSyncAll.Click += (s, e) =>
            {
                if (wList == null || vListMap == null) return;
                _updatingList = true;
                for (int i = 0; i < wList.Items.Count; i++)
                    wList.SetSelected(i, true);
                _updatingList = false;
                addWindows(vListMap);
            };

            bUnsyncAll = new Button { Text = "Unsynchronize All", AutoSize = true };
            bUnsyncAll.Click += (s, e) => removeAllWindows();

            grid.Controls.Add(cCursor, 0, 0);
            grid.Controls.Add(cSlice, 1, 0);
            grid.Controls.Add(cChannel, 0, 1);
            grid.Controls.Add(cFrame, 1, 1);
            grid.Controls.Add(cCoords, 0, 2);
            grid.Controls.Add(cScaling, 1, 2);
            grid.Controls.Add(bSyncAll, 0, 3);
            grid.Controls.Add(bUnsyncAll, 1, 3);
            return grid;
        }

        protected System.Drawing.Rectangle boundingRect(int x1, int y1, int oldX1, int oldY1)
        {
            int dx = Math.Abs(oldX1 - x1) / 2;
            int dy = Math.Abs(oldY1 - y1) / 2;
            int xOffset = dx + SCALE * SZ;
            int yOffset = dy + SCALE * SZ;
            int xCenter = (x1 + oldX1) / 2;
            int yCenter = (y1 + oldY1) / 2;
            int xOrg = Math.Max(xCenter - xOffset, 0);
            int yOrg = Math.Max(yCenter - yOffset, 0);
            return new System.Drawing.Rectangle(xOrg, yOrg, 2 * xOffset, 2 * yOffset);
        }

        protected void updateWindowList()
        {
            if (panel == null || IsDisposed)
                return;
            void Rebuild()
            {
                if (panel.Controls.Count > 0)
                    panel.Controls.RemoveAt(0);
                Control newList = buildWindowList();
                panel.Controls.Add(newList);
                panel.Controls.SetChildIndex(newList, 0);
            }
            if (IsHandleCreated && InvokeRequired)
                BeginInvoke((Action)Rebuild);
            else
                Rebuild();
        }

        private void addSelections()
        {
            if (wList == null || vListMap == null)
                return;
            var ids = new List<int>();
            foreach (int idx in wList.SelectedIndices)
            {
                if (idx >= 0 && idx < vListMap.Count)
                    ids.Add(vListMap[idx]);
            }
            addWindows(ids);
        }

        private void addWindows(IList<int> ids)
        {
            if (ids == null) return;
            if (vwins == null) vwins = new List<int>();
            foreach (int id in ids)
            {
                if (vwins.Contains(id)) continue;
                ImagePlus imp = resolveImage(id);
                if (imp != null)
                {
                    ImageWindow iw = imp.getWindow();
                    ImageCanvas ic = iw?.getCanvas();
                    if (ic != null)
                    {
                        ic.MouseMove += onCanvasMouseMove;
                        ic.MouseLeave += onCanvasMouseLeave;
                    }
                    vwins.Add(id);
                }
            }
        }

        private void detachAllCanvases()
        {
            if (vwins == null) return;
            foreach (int id in vwins)
                removeWindow(id);
        }

        public void removeAllWindows()
        {
            detachAllCanvases();
            vwins?.Clear();
            _directImages.Clear();
            if (wList != null)
            {
                _updatingList = true;
                wList.ClearSelected();
                _updatingList = false;
            }
        }

        private void removeWindow(int id)
        {
            ImagePlus imp = resolveImage(id);
            if (imp != null)
            {
                setCursor(imp, null);
                ImageCanvas ic = imp.getWindow()?.getCanvas();
                if (ic != null)
                {
                    ic.MouseMove -= onCanvasMouseMove;
                    ic.MouseLeave -= onCanvasMouseLeave;
                    ic.Invalidate();
                }
            }
        }

        public void drawSyncCursor(ImagePlus imp, int sx, int sy)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            double xpSZ = ic != null ? ic.offScreenXD(sx + SZ) : sx + SZ;
            double xmSZ = ic != null ? ic.offScreenXD(sx - SZ) : sx - SZ;
            double ypSZ = ic != null ? ic.offScreenYD(sy + SZ) : sy + SZ;
            double ymSZ = ic != null ? ic.offScreenYD(sy - SZ) : sy - SZ;
            double xp2 = ic != null ? ic.offScreenXD(sx + 2) : sx + 2;
            double xm2 = ic != null ? ic.offScreenXD(sx - 2) : sx - 2;
            double yp2 = ic != null ? ic.offScreenYD(sy + 2) : sy + 2;
            double ym2 = ic != null ? ic.offScreenYD(sy - 2) : sy - 2;

            GeneralPath path = new GeneralPath();
            path.moveTo((float)xmSZ, (float)ymSZ); path.lineTo((float)xm2, (float)ym2);
            path.moveTo((float)xpSZ, (float)ypSZ); path.lineTo((float)xp2, (float)yp2);
            path.moveTo((float)xpSZ, (float)ymSZ); path.lineTo((float)xp2, (float)ym2);
            path.moveTo((float)xmSZ, (float)ypSZ); path.lineTo((float)xm2, (float)yp2);
            setCursor(imp, new ShapeRoi(path));
        }

        public void setCursor(ImagePlus imp, Roi cursor)
        {
            if (imp == null) return;
            Overlay overlay2 = imp.getOverlay();
            if (overlay2 != null)
            {
                for (int i = overlay2.size() - 1; i >= 0; i--)
                {
                    Roi roi2 = overlay2.get(i);
                    if (roi2 != null && roi2.isCursor())
                        overlay2.remove(i);
                }
                if (cursor == null)
                {
                    imp.setOverlay(overlay2);
                    return;
                }
            }
            else if (cursor != null)
            {
                overlay2 = new Overlay();
            }

            if (cursor != null)
            {
                overlay2.add(cursor);
                cursor.setStrokeColor(Color.Red);
                cursor.setStrokeWidth(2);
                cursor.setNonScalable(true);
                cursor.setIsCursor(true);
                imp.setOverlay(overlay2);
            }
        }

        private void storeCanvasState(ImageCanvas ic)
        {
            currentMag = ic.getMagnification();
            currentSrcRect = ic.getSrcRect();
        }

        private ImagePlus resolveImage(int id)
        {
            ImagePlus imp = WindowManager.getImage(id);
            if (imp == null)
                _directImages.TryGetValue(id, out imp);
            return imp;
        }

        public ImagePlus getImageFromVector(int n)
        {
            if (vwins == null || n < 0 || n >= vwins.Count)
                return null;
            ImagePlus imp = resolveImage(vwins[n]);
            if (imp == null || imp.isLocked())
                return null;
            return imp;
        }

        public string getImageTitleFromVector(int n)
        {
            ImagePlus imp = getImageFromVector(n);
            if (imp == null) return "";
            string title = imp.getTitle() ?? "";
            if (title.EndsWith(".tiff", StringComparison.OrdinalIgnoreCase))
                return title.Substring(0, title.Length - 5);
            if (title.EndsWith(".tif", StringComparison.OrdinalIgnoreCase))
                return title.Substring(0, title.Length - 4);
            return title;
        }

        public int getIndexOfImage(ImagePlus image)
        {
            if (image == null || vwins == null)
                return -1;
            return vwins.IndexOf(image.getID());
        }

        public Point getMatchingCoords(ImageCanvas ic, ImageCanvas icc, int sx, int sy)
        {
            double xOffScreen = currentSrcRect.X + (sx / currentMag);
            double yOffScreen = currentSrcRect.Y + (sy / currentMag);

            if (cScaling != null && cScaling.Checked && ic != null && icc != null)
            {
                ImagePlus targetImp = (ic.Parent as ImageWindow)?.getImagePlus();
                ImagePlus curImp = (icc.Parent as ImageWindow)?.getImagePlus();
                if (targetImp != null && curImp != null)
                    return mapCalibratedPoint(curImp.getCalibration(), targetImp.getCalibration(), xOffScreen, yOffScreen, ic);
            }

            int xnew = ic != null ? ic.screenXD(xOffScreen) : (int)Math.Round(xOffScreen);
            int ynew = ic != null ? ic.screenYD(yOffScreen) : (int)Math.Round(yOffScreen);
            return new Point(xnew, ynew);
        }

        public static Point mapCalibratedPoint(Calibration curCal, Calibration targetCal, double xOffScreen, double yOffScreen, ImageCanvas targetCanvas = null)
        {
            if (curCal != null && targetCal != null && targetCal.pixelWidth != 0 && targetCal.pixelHeight != 0)
            {
                xOffScreen = ((xOffScreen - curCal.xOrigin) * curCal.pixelWidth) / targetCal.pixelWidth + targetCal.xOrigin;
                yOffScreen = ((yOffScreen - curCal.yOrigin) * curCal.pixelHeight) / targetCal.pixelHeight + targetCal.yOrigin;
            }
            int xnew = targetCanvas != null ? targetCanvas.screenXD(xOffScreen) : (int)Math.Round(xOffScreen);
            int ynew = targetCanvas != null ? targetCanvas.screenYD(yOffScreen) : (int)Math.Round(yOffScreen);
            return new Point(xnew, ynew);
        }

        public void imageOpened(ImagePlus imp) => updateWindowList();
        public void imageClosed(ImagePlus imp) => updateWindowList();
        public void imageUpdated(ImagePlus imp) { }

        public string commandExecuting(string command) => command;

        public override void close()
        {
            removeAllWindows();
            ImagePlus.removeImageListener(this);
            Executer.removeCommandListener(this);
            if (!IsDisposed)
                location = Location;
            instance = null;
            base.close();
        }
    }
}
