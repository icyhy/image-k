using System;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Macros;
using ImageK.Util;

namespace ImageK.Plugin
{
    /**
    This plugin, written by Jon Harmon, implements the File/Open Next command.
    It opens the "next" image in a directory, where "next" can be the
    succeeding or preceeding image in the directory list.
    */
    public class NextImageOpener : PlugIn
    {
        internal bool forward = true; // default browse direction is forward
        internal bool closeCurrent = true; // default behavior is to close current window
        internal ImagePlus imp0;

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("backward") || IJ.altKeyDown()) forward = false;
            if (arg.Equals("backwardsc"))
            {
                forward = false;
                closeCurrent = false;
            }
            if (arg.Equals("forwardsc"))
            {
                forward = true;
                closeCurrent = false;
            }

            // get current image; displays error and aborts if no image is open
            imp0 = IJ.getImage();
            if (imp0 == null)
            {
                IJ.noImage();
                return;
            }
            // get current image directory
            string currentPath = getDirectory(imp0);
            if (IJ.debugMode) IJ.log("OpenNext.currentPath:" + currentPath);
            if (currentPath == null)
            {
                IJ.error("Next Image", "Directory information for \"" + imp0.getTitle() + "\" not found.");
                return;
            }
            string nextPath = getNext(currentPath, getName(imp0), forward);
            if (IJ.debugMode) IJ.log("OpenNext.nextPath:" + nextPath);
            // open
            if (nextPath != null)
            {
                string rtn = open(nextPath);
                if (rtn == null)
                {
                    string next2 = getNext(currentPath, Path.GetFileName(nextPath), forward);
                    if (next2 != null)
                        open(next2);
                }
            }
        }

        internal string getDirectory(ImagePlus imp)
        {
            IO.FileInfo fi = imp.getOriginalFileInfo();
            if (fi == null) return null;
            string dir = fi.openNextDir;
            if (dir == null) dir = fi.directory;
            return dir;
        }

        internal string getName(ImagePlus imp)
        {
            string name = imp.getTitle();
            IO.FileInfo fi = imp.getOriginalFileInfo();
            if (fi != null)
            {
                if (fi.openNextName != null)
                    name = fi.openNextName;
                else if (fi.fileName != null)
                    name = fi.fileName;
            }
            return name;
        }

        internal string open(string nextPath)
        {
            int nImages = WindowManager.getImageCount();
            ImagePlus imp2 = IJ.openImage(nextPath);
            if (imp2 == null)
            {
                if (WindowManager.getImageCount() > nImages)
                    return "ok";
                else
                    return null;
            }
            if (imp0.changes)
            {
                string msg;
                string name = imp0.getTitle();
                if (name.Length > 22)
                    msg = "Save changes to\n" + "\"" + name + "\"?";
                else
                    msg = "Save changes to \"" + name + "\"?";
                YesNoCancelDialog d = new YesNoCancelDialog(imp0.getWindow(), "ImageJ", msg);
                if (d.cancelPressed())
                    return "Canceled";
                else if (d.yesPressed())
                {
                    FileSaver fs = new FileSaver(imp0);
                    if (!fs.save())
                        return "Canceled";
                }
                imp0.changes = false;
            }
            if (!(imp0 is CompositeImage) && (imp2.isComposite() || imp2.isHyperStack()))
            {
                // imp0.setImage(imp2) does not work if 'imp2' is composite and 'imp0' is not
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                    imp2.Show();
                else
                    WindowManager.setTempCurrentImage(imp2);
                if (closeCurrent)
                    imp0.close();
                imp0 = imp2;
            }
            else if (!closeCurrent)
            {
                if (IJ.GetInstance() != null || IJ.isMacro() || Interpreter.isBatchMode())
                    imp2.Show();
                else
                    WindowManager.setTempCurrentImage(imp2);
                imp0 = imp2;
            }
            else
            {
                imp0.setImage(imp2);
            }
            return "ok";
        }

        /** gets the next image name in a directory list */
        internal string getNext(string path, string imageName, bool isForward)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return null;
            string dirPath = IJ.addSeparator(path);
            string[] entries = Directory.GetFileSystemEntries(path);
            if (entries == null || entries.Length == 0)
            {
                IJ.log("getNext directory empty: " + path);
                return null;
            }
            string[] names = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
                names[i] = Path.GetFileName(entries[i]);
            StringSorter.sort(names);
            int thisfile = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].Equals(imageName))
                {
                    thisfile = i;
                    break;
                }
            }
            if (IJ.debugMode) IJ.log("OpenNext.thisfile:" + thisfile);
            if (thisfile == -1) return null; // can't find current image

            int candidate = thisfile + 1;
            if (!isForward) candidate = thisfile - 1;
            if (candidate < 0) candidate = names.Length - 1;
            if (candidate == names.Length) candidate = 0;
            // keep on going until an image file is found or we get back to beginning
            while (candidate != thisfile)
            {
                string nextPath = dirPath + names[candidate];
                if (IJ.debugMode) IJ.log("OpenNext: " + candidate + "  " + names[candidate]);
                bool canOpen = true;
                if (names[candidate].StartsWith(".") || Directory.Exists(nextPath))
                    canOpen = false;
                if (canOpen)
                {
                    Opener o = new Opener();
                    int type = o.getFileType(nextPath);
                    if (type == Opener.JAVA_OR_TEXT
                    || type == Opener.ROI || type == Opener.TEXT)
                        canOpen = false;
                }
                if (canOpen)
                    return nextPath;
                else
                {
                    if (isForward)
                        candidate++;
                    else
                        candidate--;
                    if (candidate < 0) candidate = names.Length - 1;
                    if (candidate == names.Length) candidate = 0;
                }
            }
            if (IJ.debugMode) IJ.log("OpenNext: Search failed");
            return null;
        }
    }
}
