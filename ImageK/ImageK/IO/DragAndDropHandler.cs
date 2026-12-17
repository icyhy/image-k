using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace ImageK.IO
{
    /** This class handles drag&drop onto file/directory dialogs and controls. */
    public class DragAndDropHandler
    {
        private readonly Control? targetControl;
        private readonly Action<string[]>? onFilesDropped;

        public bool MultiSelectionEnabled { get; set; }
        public bool DirectoriesOnly { get; set; }
        public bool SaveDialogMode { get; set; }
        public string? CurrentDirectory { get; private set; }
        public string? SelectedFile { get; private set; }
        public string[] SelectedFiles { get; private set; } = Array.Empty<string>();

        public DragAndDropHandler(Control? targetControl = null, Action<string[]>? onFilesDropped = null)
        {
            this.targetControl = targetControl;
            this.onFilesDropped = onFilesDropped;
            if (targetControl != null)
                attachTo(targetControl);
        }

        public DragAndDropHandler(bool multiSelection, bool directoriesOnly, Action<string[]>? onFilesDropped = null)
        {
            MultiSelectionEnabled = multiSelection;
            DirectoriesOnly = directoriesOnly;
            this.onFilesDropped = onFilesDropped;
        }

        public void attachTo(Control control)
        {
            if (control == null) return;
            control.AllowDrop = true;
            control.DragEnter += (_, e) =>
            {
                e.Effect = canImport(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            };
            control.DragDrop += (_, e) =>
            {
                importData(e.Data);
            };
        }

        /** Returns whether any of the transfer formats is supported */
        public bool canImport(IDataObject? data)
        {
            if (data == null) return false;
            foreach (string format in data.GetFormats())
            {
                if (isSupportedFormat(format))
                    return true;
            }
            return false;
        }

        public bool isSupportedFormat(string? format)
        {
            if (string.IsNullOrEmpty(format)) return false;
            return format.Equals(DataFormats.FileDrop, StringComparison.OrdinalIgnoreCase)
                || format.Equals(DataFormats.UnicodeText, StringComparison.OrdinalIgnoreCase)
                || format.Equals(DataFormats.Text, StringComparison.OrdinalIgnoreCase);
        }

        /** Imports the drag&drop file or list of files and updates selection state.
         *  Returns true if successful. */
        public bool importData(IDataObject? data)
        {
            if (data == null) return false;
            List<string> fileList = extractExistingFiles(data);
            if (fileList.Count == 0)
                return false;

            if (MultiSelectionEnabled)
            {
                string first = fileList[0];
                CurrentDirectory = Path.GetDirectoryName(first);
                SelectedFiles = fileList.ToArray();
                SelectedFile = first;
                if (targetControl is TextBox tb)
                    tb.Text = first;
                onFilesDropped?.Invoke(SelectedFiles);
                return true;
            }
            else
            {
                string file = fileList[0];
                if (DirectoriesOnly && File.Exists(file) && !Directory.Exists(file))
                    file = Path.GetDirectoryName(file) ?? file;
                if (SaveDialogMode && Directory.Exists(file))
                {
                    CurrentDirectory = file;
                }
                else
                {
                    SelectedFile = file;
                    SelectedFiles = new[] { file };
                    CurrentDirectory = Directory.Exists(file) ? file : Path.GetDirectoryName(file);
                    if (targetControl is TextBox tb)
                        tb.Text = file;
                }
                onFilesDropped?.Invoke(SelectedFiles);
                return true;
            }
        }

        public List<string> extractExistingFiles(IDataObject? data)
        {
            var fileList = new List<string>();
            if (data == null) return fileList;

            try
            {
                if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] dropPaths)
                {
                    foreach (string p in dropPaths)
                    {
                        if (!string.IsNullOrWhiteSpace(p) && (File.Exists(p) || Directory.Exists(p)))
                            fileList.Add(p);
                    }
                    if (fileList.Count > 0)
                        return fileList;
                }

                string? str = null;
                if (data.GetDataPresent(DataFormats.UnicodeText))
                    str = data.GetData(DataFormats.UnicodeText) as string;
                else if (data.GetDataPresent(DataFormats.Text))
                    str = data.GetData(DataFormats.Text) as string;

                if (!string.IsNullOrWhiteSpace(str))
                {
                    string[] strs = str.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string raw in strs)
                    {
                        string s = raw.Trim();
                        if (s.Length == 0) continue;
                        if (File.Exists(s) || Directory.Exists(s))
                        {
                            fileList.Add(s);
                            continue;
                        }
                        if (Uri.TryCreate(s, UriKind.Absolute, out Uri? uri) && uri.IsFile)
                        {
                            string local = uri.LocalPath;
                            if (File.Exists(local) || Directory.Exists(local))
                                fileList.Add(local);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                if (IJ.debugMode)
                    IJ.handleException(e);
            }
            return fileList;
        }
    }
}
