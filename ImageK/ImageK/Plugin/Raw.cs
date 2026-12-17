using System;
using System.IO;
using ImageK.IO;
using FileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** This plugin implements the File/Import/Raw command. */
    public class Raw : PlugIn
    {
        public void run(string arg)
        {
            OpenDialog od = new OpenDialog("Open Raw...", arg);
            string directory = od.GetDirectory();
            string fileName = od.GetFileName();
            if (fileName == null)
                return;
            ImportDialog d = new ImportDialog(fileName, directory);
            d.openImage();
        }

        /** Opens the image at 'filePath' using the format specified by 'fi'. */
        public static ImagePlus open(string filePath, FileInfo fi)
        {
            string parent = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(parent))
                fi.directory = IJ.addSeparator(parent);
            fi.fileName = Path.GetFileName(filePath);
            return new FileOpener(fi).openImage();
        }

        /** Opens all the images in the specified directory as a stack,
            using the format specified by 'fi'. */
        public static ImagePlus openAll(string directory, FileInfo fi)
        {
            ImagePlus imp = openAllVirtual(directory, fi);
            if (imp != null)
                return imp.duplicate();
            return null;
        }

        /** Opens all the images in the specified directory as a virtual stack,
            using the format specified by 'fi'. */
        public static ImagePlus openAllVirtual(string directory, FileInfo fi)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return null;
            string[] fullPaths = Directory.GetFiles(directory);
            string[] list = new string[fullPaths.Length];
            for (int i = 0; i < fullPaths.Length; i++)
                list[i] = Path.GetFileName(fullPaths[i]);
            FolderOpener fo = new FolderOpener();
            list = fo.trimFileList(list);
            list = fo.sortFileList(list);
            if (list == null || list.Length == 0)
                return null;
            directory = IJ.addSeparator(directory);
            FileInfo[] info = new FileInfo[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                info[i] = (FileInfo)fi.clone();
                info[i].directory = directory;
                info[i].fileName = list[i];
            }
            VirtualStack stack = new FileInfoVirtualStack(info);
            return new ImagePlus(directory, stack);
        }
    }
}
