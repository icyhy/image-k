using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Windows.Forms;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Plugin.Frame;
using IOFileInfo = ImageK.IO.FileInfo;

namespace ImageK.Plugin
{
    /** Opens TIFFs, ZIP compressed TIFFs, DICOMs, GIFs, JPEGs, and text/macro files using a URL. */
    public class URLOpener : PlugIn
    {
        private static string url = IJ.URL2 + "/images/clown.gif";
        private ImagePlus? lastOpened;

        public void run(string urlOrName)
        {
            urlOrName ??= "";
            if (IJ.debugMode) IJ.log("URLOpener.run: " + urlOrName);

            if (!string.IsNullOrEmpty(urlOrName))
            {
                if (urlOrName == "cache")
                {
                    cacheSampleImages();
                }
                else if (urlOrName.EndsWith("StartupMacros.txt", StringComparison.Ordinal))
                {
                    openTextFile(urlOrName, true);
                }
                else
                {
                    long startTicks = DateTime.Now.Ticks;
                    string resolved = resolveImageURL(urlOrName);
                    ImagePlus imp = new ImagePlus(resolved);
                    openAndTrackImage(imp, resolved, startTicks);
                }
                return;
            }

            var gd = new GenericDialog("Enter a URL");
            gd.setInsets(10, 32, 0);
            gd.addMessage("Enter URL of an image, macro or web page", null, Color.DarkGray);
            gd.addStringField("URL:", url, 45);
            gd.showDialog();
            if (gd.wasCanceled())
                return;

            url = (gd.getNextString() ?? "").Trim();
            if (!url.Contains("://", StringComparison.Ordinal))
                url = "http://" + url;

            if (url.EndsWith("/", StringComparison.Ordinal))
                IJ.runPlugIn("ImageK.Plugin.BrowserLauncher", url.Substring(0, url.Length - 1));
            else if (url.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                     url.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) ||
                     url.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
                     url.Contains(".html#", StringComparison.OrdinalIgnoreCase) ||
                     noExtension(url))
                IJ.runPlugIn("ImageK.Plugin.BrowserLauncher", url);
            else if (url.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                     url.EndsWith(".ijm", StringComparison.OrdinalIgnoreCase) ||
                     url.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                     url.EndsWith(".java", StringComparison.OrdinalIgnoreCase))
                openTextFile(url, false);
            else
            {
                IJ.ShowStatus("Opening: " + url);
                long startTicks = DateTime.Now.Ticks;
                ImagePlus imp = new ImagePlus(url);
                openAndTrackImage(imp, url, startTicks);
            }
            IJ.register(typeof(URLOpener));
        }

        public ImagePlus? getLastOpenedImage() => lastOpened;

        private void openAndTrackImage(ImagePlus imp, string resolvedUrl, long startTicks)
        {
            if (imp == null || imp.getWidth() == 0)
                return;

            if (IJ.recording())
                Recorder.recordCall("imp = IJ.openImage(\"" + resolvedUrl + "\");");
            if (imp.getType() == ImagePlus.COLOR_RGB)
                Opener.convertGrayJpegTo8Bits(imp);

            WindowManager.CheckForDuplicateName = true;
            IOFileInfo? fi = imp.getOriginalFileInfo();
            if (fi != null && fi.fileType == IOFileInfo.RGB48)
            {
                imp = new CompositeImage(imp, IJ.COMPOSITE);
            }
            else if (imp.getNChannels() > 1 && fi != null && fi.description != null && fi.description.Contains("mode=", StringComparison.Ordinal))
            {
                int mode = IJ.COLOR;
                if (fi.description.Contains("mode=composite", StringComparison.Ordinal))
                    mode = IJ.COMPOSITE;
                else if (fi.description.Contains("mode=gray", StringComparison.Ordinal))
                    mode = IJ.GRAYSCALE;
                imp = new CompositeImage(imp, mode);
            }

            if (fi != null && string.IsNullOrEmpty(fi.url))
            {
                fi.url = resolvedUrl;
                imp.setFileInfo(fi);
            }

            lastOpened = imp;
            if (IJ.GetInstance() != null || IJ.isMacro())
                imp.Show(Opener.getLoadRate((double)startTicks / TimeSpan.TicksPerMillisecond, imp));
            else
                WindowManager.setTempCurrentImage(imp);

            string? title = imp.getTitle();
            if (title != null && (title.StartsWith("flybrain", StringComparison.Ordinal) || title.StartsWith("t1-head", StringComparison.Ordinal)))
                imp.setSlice(imp.getStackSize() / 2);
        }

        public static string resolveImageURL(string urlOrName)
        {
            return urlOrName.IndexOf("://", StringComparison.Ordinal) > 0
                ? urlOrName
                : Prefs.getImagesURL() + urlOrName;
        }

        private static bool noExtension(string targetUrl)
        {
            if (targetUrl.Contains(".jpg?", StringComparison.OrdinalIgnoreCase) ||
                targetUrl.Contains(".jpeg?", StringComparison.OrdinalIgnoreCase) ||
                targetUrl.Contains(".png?", StringComparison.OrdinalIgnoreCase))
                return false;
            int lastSlash = targetUrl.LastIndexOf('/');
            if (lastSlash == -1) lastSlash = 0;
            int lastDot = targetUrl.LastIndexOf('.');
            return lastDot == -1 || lastDot < lastSlash || (targetUrl.Length - lastDot) > 6;
        }

        private static void openTextFile(string urlString, bool install)
        {
            string? text = null;
            try
            {
                if (urlString.StartsWith("file:/", StringComparison.OrdinalIgnoreCase))
                {
                    string localPath = new Uri(urlString).LocalPath;
                    text = File.ReadAllText(localPath);
                }
                else if (Opener.UrlDownloaderOverride != null)
                {
                    byte[]? data = Opener.UrlDownloaderOverride(urlString);
                    if (data != null)
                        text = System.Text.Encoding.UTF8.GetString(data);
                }
                else
                {
                    using var client = new HttpClient();
                    text = client.GetStringAsync(urlString).GetAwaiter().GetResult();
                }
            }
            catch (Exception e)
            {
                if (!(install && urlString.EndsWith("StartupMacros.txt", StringComparison.Ordinal)))
                    IJ.error("URL Opener", e.Message);
                text = null;
            }

            if (text == null)
                return;

            if (install)
            {
                new MacroInstaller().install(text);
            }
            else
            {
                int index = urlString.LastIndexOf('/');
                string name = index >= 0 && index < urlString.Length - 1
                    ? urlString.Substring(index + 1)
                    : urlString;
                new Editor().create(name, text);
            }
        }

        private static void cacheSampleImages()
        {
            string[] names = getSampleImageNames();
            if (names.Length == 0)
                return;

            string dir = Path.Combine(IJ.getDirectory("imagej") ?? "", "samples");
            if (!Directory.Exists(dir))
            {
                try { Directory.CreateDirectory(dir); }
                catch
                {
                    IJ.error("Unable to create directory:\n \n" + dir);
                    return;
                }
            }

            using var client = new HttpClient();
            for (int i = 0; i < names.Length; i++)
            {
                IJ.ShowStatus($"{i + 1}/{names.Length} ({names[i]})");
                string targetUrl = resolveImageURL(names[i]);
                try
                {
                    byte[]? data = Opener.UrlDownloaderOverride != null
                        ? Opener.UrlDownloaderOverride(targetUrl)
                        : client.GetByteArrayAsync(targetUrl).GetAwaiter().GetResult();
                    if (data == null) continue;
                    string fileName = Path.GetFileName(names[i]);
                    File.WriteAllBytes(Path.Combine(dir, fileName), data);
                }
                catch (Exception e)
                {
                    IJ.log(names[i] + ": " + e.Message);
                }
            }
            IJ.ShowStatus("");
        }

        public static string[] getSampleImageNames()
        {
            Menus.ensureInitialized();
            MenuStrip? mbar = Menus.getMenuBar();
            var commands = Menus.getCommands();
            if (mbar == null || commands == null)
                return Array.Empty<string>();

            ToolStripMenuItem? samplesMenu = null;
            foreach (ToolStripItem item in mbar.Items)
            {
                if (item is ToolStripMenuItem fileMenu && fileMenu.Text == "File")
                {
                    foreach (ToolStripItem sub in fileMenu.DropDownItems)
                    {
                        if (sub is ToolStripMenuItem sm && sm.Text == "Open Samples")
                        {
                            samplesMenu = sm;
                            break;
                        }
                    }
                    break;
                }
            }
            if (samplesMenu == null)
                return Array.Empty<string>();

            var list = new List<string>();
            foreach (ToolStripItem item in samplesMenu.DropDownItems)
            {
                if (item is not ToolStripMenuItem menuItem)
                    continue;
                string label = menuItem.Text ?? "";
                if (label.Contains("Cache Sample Images", StringComparison.Ordinal))
                    continue;
                if (!commands.TryGetValue(label, out object? cmdObj) || cmdObj is not string cmd)
                    continue;
                string[] parts = cmd.Split('"');
                if (parts.Length == 3)
                    list.Add(parts[1]);
            }
            return list.ToArray();
        }
    }
}
