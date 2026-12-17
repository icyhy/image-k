using System;
using System.Diagnostics;
using System.IO;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Plugin
{
    /** Implements miscellaneous Edit/Window/Stack utility commands. */
    public class SimpleCommands : PlugIn
    {
        private static readonly string[] choices = { "Locked Image", "Clipboard", "Undo Buffer" };
        private static int choiceIndex = 0;

        public void run(string arg)
        {
            arg = arg ?? "";
            if (arg.Equals("import"))
                new Opener().open();
            else if (arg.Equals("table"))
                new Opener().open();
            else if (arg.Equals("rename"))
                rename();
            else if (arg.Equals("reset"))
                reset();
            else if (arg.Equals("about"))
                IJ.showMessage("\"About Plugins\" Submenu", "Plugins packaged as DLLs/macros can add entries to this submenu.");
            else if (arg.Equals("install"))
                IJ.showMessage("Installation", IJ.URL + "/docs/install/windows.html");
            else if (arg.Equals("set"))
                setSliceLabel();
            else if (arg.Equals("remove"))
                removeStackLabels();
            else if (arg.Equals("itor"))
                imageToResults();
            else if (arg.Equals("rtoi"))
                resultsToImage();
            else if (arg.Equals("invert"))
                invertAllLuts();
            else if (arg.Equals("measure"))
                measureStack();
            else if (arg.StartsWith("showdir", StringComparison.Ordinal))
                showDirectory(arg.Replace("showdir", ""));
            else if (arg.Equals("search"))
                IJ.run("Find Commands...");
            else if (arg.Equals("fonts"))
                new Text().run("");
        }

        private static void reset()
        {
            GenericDialog gd = new GenericDialog("Reset");
            gd.addChoice("Reset:", choices, choices[choiceIndex]);
            gd.showDialog();
            if (gd.wasCanceled()) return;
            choiceIndex = gd.getNextChoiceIndex();
            switch (choiceIndex)
            {
                case 0:
                    ImagePlus imp = WindowManager.getCurrentImage();
                    if (imp != null)
                    {
                        imp.Unlock();
                        IJ.ShowStatus("\"" + imp.getTitle() + "\" is now unlocked");
                    }
                    break;
                case 1:
                    ImagePlus.resetClipboard();
                    IJ.ShowStatus("Clipboard reset");
                    break;
                case 2:
                    Undo.setup(Undo.NOTHING, null);
                    IJ.ShowStatus("Undo reset");
                    break;
            }
        }

        private static void rename()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            GenericDialog gd = new GenericDialog("Rename");
            gd.addStringField("Title:", imp.getTitle(), 30);
            gd.showDialog();
            if (!gd.wasCanceled())
                imp.setTitle(gd.getNextString());
        }

        private static void setSliceLabel()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            ImageStack stack = imp.getStack();
            int n = imp.getCurrentSlice();
            string label = stack.getSliceLabel(n);
            string label2 = label ?? "";
            GenericDialog gd = new GenericDialog("Set Slice Label (" + n + ")");
            gd.addStringField("Label:", label2, 30);
            gd.showDialog();
            if (!gd.wasCanceled())
            {
                label2 = gd.getNextString();
                if (label2 != null && !label2.Equals(label, StringComparison.Ordinal))
                {
                    if (label2.Length == 0)
                        label2 = null;
                    stack.setSliceLabel(label2, n);
                    imp.setProp("Slice_Label", label2);
                    imp.repaintWindow();
                }
            }
        }

        private static void removeStackLabels()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            ImageStack stack = imp.getStack();
            int size = imp.getStackSize();
            for (int i = 1; i <= size; i++)
                stack.setSliceLabel(null, i);
            if (size == 1)
                imp.setProp("Slice_Label", null);
            imp.repaintWindow();
        }

        private static void imageToResults()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            ResultsTable rt = ResultsTable.createTableFromImage(imp.getProcessor());
            if (rt != null)
            {
                Analyzer.setResultsTable(rt);
                if (IJ.GetInstance() != null)
                    rt.show("Results");
            }
        }

        private static void resultsToImage()
        {
            ResultsTable rt = ResultsTable.getResultsTable();
            if (rt == null || rt.size() == 0)
            {
                IJ.error("Results to Image", "The Results table is empty");
                return;
            }
            ImageProcessor ip = rt.getTableAsImage();
            if (ip == null) return;
            ImagePlus res = new ImagePlus("Results Table", ip);
            if (IJ.GetInstance() != null)
                res.Show();
        }

        private static void invertAllLuts()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            if (imp is CompositeImage ci)
            {
                LUT[] luts = ci.getLuts();
                for (int i = 0; i < luts.Length; i++)
                    luts[i] = luts[i].createInvertedLut();
                ci.setLuts(luts);
                ci.updateAndDraw();
            }
            else
            {
                imp.getProcessor().invertLut();
                imp.updateAndDraw();
            }
        }

        private static void measureStack()
        {
            ImagePlus imp = IJ.getImage();
            if (imp == null) return;
            if (imp.isLocked())
            {
                IJ.ShowStatus("Image is locked: \"" + imp.getTitle() + "\"");
                IJ.beep();
                return;
            }
            int saveSlice = imp.getCurrentSlice();
            Analyzer analyzer = new Analyzer(imp);
            for (int i = 1; i <= imp.getStackSize(); i++)
            {
                imp.setSlice(i);
                analyzer.measure();
            }
            imp.setSlice(saveSlice);
            if (IJ.GetInstance() != null)
                Analyzer.getResultsTable().show("Results");
        }

        private static void showDirectory(string arg)
        {
            string key = (arg ?? "").ToLowerInvariant();
            string path = IJ.getDirectory(key);
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                IJ.error("Show Folder", "Folder not found: " + key);
                return;
            }
            if (IJ.GetInstance() != null)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(path) { UseShellExecute = true };
                    System.Diagnostics.Process.Start(psi);
                }
                catch (Exception e)
                {
                    IJ.error("Show Folder", e.Message);
                }
            }
        }
    }
}
