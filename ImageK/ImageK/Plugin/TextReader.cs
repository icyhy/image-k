using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;

namespace ImageK.Plugin
{
    /** This plugin opens a tab or comma delimeted text file as an image.
        Modified to accept commas as delimiters on 4/22/08 by
        Jay Unruh, Stowers Institute for Medical Research. */
    public class TextReader : PlugIn
    {
        int words = 0, chars = 0, lines = 0, width = 1;
        string directory, name, path;
        bool _hideErrorMessages;
        string firstTok;

        public void run(string arg)
        {
            if (showDialog())
            {
                IJ.ShowStatus("Opening: " + path);
                ImageProcessor ip = open(path);
                if (ip != null)
                    new ImagePlus(name, ip).Show();
            }
        }

        bool showDialog()
        {
            IO.OpenDialog od = new IO.OpenDialog("Open Text Image...", null);
            directory = od.GetDirectory();
            name = od.GetFileName();
            if (name != null)
                path = directory + name;
            return name != null;
        }

        /** Displays a file open dialog and opens the specified text file as a float image. */
        public ImageProcessor open()
        {
            if (showDialog())
                return open(path);
            else
                return null;
        }

        /** Opens the specified text file as a float image. */
        public ImageProcessor open(string path)
        {
            ImageProcessor ip = null;
            try
            {
                words = chars = lines = 0;
                width = 1;
                firstTok = null;
                using (StreamReader r = new StreamReader(path, Encoding.UTF8, true))
                {
                    countLines(r);
                }
                if (width * lines == 0)
                    return null;
                float[] pixels = new float[width * lines];
                ip = new FloatProcessor(width, lines, pixels, null);
                using (StreamReader r = new StreamReader(path, Encoding.UTF8, true))
                {
                    read(r, width * lines, pixels);
                }
                int firstRowNaNCount = 0;
                for (int i = 0; i < width; i++)
                {
                    if (i < pixels.Length && float.IsNaN(pixels[i]))
                        firstRowNaNCount++;
                }
                if (firstRowNaNCount == width && !("NaN".Equals(firstTok) || "nan".Equals(firstTok)))
                {
                    if (lines > 1)
                    {
                        ip.setRoi(0, 1, width, lines - 1);
                        ip = ip.crop();
                    }
                }
                ip.resetMinAndMax();
            }
            catch (IOException e)
            {
                string msg = e.Message;
                if (string.IsNullOrEmpty(msg))
                    msg = "" + e;
                IJ.showProgress(1.0);
                if (!_hideErrorMessages)
                    IJ.error("Text Reader", msg);
                ip = null;
            }
            return ip;
        }

        public void hideErrorMessages()
        {
            _hideErrorMessages = true;
        }

        /** Returns the file name. */
        public string getName()
        {
            return name;
        }

        private static bool isWordChar(char c)
        {
            return c == '+' || (c >= 45 && c <= 127);
        }

        private static List<string> tokenizeLine(string line)
        {
            var tokens = new List<string>();
            int i = 0, len = line.Length;
            while (i < len)
            {
                while (i < len && !isWordChar(line[i]))
                    i++;
                if (i >= len)
                    break;
                int start = i;
                while (i < len && isWordChar(line[i]))
                    i++;
                tokens.Add(line.Substring(start, i - start));
            }
            return tokens;
        }

        void countLines(StreamReader r)
        {
            int wordsInPreviousLine = 0;
            string line;
            while ((line = r.ReadLine()) != null)
            {
                var rowTokens = tokenizeLine(line);
                int wordsPerLine = rowTokens.Count;
                if (wordsPerLine == 0)
                    continue;
                lines++;
                if (lines == 1)
                    width = wordsPerLine;
                else if (wordsPerLine != wordsInPreviousLine)
                    throw new IOException("Line " + lines + " is not the same length as the first line.");
                wordsInPreviousLine = wordsPerLine;
                words += wordsPerLine;
                if (lines % 20 == 0 && width > 1 && lines <= width)
                    IJ.showProgress(((double)lines / width) / 2.0);
            }
        }

        void read(StreamReader r, int size, float[] pixels)
        {
            int i = 0;
            int inc = size / 20;
            if (inc < 1)
                inc = 1;
            string line;
            while ((line = r.ReadLine()) != null && i < size)
            {
                var rowTokens = tokenizeLine(line);
                for (int t = 0; t < rowTokens.Count && i < size; t++)
                {
                    string sval = rowTokens[t];
                    if (i == 0)
                        firstTok = sval;
                    pixels[i++] = (float)Tools.parseDouble(sval, double.NaN);
                    if (i % inc == 0)
                        IJ.showProgress(0.5 + ((double)i / size) / 2.0);
                }
            }
            IJ.showProgress(1.0);
        }
    }
}
