using System;
using System.Threading;
using ImageK.Gui;
using ImageK.Measure;

namespace ImageK.Plugin
{
    /** This plugin animates stacks and steps through slices/positions. */
    public class Animator : PlugIn
    {
        private static double animationRate = Prefs.getDouble(Prefs.FPS, 7.0);
        private static int firstFrame = 0, lastFrame = 0;
        private ImagePlus imp;
        private StackWindow swin;
        private int slice;
        private int nSlices;

        public void run(string arg)
        {
            imp = IJ.getImage();
            if (imp == null) return;
            arg = arg ?? "";
            nSlices = imp.getStackSize();
            if (nSlices < 2)
            {
                IJ.error("Stack required.");
                return;
            }
            if (imp.isLocked())
            {
                IJ.beep();
                IJ.ShowStatus("Image is locked: \"" + imp.getTitle() + "\"");
                return;
            }
            ImageWindow win = imp.getWindow();
            slice = imp.getCurrentSlice();
            IJ.register(typeof(Animator));

            if (arg.Equals("set"))
            {
                setSlice();
                return;
            }
            if ((win == null || !(win is StackWindow)) && !arg.Equals("options"))
            {
                if (arg.Equals("next"))
                    imp.setSlice(Math.Min(nSlices, imp.getCurrentSlice() + 1));
                else if (arg.Equals("previous"))
                    imp.setSlice(Math.Max(1, imp.getCurrentSlice() - 1));
                if (win != null) imp.updateStatusbarValue();
                return;
            }
            swin = win as StackWindow;

            if (arg.Equals("options"))
            {
                doOptions();
                return;
            }
            if (arg.Equals("start"))
            {
                startAnimation();
                return;
            }
            if (arg.Equals("stop"))
            {
                stopAnimation();
                return;
            }
            if (arg.Equals("next"))
            {
                if (Prefs.reverseNextPreviousOrder)
                    changeSlice(1);
                else
                    nextSlice();
                return;
            }
            if (arg.Equals("previous"))
            {
                if (Prefs.reverseNextPreviousOrder)
                    changeSlice(-1);
                else
                    previousSlice();
            }
        }

        void stopAnimation()
        {
            if (swin != null)
                swin.setAnimate(false);
            IJ.wait(500 + (int)(1000.0 / Math.Max(1.0, animationRate)));
        }

        void startAnimation()
        {
            if (swin == null) return;
            int first = firstFrame, last = lastFrame;
            if (first < 1 || first > nSlices || last < 1 || last > nSlices)
            {
                first = 1;
                last = nSlices;
            }
            if (swin.getAnimate())
            {
                stopAnimation();
                return;
            }
            swin.setAnimate(true);
            long nextTime = Environment.TickCount64;
            int sliceIncrement = 1;
            Calibration cal = imp.getCalibration();
            if (cal.fps != 0.0)
                animationRate = cal.fps;
            if (animationRate < 0.1)
            {
                animationRate = 1.0;
                cal.fps = animationRate;
            }
            int frames = imp.getNFrames();
            int slices = imp.getNSlices();

            if (imp.isDisplayedHyperStack() && frames > 1)
            {
                int frame = imp.getFrame();
                first = 1;
                last = frames;
                while (swin.getAnimate())
                {
                    long time = Environment.TickCount64;
                    if (time < nextTime)
                        IJ.wait((int)(nextTime - time));
                    else
                        Thread.Yield();
                    nextTime += (long)(1000.0 / animationRate);
                    frame += sliceIncrement;
                    if (frame < first) { frame = first + 1; sliceIncrement = 1; }
                    if (frame > last)
                    {
                        if (cal.loop) { frame = last - 1; sliceIncrement = -1; }
                        else { frame = first; sliceIncrement = 1; }
                    }
                    if (imp.isLocked()) return;
                    imp.setPosition(imp.getChannel(), imp.getSlice(), frame);
                    imp.updateStatusbarValue();
                }
                return;
            }

            if (imp.isDisplayedHyperStack() && slices > 1)
            {
                slice = imp.getSlice();
                first = 1;
                last = slices;
                while (swin.getAnimate())
                {
                    long time = Environment.TickCount64;
                    if (time < nextTime)
                        IJ.wait((int)(nextTime - time));
                    else
                        Thread.Yield();
                    nextTime += (long)(1000.0 / animationRate);
                    slice += sliceIncrement;
                    if (slice < first) { slice = first + 1; sliceIncrement = 1; }
                    if (slice > last)
                    {
                        if (cal.loop) { slice = last - 1; sliceIncrement = -1; }
                        else { slice = first; sliceIncrement = 1; }
                    }
                    if (imp.isLocked()) return;
                    imp.setPosition(imp.getChannel(), slice, imp.getFrame());
                    imp.updateStatusbarValue();
                }
                return;
            }

            while (swin.getAnimate())
            {
                long time = Environment.TickCount64;
                if (time < nextTime)
                    IJ.wait((int)(nextTime - time));
                else
                    Thread.Yield();
                nextTime += (long)Math.Round(1000.0 / animationRate);
                slice += sliceIncrement;
                if (slice < first) { slice = first + 1; sliceIncrement = 1; }
                if (slice > last)
                {
                    if (cal.loop) { slice = last - 1; sliceIncrement = -1; }
                    else { slice = first; sliceIncrement = 1; }
                }
                if (imp.isLocked()) return;
                imp.setSlice(slice);
                imp.updateStatusbarValue();
            }
        }

        void doOptions()
        {
            if (firstFrame < 1 || firstFrame > nSlices || lastFrame < 1 || lastFrame > nSlices)
            {
                firstFrame = 1;
                lastFrame = nSlices;
            }
            if (imp.isDisplayedHyperStack())
            {
                int frames = imp.getNFrames();
                int slices = imp.getNSlices();
                firstFrame = 1;
                if (frames > 1) lastFrame = frames;
                else if (slices > 1) lastFrame = slices;
            }
            bool start = swin != null && !swin.getAnimate();
            Calibration cal = imp.getCalibration();
            if (cal.fps != 0.0)
                animationRate = cal.fps;
            else if (cal.frameInterval != 0.0 && "sec".Equals(cal.getTimeUnit()))
                animationRate = 1.0 / cal.frameInterval;
            int decimalPlaces = (int)animationRate == animationRate ? 0 : 3;
            GenericDialog gd = new GenericDialog("Animation Options");
            gd.addNumericField("Speed (0.1-1000 fps):", animationRate, decimalPlaces);
            if (!imp.isDisplayedHyperStack())
            {
                gd.addNumericField("First Frame:", firstFrame, 0);
                gd.addNumericField("Last Frame:", lastFrame, 0);
            }
            gd.addCheckbox("Loop Back and Forth", cal.loop);
            gd.addCheckbox("Start Animation", start);
            gd.showDialog();
            if (gd.wasCanceled())
            {
                if (firstFrame == 1 && lastFrame == nSlices)
                {
                    firstFrame = 0;
                    lastFrame = 0;
                }
                return;
            }
            double speed = gd.getNextNumber();
            if (!imp.isDisplayedHyperStack())
            {
                firstFrame = (int)gd.getNextNumber();
                lastFrame = (int)gd.getNextNumber();
            }
            if (firstFrame == 1 && lastFrame == nSlices)
            {
                firstFrame = 0;
                lastFrame = 0;
            }
            cal.loop = gd.getNextBoolean();
            Calibration.setLoopBackAndForth(cal.loop);
            start = gd.getNextBoolean();
            if (speed > 1000.0) speed = 1000.0;
            animationRate = speed;
            if (animationRate != 0.0)
                cal.fps = animationRate;
            if (start && swin != null && !swin.getAnimate())
                startAnimation();
        }

        void nextSlice()
        {
            bool hyperstack = imp.isDisplayedHyperStack();
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            if (hyperstack && channels > 1 && !((slices > 1 || frames > 1) && (IJ.controlKeyDown() || IJ.spaceBarDown() || IJ.altKeyDown())))
            {
                int c = Math.Min(channels, imp.getChannel() + 1);
                swin.setPosition(c, imp.getSlice(), imp.getFrame());
            }
            else if (hyperstack && slices > 1 && !(frames > 1 && IJ.altKeyDown()))
            {
                int z = Math.Min(slices, imp.getSlice() + 1);
                swin.setPosition(imp.getChannel(), z, imp.getFrame());
            }
            else if (hyperstack && frames > 1)
            {
                int t = Math.Min(frames, imp.getFrame() + 1);
                swin.setPosition(imp.getChannel(), imp.getSlice(), t);
            }
            else
            {
                slice += IJ.altKeyDown() ? 10 : 1;
                if (slice > nSlices) slice = nSlices;
                imp.setSlice(slice);
            }
            imp.updateStatusbarValue();
        }

        void previousSlice()
        {
            bool hyperstack = imp.isDisplayedHyperStack();
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            if (hyperstack && channels > 1 && !((slices > 1 || frames > 1) && (IJ.controlKeyDown() || IJ.spaceBarDown() || IJ.altKeyDown())))
            {
                int c = Math.Max(1, imp.getChannel() - 1);
                swin.setPosition(c, imp.getSlice(), imp.getFrame());
            }
            else if (hyperstack && slices > 1 && !(frames > 1 && IJ.altKeyDown()))
            {
                int z = Math.Max(1, imp.getSlice() - 1);
                swin.setPosition(imp.getChannel(), z, imp.getFrame());
            }
            else if (hyperstack && frames > 1)
            {
                int t = Math.Max(1, imp.getFrame() - 1);
                swin.setPosition(imp.getChannel(), imp.getSlice(), t);
            }
            else
            {
                slice -= IJ.altKeyDown() ? 10 : 1;
                if (slice < 1) slice = 1;
                imp.setSlice(slice);
            }
            imp.updateStatusbarValue();
        }

        void changeSlice(int pn)
        {
            bool hyperstack = imp.isDisplayedHyperStack();
            int channels = imp.getNChannels();
            int slices = imp.getNSlices();
            int frames = imp.getNFrames();
            if (swin != null && swin.getAnimate() && (channels * slices * frames == Math.Max(channels, Math.Max(slices, frames))))
            {
                stopAnimation();
                return;
            }
            if (hyperstack)
            {
                int c = imp.getChannel(), z = imp.getSlice(), t = imp.getFrame();
                if (frames > 1)
                    t = Math.Clamp(t + pn, 1, frames);
                else if (slices > 1)
                    z = Math.Clamp(z + pn, 1, slices);
                else if (channels > 1)
                    c = Math.Clamp(c + pn, 1, channels);
                swin.setPosition(c, z, t);
            }
            else
            {
                slice = Math.Clamp(slice + (IJ.altKeyDown() ? pn * 10 : pn), 1, nSlices);
                imp.setSlice(slice);
            }
            imp.updateStatusbarValue();
        }

        void setSlice()
        {
            if (imp.isDisplayedHyperStack() || imp.isHyperStack())
            {
                GenericDialog gd = new GenericDialog("Set Position");
                int c = imp.getChannel();
                int z = imp.getSlice();
                int t = imp.getFrame();
                gd.addNumericField("Channel:", c, 0);
                gd.addNumericField("Slice:", z, 0);
                gd.addNumericField("Frame:", t, 0);
                gd.showDialog();
                if (!gd.wasCanceled())
                {
                    c = (int)gd.getNextNumber();
                    z = (int)gd.getNextNumber();
                    t = (int)gd.getNextNumber();
                    imp.setPosition(c, z, t);
                }
            }
            else
            {
                GenericDialog gd = new GenericDialog("Set Slice");
                gd.addNumericField("Slice (1-" + nSlices + "):", slice, 0);
                gd.showDialog();
                if (!gd.wasCanceled())
                {
                    int newSlice = (int)gd.getNextNumber();
                    imp.setSlice(newSlice);
                }
            }
        }

        public static double getFrameRate()
        {
            return animationRate;
        }
    }
}
