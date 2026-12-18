using System;
using System.Drawing;
using System.Globalization;
using ImageK.Gui;
using ImageK.Plugin.Frame;

namespace ImageK.Plugin
{
    /// <summary>
    /// This plugin implements color name and hex conversion helpers from ImageJ's ij.plugin.Colors.
    /// </summary>
    public class Colors : PlugIn
    {
        public void run(string arg)
        {
            showDialog();
        }

        private void showDialog()
        {
            Color fgc = ToolBar.getForegroundColor();
            Color bgc = ToolBar.getBackgroundColor();
            Color sc = Roi.getColor();
            string fgColor = getColorName(fgc, "black");
            string bgColor = getColorName(bgc, "white");
            string selColor = getColorName(sc, "yellow");
            string[] allColors = colors2;
            GenericDialog gd = new GenericDialog("Colors");
            gd.addChoice("Foreground:", allColors, fgColor);
            gd.addChoice("Background:", allColors, bgColor);
            gd.addChoice("Selection:", allColors, selColor);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            fgColor = gd.getNextChoice();
            bgColor = gd.getNextChoice();
            selColor = gd.getNextChoice();
            ToolBar.setForegroundColor(getColor(fgColor, Color.Black));
            ToolBar.setBackgroundColor(getColor(bgColor, Color.White));
            Roi.setColor(getColor(selColor, Color.Yellow));
            if (Recorder.OnRecord)
                Recorder.setCommand(null);
        }
        public static string[] colors = { "red", "green", "blue", "magenta", "cyan", "yellow", "orange", "black", "white", "gray", "lightgray", "darkgray", "pink" };
        private static string[] colors2 = { "Red", "Green", "Blue", "Magenta", "Cyan", "Yellow", "Orange", "Black", "White", "Gray", "lightGray", "darkGray", "Pink" };

        public static string getColorName(Color c, string defaultName)
        {
            if (c.IsEmpty)
                return defaultName;
            bool useCapitalizedName = !string.IsNullOrEmpty(defaultName) && char.IsUpper(defaultName[0]);
            return getColorName(c, defaultName, useCapitalizedName);
        }

        /** For named colors, returns the name, or 'defaultName' if not a named color. */
        private static string getColorName(Color c, string defaultName, bool useCapitalizedName)
        {
            if (c.IsEmpty)
                return defaultName;
            string[] colorNames = useCapitalizedName ? colors2 : colors;
            int argb = c.ToArgb();
            if (argb == Color.Red.ToArgb()) return colorNames[0];
            if (argb == Color.Green.ToArgb() || argb == Color.Lime.ToArgb()) return colorNames[1];
            if (argb == Color.Blue.ToArgb()) return colorNames[2];
            if (argb == Color.Magenta.ToArgb()) return colorNames[3];
            if (argb == Color.Cyan.ToArgb()) return colorNames[4];
            if (argb == Color.Yellow.ToArgb()) return colorNames[5];
            if (argb == Color.Orange.ToArgb()) return colorNames[6];
            if (argb == Color.Black.ToArgb()) return colorNames[7];
            if (argb == Color.White.ToArgb()) return colorNames[8];
            if (argb == Color.Gray.ToArgb()) return colorNames[9];
            if (argb == Color.LightGray.ToArgb()) return colorNames[10];
            if (argb == Color.DarkGray.ToArgb()) return colorNames[11];
            if (argb == Color.Pink.ToArgb()) return colorNames[12];
            return defaultName;
        }

        /** For named colors, converts the name String to the corresponding color.
         *  Returns 'defaultColor' if the color has no name.
         *  Use 'decode' to also decode hex color names like "#ffff00". */
        public static Color getColor(string name, Color defaultColor)
        {
            if (name == null || name.Length < 2)
                return defaultColor;
            name = name.ToLowerInvariant();
            Color c = defaultColor;
            if (name.Contains(colors[7])) c = Color.Black;
            else if (name.Contains(colors[8])) c = Color.White;
            else if (name.Contains(colors[0])) c = Color.Red;
            else if (name.Contains(colors[2])) c = Color.Blue;
            else if (name.Contains(colors[5])) c = Color.Yellow;
            else if (name.Contains(colors[1])) c = Color.Lime; // Java Color.green is #00ff00 (CSS/WinForms Lime)
            else if (name.Contains(colors[3])) c = Color.Magenta;
            else if (name.Contains(colors[4])) c = Color.Cyan;
            else if (name.Contains(colors[6])) c = Color.Orange;
            else if (name.Contains(colors[12])) c = Color.Pink;
            else if (name.Contains(colors[9]) || name.Contains("grey"))
            {
                if (name.Contains("light")) c = Color.LightGray;
                else if (name.Contains("dark")) c = Color.DarkGray;
                else c = Color.Gray;
            }
            return c;
        }

        /** Converts a String with the color name or the hexadecimal representation
         *  of a color with 6 or 8 hex digits to a Color. */
        public static Color decode(string hexColor)
        {
            return decode(hexColor, Color.Gray);
        }

        public static Color decode(string hexColor, Color defaultColor)
        {
            if (hexColor == null || hexColor.Length < 2)
                return defaultColor;
            if (hexColor.Equals("none", StringComparison.OrdinalIgnoreCase))
                return Color.Empty;
            Color color = getColor(hexColor, Color.Empty);
            if (color.IsEmpty)
            {
                if (hexColor.StartsWith("#"))
                    hexColor = hexColor.Substring(1);
                else if (hexColor.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    hexColor = hexColor.Substring(2);
                int len = hexColor.Length;
                if (!(len == 6 || len == 8))
                    return defaultColor;
                if (!uint.TryParse(hexColor, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgba))
                    return defaultColor;
                if (len == 6)
                    rgba |= 0xff000000u;
                color = Color.FromArgb(unchecked((int)rgba));
            }
            return color;
        }

        /** Converts a Color into a lowercase string ("red", "green", "#aa55ff", etc.).
         *  If color is Empty, returns "none". */
        public static string colorToString(Color color)
        {
            if (color.IsEmpty || color.A == 0)
                return "none";
            string str = getColorName(color, null, false);
            if (str == null)
                str = "#" + getHexString(color);
            return str;
        }

        /** Converts a Color into a string ("Red", "Green", "#aa55ff", etc.).
         *  If color is Empty or transparent, returns "None". */
        public static string colorToString2(Color color)
        {
            if (color.IsEmpty || color.A == 0)
                return "None";
            string str = getColorName(color, null, true);
            if (str == null)
                str = "#" + getHexString(color);
            return str;
        }

        /** Returns the capitalized list of standard color names. */
        public static string[] getColors()
        {
            return getColors(null);
        }

        /** Returns the capitalized list of standard color names plus optional extra colors (with deduplication). */
        public static string[] getColors(params string[] moreColors)
        {
            var list = new System.Collections.Generic.List<string>();
            if (moreColors != null)
            {
                foreach (string s in moreColors)
                {
                    if (!string.IsNullOrEmpty(s) && !list.Contains(s))
                        list.Add(s);
                }
            }
            foreach (string s in colors2)
            {
                if (!list.Contains(s))
                    list.Add(s);
            }
            return list.ToArray();
        }

        /** Returns the 6-digit hex string such as "aa55ff" for opaque colors or
         *  8-digit like "80aa55ff" for other colors. */
        private static string getHexString(Color color)
        {
            uint rgb = unchecked((uint)color.ToArgb());
            bool isOpaque = (rgb & 0xff000000u) == 0xff000000u;
            if (isOpaque)
                return (rgb & 0x00ffffffu).ToString("x6", CultureInfo.InvariantCulture);
            return rgb.ToString("x8", CultureInfo.InvariantCulture);
        }

        /** Converts a hex string (e.g., "ff0000") into a Color. */
        public static Color hexToColor(string hex)
        {
            if (string.IsNullOrEmpty(hex))
                return Color.Empty;
            if (hex.StartsWith("#"))
                hex = hex.Substring(1);
            if (hex.Length != 6)
                return Color.Empty;
            int r = getRed(hex);
            int g = getGreen(hex);
            int b = getBlue(hex);
            if (r < 0 || g < 0 || b < 0)
                return Color.Empty;
            return Color.FromArgb(r, g, b);
        }

        /** Converts a 6-digit or 8-digit hex string into a Color. */
        public static Color hexToColor2(string hex)
        {
            if (string.IsNullOrEmpty(hex))
                return Color.Empty;
            if (hex.StartsWith("#"))
                hex = hex.Substring(1);
            if (hex.Length == 6)
                return hexToColor(hex);
            if (hex.Length != 8)
                return Color.Empty;
            if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint argb))
                return Color.Empty;
            return Color.FromArgb(unchecked((int)argb));
        }

        public static Color toColor(string str)
        {
            return decode(str, Color.Black);
        }

        public static int getRed(string hex)
        {
            return parseHexPair(hex, 0);
        }

        public static int getGreen(string hex)
        {
            return parseHexPair(hex, 2);
        }

        public static int getBlue(string hex)
        {
            return parseHexPair(hex, 4);
        }

        private static int parseHexPair(string hex, int offset)
        {
            if (string.IsNullOrEmpty(hex))
                return 0;
            if (hex.StartsWith("#"))
                hex = hex.Substring(1);
            if (hex.Length < offset + 2)
                return 0;
            return int.TryParse(hex.Substring(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v) ? v : 0;
        }

        /** Converts a wavelength (380-780 nm) into an approximate visible spectrum Color. */
        public static Color wavelengthToColor(double wavelength)
        {
            double gamma = 0.80;
            double r, g, b;
            if (wavelength >= 380 && wavelength < 440)
            {
                r = -(wavelength - 440) / (440 - 380);
                g = 0.0;
                b = 1.0;
            }
            else if (wavelength >= 440 && wavelength < 490)
            {
                r = 0.0;
                g = (wavelength - 440) / (490 - 440);
                b = 1.0;
            }
            else if (wavelength >= 490 && wavelength < 510)
            {
                r = 0.0;
                g = 1.0;
                b = -(wavelength - 510) / (510 - 490);
            }
            else if (wavelength >= 510 && wavelength < 580)
            {
                r = (wavelength - 510) / (580 - 510);
                g = 1.0;
                b = 0.0;
            }
            else if (wavelength >= 580 && wavelength < 645)
            {
                r = 1.0;
                g = -(wavelength - 645) / (645 - 580);
                b = 0.0;
            }
            else if (wavelength >= 645 && wavelength <= 780)
            {
                r = 1.0;
                g = 0.0;
                b = 0.0;
            }
            else
            {
                r = g = b = 0.0;
            }

            double factor;
            if (wavelength >= 380 && wavelength < 420)
                factor = 0.3 + 0.7 * (wavelength - 380) / (420 - 380);
            else if (wavelength >= 420 && wavelength <= 700)
                factor = 1.0;
            else if (wavelength > 700 && wavelength <= 780)
                factor = 0.3 + 0.7 * (780 - wavelength) / (780 - 700);
            else
                factor = 0.0;

            int ir = r == 0.0 ? 0 : (int)Math.Round(255.0 * Math.Pow(r * factor, gamma));
            int ig = g == 0.0 ? 0 : (int)Math.Round(255.0 * Math.Pow(g * factor, gamma));
            int ib = b == 0.0 ? 0 : (int)Math.Round(255.0 * Math.Pow(b * factor, gamma));
            return Color.FromArgb(ir, ig, ib);
        }
    }
}
