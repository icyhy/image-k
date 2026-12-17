using System;
using System.Drawing;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class FhtAndFftTests
{
    [TestCase("FHT 2D forward and inverse round-trip recovers image and fourier1D finds harmonic peak")]
    public static void Fht2DRoundTripAndFourier1D()
    {
        var fp = new FloatProcessor(32, 32);
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float val = (float)(50.0 + 20.0 * Math.Cos(2.0 * Math.PI * 3 * x / 32.0) + 10.0 * Math.Sin(2.0 * Math.PI * 5 * y / 32.0) + 0.5 * x);
                fp.setf(x, y, val);
            }
        }

        var fht = new FHT(fp);
        TestAssert.True(fht.powerOf2Size());
        fht.transform();

        ImageProcessor ps = fht.getPowerSpectrum();
        TestAssert.Equal(32, ps.getWidth());
        TestAssert.Equal(32, ps.getHeight());

        ImageStack cplx = fht.getComplexTransform();
        TestAssert.Equal(2, cplx.getSize());

        fht.inverseTransform();
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float diff = Math.Abs(fp.getf(x, y) - fht.getf(x, y));
                TestAssert.True(diff < 1e-3f, $"Mismatch at ({x},{y}): diff={diff}");
            }
        }

        float[] signal = new float[64];
        for (int i = 0; i < 64; i++)
            signal[i] = (float)(4.0 * Math.Cos(2.0 * Math.PI * 8 * i / 64.0));

        foreach (int win in new[] { FHT.NO_WINDOW, FHT.HAMMING, FHT.HANN, FHT.FLATTOP })
        {
            float[] spec = new FHT().fourier1D(signal, win);
            TestAssert.Equal(32, spec.Length);
            int maxIdx = 1;
            for (int k = 2; k < spec.Length; k++)
            {
                if (spec[k] > spec[maxIdx])
                    maxIdx = k;
            }
            TestAssert.Equal(8, maxIdx);
        }
    }

    [TestCase("FFT forward/inverse unpads non-power-of-two image and FFT.filter suppresses high frequencies")]
    public static void FftForwardInverseAndLowPassFilter()
    {
        var bp = new ByteProcessor(20, 16);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 20; x++)
                bp.set(x, y, 40 + x * 4 + y * 3);

        var srcImp = new ImagePlus("rect20x16", bp.duplicate());
        ImagePlus fftImp = FFT.forward(srcImp);
        TestAssert.Equal(32, fftImp.getWidth());
        TestAssert.Equal(32, fftImp.getHeight());

        ImagePlus invImp = FFT.inverse(fftImp);
        TestAssert.Equal(20, invImp.getWidth());
        TestAssert.Equal(16, invImp.getHeight());

        ImageProcessor rec = invImp.getProcessor();
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                float diff = Math.Abs(bp.get(x, y) - rec.getf(x, y));
                TestAssert.True(diff < 0.5f, $"Inverse FFT mismatch at ({x},{y}): {diff}");
            }
        }

        // High-frequency checkerboard pattern suppressed by low-pass mask
        var noisy = new ByteProcessor(32, 32);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                noisy.set(x, y, ((x + y) % 2 == 0) ? 180 : 80);

        var noisyImp = new ImagePlus("checker", noisy);
        double stdBefore = ImageStatistics.getStatistics(noisyImp.getProcessor(), Measurements.STD_DEV, null).stdDev;

        var lpMask = new ByteProcessor(32, 32);
        lpMask.setValue(255);
        lpMask.fillRect(12, 12, 8, 8);

        FFT.filter(noisyImp, lpMask);
        ImageStatistics afterStats = ImageStatistics.getStatistics(noisyImp.getProcessor(), Measurements.MEAN | Measurements.STD_DEV, null);
        TestAssert.True(afterStats.stdDev < stdBefore * 0.1, $"Expected stdDev drop, got {afterStats.stdDev} vs {stdBefore}");
        TestAssert.True(Math.Abs(afterStats.mean - 130.0) < 3.0);
    }

    [TestCase("Bandpass Filter via IJ.run smooths checkerboard noise and FFTMath correlates shifted impulse")]
    public static void BandpassFilterAndFftMathCorrelation()
    {
        var bp = new ByteProcessor(32, 32);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                bp.set(x, y, ((x + y) % 2 == 0) ? 200 : 60);

        var imp = new ImagePlus("bpTest", bp);
        double stdBefore = ImageStatistics.getStatistics(imp.getProcessor(), Measurements.STD_DEV, null).stdDev;

        IJ.run(imp, "Bandpass Filter...", "filter_large=40 filter_small=4 suppress=None tolerance=5");
        double stdAfter = ImageStatistics.getStatistics(imp.getProcessor(), Measurements.STD_DEV, null).stdDev;
        TestAssert.True(stdAfter < stdBefore * 0.25, $"Expected Bandpass Filter to attenuate checkerboard: {stdAfter} vs {stdBefore}");

        var fp1 = new FloatProcessor(32, 32);
        var fp2 = new FloatProcessor(32, 32);
        fp1.setf(10, 12, 100f);
        fp2.setf(15, 16, 100f);

        ImagePlus corr = FFTMath.doMath(new ImagePlus("a", fp1), new ImagePlus("b", fp2), FFTMath.CONJUGATE_MULTIPLY, true, "Corr");
        TestAssert.True(corr != null);
        ImageProcessor cp = corr!.getProcessor();
        int maxX = 0, maxY = 0;
        float maxVal = float.MinValue;
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float v = cp.getf(x, y);
                if (v > maxVal)
                {
                    maxVal = v;
                    maxX = x;
                    maxY = y;
                }
            }
        }
        // Center is (16,16); shift between (10,12) and (15,16) is (-5, -4) -> peak at (11, 12)
        TestAssert.Equal(11, maxX);
        TestAssert.Equal(12, maxY);
    }
}
