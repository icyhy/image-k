using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ToolBar = ImageK.Gui.ToolBar;

namespace ImageK.Plugin
{
    /** This class opens images, roi's, luts and text files dragged and dropped on the "ImageJ" window.
     *  Based on ImageJ's DragAndDrop plugin.
     */
    public class DragAndDrop : PlugIn
    {
        private bool openAsVirtualStack;

        public void run(string arg)
        {
            var ij = IJ.GetInstance();
            if (ij == null)
                return;
            attachDropTarget(ij);
            ToolBar tb = ToolBar.getInstance();
            if (tb != null)
                attachDropTarget(tb);
            StatusStrip? sb = ij.getStatusBar();
            if (sb != null)
                attachDropTarget(sb);
        }

        public void attachDropTarget(Control control)
        {
            if (control == null) return;
            control.AllowDrop = true;
            control.DragEnter += (_, e) => dragEnter(e);
            control.DragOver += (_, e) => dragOver(control, e);
            control.DragLeave += (_, _) => dragExit();
            control.DragDrop += (_, e) => drop(e);
        }

        public void dragEnter(DragEventArgs e)
        {
            IJ.ShowStatus("<<Drag and Drop>>");
            e.Effect = (e.Data != null &&
                (e.Data.GetDataPresent(DataFormats.FileDrop) ||
                 e.Data.GetDataPresent(DataFormats.UnicodeText) ||
                 e.Data.GetDataPresent(DataFormats.Text)))
                ? DragDropEffects.Copy
                : DragDropEffects.None;
            openAsVirtualStack = false;
        }

        public void dragOver(Control target, DragEventArgs e)
        {
            Point clientPt = target.PointToClient(new Point(e.X, e.Y));
            int buttonSize = ToolBar.getButtonSize();
            var ij = IJ.GetInstance();
            int width = ij != null ? ij.Size.Width : target.Width;
            openAsVirtualStack = width - clientPt.X <= (buttonSize + buttonSize / 3);
            IJ.ShowStatus(openAsVirtualStack
                ? "<<Open as virtual stack or text image>>"
                : "<<Drag and Drop>>");
        }

        public void dragExit()
        {
            IJ.ShowStatus("");
        }

        public void drop(DragEventArgs e)
        {
            if (e.Data == null)
                return;
            List<object> items = extractDropItems(e.Data);
            if (items.Count > 0)
                dropItems(items, openAsVirtualStack);
        }

        public void dropItems(IEnumerable<object> items, bool asVirtualStack = false)
        {
            openAsVirtualStack = asVirtualStack;
            foreach (object obj in items)
            {
                if (obj is string url)
                {
                    if (url.StartsWith("https:/", StringComparison.Ordinal) && !url.StartsWith("https://", StringComparison.Ordinal))
                        url = url.Replace("https:/", "https://");
                    if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        openURL(url);
                    else
                        openFile(url);
                }
                else if (obj is System.IO.FileInfo fi)
                {
                    openFile(fi.FullName);
                }
            }
        }

        public static List<object> extractDropItems(IDataObject? data)
        {
            var list = new List<object>();
            if (data == null) return list;

            if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files)
            {
                foreach (string f in files)
                    if (!string.IsNullOrWhiteSpace(f))
                        list.Add(f);
                return list;
            }

            string? text = data.GetDataPresent(DataFormats.UnicodeText)
                ? data.GetData(DataFormats.UnicodeText) as string
                : (data.GetDataPresent(DataFormats.Text) ? data.GetData(DataFormats.Text) as string : null);
            if (string.IsNullOrWhiteSpace(text))
                return list;

            string s = text.Trim();
            if (s.Contains("href=\"", StringComparison.Ordinal) || s.Contains("src=\"", StringComparison.Ordinal))
            {
                list.Add(parseHTML(s));
                return list;
            }

            using var sr = new StringReader(s);
            string? tmp;
            while ((tmp = sr.ReadLine()) != null)
            {
                string decoded = WebUtility.UrlDecode(tmp.Replace("+", "%2b"));
                if (decoded.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                    decoded = new Uri(decoded).LocalPath;
                if (!string.IsNullOrWhiteSpace(decoded))
                    list.Add(decoded);
            }
            return list;
        }

        public static string parseHTML(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int index1 = s.IndexOf("src=\"", StringComparison.Ordinal);
            if (index1 >= 0)
            {
                int index2 = s.IndexOf('"', index1 + 5);
                if (index2 > index1 + 5)
                    return s.Substring(index1 + 5, index2 - (index1 + 5));
            }
            index1 = s.IndexOf("href=\"", StringComparison.Ordinal);
            if (index1 >= 0)
            {
                int index2 = s.IndexOf('"', index1 + 6);
                if (index2 > index1 + 6)
                    return s.Substring(index1 + 6, index2 - (index1 + 6));
            }
            return s;
        }

        /** Open a URL. */
        public void openURL(string url)
        {
            if (IJ.debugMode) IJ.log("DragAndDrop.openURL: " + url);
            if (!string.IsNullOrEmpty(url))
                IJ.open(url);
        }

        public void openFile(System.IO.FileInfo f)
        {
            if (f != null)
                openFile(f.FullName);
        }

        /** Open a file. If it's a directory, open all images as a stack. */
        public void openFile(string path)
        {
            if (IJ.debugMode) IJ.log("DragAndDrop.openFile: " + path);
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                string fullPath = Path.GetFullPath(path);
                if (Directory.Exists(fullPath))
                {
                    if (openAsVirtualStack)
                        IJ.run("Image Sequence...", "open=[" + fullPath + "] sort use");
                    else
                        openDirectory(fullPath);
                }
                else if (File.Exists(fullPath))
                {
                    if (openAsVirtualStack && (fullPath.EndsWith(".tif", StringComparison.OrdinalIgnoreCase) || fullPath.EndsWith(".tiff", StringComparison.OrdinalIgnoreCase)))
                    {
                        new FileInfoVirtualStack().run(fullPath);
                    }
                    else if (openAsVirtualStack && fullPath.EndsWith(".avi", StringComparison.OrdinalIgnoreCase))
                    {
                        IJ.run("AVI...", "open=[" + fullPath + "] use");
                    }
                    else if (openAsVirtualStack && fullPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    {
                        ImageProcessor ip = new TextReader().open(fullPath);
                        if (ip != null)
                            new ImagePlus(Path.GetFileName(fullPath), ip).Show();
                    }
                    else
                    {
                        Recorder.recordOpen(fullPath);
                        new Opener().openAndAddToRecent(fullPath);
                    }
                    string parent = Path.GetDirectoryName(fullPath) ?? "";
                    OpenDialog.setLastDirectory(IJ.addSeparator(parent));
                    OpenDialog.setLastName(Path.GetFileName(fullPath));
                    OpenDialog.setDefaultDirectory(parent);
                }
                else
                {
                    IJ.log("File not found: " + fullPath);
                }
            }
            catch (Exception e)
            {
                if (!Macro.MACRO_CANCELED.Equals(e.Message, StringComparison.Ordinal))
                    IJ.handleException(e);
            }
        }

        private static void openDirectory(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string dir = IJ.addSeparator(path);
            string[] names = Directory.GetFiles(dir);
            for (int i = 0; i < names.Length; i++)
                names[i] = Path.GetFileName(names[i]);
            names = new FolderOpener().trimFileList(names);
            if (names == null || names.Length == 0)
                return;
            var fo = new FolderOpener();
            fo.setDirectory(dir);
            fo.run("");
        }
    }
}
