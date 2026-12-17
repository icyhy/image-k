using System;
using System.Collections.Generic;
using System.Globalization;
using ImageK.Gui;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin implements the Edit/Options/Proxy Settings command. */
    public class ProxySettings : PlugIn
    {
        private static readonly Dictionary<string, string> props = new Dictionary<string, string>();
        private string proxyhost = Prefs.get("proxy.server", "");
        private int proxyport = (int)Prefs.get("proxy.port", 8080);

        public void run(string arg)
        {
            string host = getProperty("http.proxyHost");
            if (host != null) proxyhost = host;
            string port = getProperty("http.proxyPort");
            if (port != null)
            {
                double portNumber = Tools.parseDouble(port);
                if (!double.IsNaN(portNumber))
                    proxyport = (int)portNumber;
            }
            if (!showDialog()) return;
            props["proxySet"] = !string.IsNullOrEmpty(proxyhost) ? "true" : "false";
            props["http.proxyHost"] = proxyhost;
            props["http.proxyPort"] = proxyport.ToString(CultureInfo.InvariantCulture);
            Prefs.set("proxy.server", proxyhost);
            Prefs.set("proxy.port", proxyport);
            string httpsHost = getProperty("https.proxyHost");
            if (string.IsNullOrEmpty(httpsHost))
                httpsHost = proxyhost;
            int httpsPort = proxyport;
            string httpsSystemPort = getProperty("https.proxyPort");
            if (httpsSystemPort != null)
            {
                double portNumber = Tools.parseDouble(httpsSystemPort);
                if (!double.IsNaN(portNumber))
                    httpsPort = (int)portNumber;
            }
            props["https.proxyHost"] = httpsHost;
            props["https.proxyPort"] = httpsPort.ToString(CultureInfo.InvariantCulture);
            props["java.net.useSystemProxies"] = Prefs.useSystemProxies ? "true" : "false";
            if (IJ.debugMode)
                logProperties();
        }

        public static string getProperty(string key)
        {
            return key != null && props.TryGetValue(key, out string value) ? value : null;
        }

        public void logProperties()
        {
            IJ.log("proxy set: " + getProperty("proxySet"));
            IJ.log("http proxy host: " + getProperty("http.proxyHost"));
            IJ.log("http proxy port: " + getProperty("http.proxyPort"));
            IJ.log("https proxy host: " + getProperty("https.proxyHost"));
            IJ.log("https proxy port: " + getProperty("https.proxyPort"));
            IJ.log("java.net.useSystemProxies: " + getProperty("java.net.useSystemProxies"));
        }

        private bool showDialog()
        {
            GenericDialog gd = new GenericDialog("Proxy Settings");
            gd.addStringField("Proxy server:", proxyhost, 15);
            gd.addNumericField("Port:", proxyport, 0);
            gd.addCheckbox("Or, use system proxy settings", Prefs.useSystemProxies);
            gd.addHelp(IJ.URL + "/docs/menus/edit.html#proxy");
            gd.showDialog();
            if (gd.wasCanceled())
                return false;
            proxyhost = gd.getNextString();
            proxyport = (int)gd.getNextNumber();
            Prefs.useSystemProxies = gd.getNextBoolean();
            return true;
        }
    }
}
