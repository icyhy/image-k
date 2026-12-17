#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/16 11:51:57
 * 版本：V1.0.0
 * 描述：
 *
 * ----------------------------------------------------------------
 * 修改人：
 * 时间：
 * 修改说明：
 *
 * 版本：V1.0.1
 *----------------------------------------------------------------*/
#endregion << 版 本 注 释 >>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ImageK.Process;

namespace ImageK.Plugin.Frame
{
    public class ContrastPlot:Panel
    {
        const int WIDTH = 128, HEIGHT = 64;
        public double defaultMin = 0;
        public double defaultMax = 255;
        public double min = 0;
        public double max = 255;
        int[] histogram;
        int hmax;
        Image os;
        Graphics osg;
        Color color = Color.Gray;
        double scale = Prefs.getGuiScale();
        int _width = WIDTH;
        int _height = HEIGHT;

        public ContrastPlot()
        {
            // addMouseListener(this);
            if (scale > 1.0)
            {
                _width = (int)(_width * scale);
                _height = (int)(_height * scale);
            }

            this.Width = _width + 1;
            this.Height = _height + 1;
        }

        public void setHistogram(ImageStatistics stats, Color color)
        {
            this.color = color;
            if (stats == null || stats.Histogram == null || stats.Histogram.Length != 256)
            {
                histogram = null;
                os?.Dispose();
                os = null;
                return;
            }
            histogram = (int[])stats.Histogram.Clone();
            int maxCount = 0;
            int mode = 0;
            for (int i = 0; i < 256; i++)
            {
                if (histogram[i] > maxCount)
                {
                    maxCount = histogram[i];
                    mode = i;
                }
            }
            int maxCount2 = 0;
            for (int i = 0; i < 256; i++)
            {
                if ((histogram[i] > maxCount2) && (i != mode))
                    maxCount2 = histogram[i];
            }
            hmax = stats.maxCount;
            if ((hmax > (maxCount2 * 2)) && (maxCount2 != 0))
            {
                hmax = (int)(maxCount2 * 1.5);
                histogram[mode] = hmax;
            }
            os?.Dispose();
            os = null;
        }

        private static int ClampCoord(double v, int fallback)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                return fallback;
            return Math.Clamp((int)v, -10000, 10000);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            base.OnPaint(e);
            int x1, y1, x2, y2;
            if (defaultMax <= defaultMin)
            {
                x1 = 0;
                y1 = _height;
                x2 = _width;
                y2 = 0;
            }
            else
            {
                double scale = (double)_width / (defaultMax - defaultMin);
                double slope = 0.0;
                if (max != min)
                    slope = _height / (max - min);
                if (min >= defaultMin)
                {
                    x1 = ClampCoord(scale * (min - defaultMin), 0);
                    y1 = _height;
                }
                else
                {
                    x1 = 0;
                    if (max > min)
                        y1 = ClampCoord(_height - (defaultMin - min) * slope, _height);
                    else
                        y1 = _height;
                }
                if (max <= defaultMax)
                {
                    x2 = ClampCoord(scale * (max - defaultMin), _width);
                    y2 = 0;
                }
                else
                {
                    x2 = _width;
                    if (max > min)
                        y2 = ClampCoord(_height - (defaultMax - min) * slope, 0);
                    else
                        y2 = 0;
                }
            }
            if (histogram != null)
            {
                if (os == null && hmax > 0)
                {
                    os = new Bitmap(_width, _height);
                    using (osg = Graphics.FromImage(os))
                    using (var whiteBrush = new SolidBrush(Color.White))
                    using (var pen = new Pen(color))
                    {
                        osg.FillRectangle(whiteBrush, 0, 0, _width, _height);
                        double scale2 = _width / 256.0;
                        for (int i = 0; i < 256; i++)
                        {
                            int x = (int)(i * scale2);
                            int barHeight = (int)(((long)_height * histogram[i]) / hmax);
                            osg.DrawLine(pen, x, _height, x, _height - barHeight);
                        }
                    }
                    osg = null;
                }
                if (os != null)
                {
                    g.DrawImage(os, 0, 0);
                }
                else
                {
                    using var whiteBrush = new SolidBrush(Color.White);
                    g.FillRectangle(whiteBrush, 0, 0, _width, _height);
                }
            }
            else
            {
                using var whiteBrush = new SolidBrush(Color.White);
                g.FillRectangle(whiteBrush, 0, 0, _width, _height);
            }

            using var bgPen = new Pen(Color.Black);
            g.DrawLine(bgPen, x1, y1, x2, y2);
            g.DrawLine(bgPen, x2, _height - 5, x2, _height);
            g.DrawRectangle(bgPen, 0, 0, _width, _height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                os?.Dispose();
                os = null;
            }
            base.Dispose(disposing);
        }
    }
}
