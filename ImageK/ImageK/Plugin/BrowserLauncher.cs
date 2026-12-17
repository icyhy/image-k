using System;
using System.Diagnostics;
using ImageK.Macros;

namespace ImageK.Plugin
{
    /** This plugin implements the commands in the Help/ImageJ Website submenu
        by opening URLs in the user's default web browser. */
    public class BrowserLauncher : PlugIn
    {
        /** Optional hook to intercept launched URLs without spawning a browser process. */
        public static Func<string, bool>? UrlLauncherOverride;

        public void run(string arg)
        {
            string url = arg;
            if (string.IsNullOrWhiteSpace(url))
            {
                string options = Macro.GetOptions();
                if (!string.IsNullOrWhiteSpace(options))
                    url = options.Trim().Trim('"');
            }
            if (string.IsNullOrWhiteSpace(url))
                url = IJ.URL;
            openURL(url);
        }

        /** Opens the specified URL in the default browser. */
        public static void openURL(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            url = url.Trim();
            if (url.Contains("%version", StringComparison.Ordinal))
                url = url.Replace("%version", IJ.getVersion(), StringComparison.Ordinal);

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                url = "http://" + url;
            }

            if (UrlLauncherOverride != null)
            {
                UrlLauncherOverride(url);
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new ProcessStartInfo(url)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception e)
            {
                IJ.log("BrowserLauncher: " + e.Message);
            }
        }
    }
}
