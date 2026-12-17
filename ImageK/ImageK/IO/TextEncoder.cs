using System.IO;
using System.Text;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.IO
{
    /** Saves an image described by an ImageProcessor object as a tab-delimited text file. */
    public class TextEncoder
    {
        private readonly ImageProcessor ip;
        private readonly Calibration cal;
        private readonly int precision;
        private string delimiter = "\t";

        public TextEncoder(ImageProcessor ip, Calibration cal, int precision)
        {
            this.ip = ip;
            this.cal = cal;
            this.precision = precision;
        }

        public void write(Stream outStream)
        {
            using StreamWriter pw = new StreamWriter(outStream, new UTF8Encoding(false), 8192, leaveOpen: true);
            bool calibrated = cal != null && cal.calibrated();
            ip.setCalibrationTable(calibrated ? cal.getCTable() : null);
            bool intData = !calibrated && ((ip is ByteProcessor) || (ip is ShortProcessor));
            int width = ip.getWidth();
            int height = ip.getHeight();
            int inc = height / 20;
            if (inc < 1) inc = 1;
            double value;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    value = ip.getPixelValue(x, y);
                    if (intData)
                        pw.Write((int)value);
                    else
                        pw.Write(IJ.d2s(value, precision));
                    if (x != (width - 1))
                        pw.Write(delimiter);
                }
                pw.WriteLine();
                if (y % inc == 0) IJ.showProgress((double)y / height);
            }
            pw.Flush();
            IJ.showProgress(1.0);
        }

        public void setDelimiter(string delimiter)
        {
            this.delimiter = delimiter;
        }
    }
}
