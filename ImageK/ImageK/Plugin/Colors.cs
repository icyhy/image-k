using System;
using System.Drawing;
using System.Globalization;

namespace ImageK.Plugin
{
    /// <summary>
    /// This plugin implements color name and hex conversion helpers from ImageJ's ij.plugin.Colors.
    /// </summary>
    public class Colors
    {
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
    }
}
