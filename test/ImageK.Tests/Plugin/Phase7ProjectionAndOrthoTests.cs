using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Plugin;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class Phase7ProjectionAndOrthoTests
{
    [TestCase("Projector 3D Project creates expected stack projections along Y, X, and Z axes")]
    public static void TestProjector8BitAllAxesAndMethods()
    {
        try
        {
            const int w = 16, h = 16, d = 8;
            var stack = new ImageStack(w, h);
            for (int z = 1; z <= d; z++)
            {
                var bp = new ByteProcessor(w, h);
                if (z >= 3 && z <= 6)
                {
                    for (int y = 6; y < 10; y++)
                        for (int x = 6; x < 10; x++)
                            bp.set(x, y, 200);
                }
                stack.addSlice($"z{z}", bp);
            }
            var imp = new ImagePlus("vol8", stack);

            // Y-Axis Brightest Point without depth cueing (interior=0): 0..90 step 30 => 4 slices
            WindowManager.setTempCurrentImage(imp);
            IJ.run("3D Project...",
                "projection=[Brightest Point] axis=Y-Axis slice=1 initial=0 total=90 rotation=30 lower=1 upper=255 opacity=0 surface=100 interior=0");
            ImagePlus projY = WindowManager.getTempCurrentImage();
            TestAssert.True(projY != null && projY != imp, "Expected 3D Project Y-Axis result");
            TestAssert.Equal(4, projY!.getStackSize());
            TestAssert.Equal(h, projY.getHeight());
            TestAssert.True(projY.getWidth() >= w, "Expected projwidth >= w");
            int maxY = 0;
            byte[] yPix = (byte[])projY.getStack().getPixels(1);
            for (int i = 0; i < yPix.Length; i++)
                if (yPix[i] > maxY) maxY = yPix[i];
            TestAssert.Equal(200, maxY);

            // Y-Axis Brightest Point with 50% interior depth cueing: expected depth-cued max = 144
            WindowManager.setTempCurrentImage(imp);
            IJ.run("3D Project...",
                "projection=[Brightest Point] axis=Y-Axis slice=1 initial=0 total=90 rotation=30 lower=1 upper=255 opacity=0 surface=100 interior=50");
            ImagePlus projYCue = WindowManager.getTempCurrentImage();
            TestAssert.True(projYCue != null && projYCue != imp, "Expected depth-cued Y-Axis result");
            int maxYCue = 0;
            byte[] yCuePix = (byte[])projYCue!.getStack().getPixels(1);
            for (int i = 0; i < yCuePix.Length; i++)
                if (yCuePix[i] > maxYCue) maxYCue = yCuePix[i];
            TestAssert.Equal(144, maxYCue);

            // X-Axis Mean Value: 0..60 step 30 => 3 slices
            WindowManager.setTempCurrentImage(imp);
            IJ.run("3D Project...",
                "projection=[Mean Value] axis=X-Axis slice=1 initial=0 total=60 rotation=30 lower=1 upper=255 opacity=0 surface=100 interior=0");
            ImagePlus projX = WindowManager.getTempCurrentImage();
            TestAssert.True(projX != null && projX != imp, "Expected 3D Project X-Axis result");
            TestAssert.Equal(3, projX!.getStackSize());
            TestAssert.Equal(w, projX.getWidth());
            int maxX = 0;
            byte[] xPix = (byte[])projX.getStack().getPixels(1);
            for (int i = 0; i < xPix.Length; i++)
                if (xPix[i] > maxX) maxX = xPix[i];
            TestAssert.Equal(200, maxX);

            // Z-Axis Nearest Point with opacity=0 & surface=0 (no surface cue attenuation): 0..60 step 30 => 3 slices
            WindowManager.setTempCurrentImage(imp);
            IJ.run("3D Project...",
                "projection=[Nearest Point] axis=Z-Axis slice=1 initial=0 total=60 rotation=30 lower=1 upper=255 opacity=0 surface=0 interior=0");
            ImagePlus projZ = WindowManager.getTempCurrentImage();
            TestAssert.True(projZ != null && projZ != imp, "Expected 3D Project Z-Axis result");
            TestAssert.Equal(3, projZ!.getStackSize());
            int maxZ = 0;
            byte[] zPix = (byte[])projZ.getStack().getPixels(1);
            for (int i = 0; i < zPix.Length; i++)
                if (zPix[i] > maxZ) maxZ = zPix[i];
            TestAssert.Equal(200, maxZ);
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("Projector handles RGB stack projection and z-interpolation scaling")]
    public static void TestProjectorRGBAndInterpolate()
    {
        try
        {
            // RGB stack
            const int w = 12, h = 12, d = 4;
            var rgbStack = new ImageStack(w, h);
            for (int z = 1; z <= d; z++)
            {
                var cp = new ColorProcessor(w, h);
                if (z == 2 || z == 3)
                {
                    for (int y = 4; y < 8; y++)
                        for (int x = 4; x < 8; x++)
                            cp.set(x, y, Color.FromArgb(255, 210, 40, 20).ToArgb());
                }
                rgbStack.addSlice($"rgb{z}", cp);
            }
            var rgbImp = new ImagePlus("volRGB", rgbStack);
            WindowManager.setTempCurrentImage(rgbImp);
            IJ.run("3D Project...",
                "projection=[Brightest Point] axis=Y-Axis slice=1 initial=0 total=60 rotation=30 lower=1 upper=255 opacity=0 surface=0 interior=0");
            ImagePlus rgbProj = WindowManager.getTempCurrentImage();
            TestAssert.True(rgbProj != null && rgbProj != rgbImp, "Expected RGB 3D projection");
            TestAssert.Equal(24, rgbProj!.getBitDepth());
            TestAssert.Equal(3, rgbProj.getStackSize());
            int maxRed = 0;
            int[] rgbPix = (int[])rgbProj.getStack().getPixels(1);
            for (int i = 0; i < rgbPix.Length; i++)
            {
                int r = (rgbPix[i] >> 16) & 0xff;
                if (r > maxRed) maxRed = r;
            }
            TestAssert.Equal(210, maxRed);

            // 8-bit zScale interpolate
            var stack8 = new ImageStack(10, 10);
            for (int z = 1; z <= 4; z++)
            {
                var bp = new ByteProcessor(10, 10);
                bp.set(5, 5, 180);
                stack8.addSlice($"s{z}", bp);
            }
            var imp8 = new ImagePlus("volInterp", stack8);
            WindowManager.setTempCurrentImage(imp8);
            IJ.run("3D Project...",
                "projection=[Brightest Point] axis=Y-Axis slice=2 initial=0 total=30 rotation=30 lower=1 upper=255 opacity=0 surface=100 interior=50 interpolate");
            ImagePlus interpProj = WindowManager.getTempCurrentImage();
            TestAssert.True(interpProj != null && interpProj != imp8, "Expected interpolated 3D projection");
            TestAssert.Equal(2, interpProj!.getStackSize());
            TestAssert.Equal(10, interpProj.getHeight());
        }
        finally
        {
            WindowManager.setTempCurrentImage(null);
        }
    }

    [TestCase("Orthogonal_Views slices 8-bit and 16-bit stacks, tracks crossLoc/overlays, and supports rotateYZ/flipXZ")]
    public static void TestOrthogonalViews8Bit16BitAndCrossLoc()
    {
        bool prevRotateYZ = Prefs.rotateYZ;
        bool prevFlipXZ = Prefs.flipXZ;
        try
        {
            Prefs.rotateYZ = false;
            Prefs.flipXZ = false;

            const int w = 12, h = 10, d = 6;
            var stack8 = new ImageStack(w, h);
            for (int z = 1; z <= d; z++)
            {
                var bp = new ByteProcessor(w, h);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        bp.set(x, y, (byte)((x + y * 10 + (z - 1) * 20) & 0xff));
                stack8.addSlice($"z{z}", bp);
            }
            var imp8 = new ImagePlus("ortho8", stack8);

            Orthogonal_Views.start(imp8);
            Orthogonal_Views ov = Orthogonal_Views.getInstance();
            TestAssert.True(ov != null, "Expected Orthogonal_Views instance");

            ImagePlus xz = ov!.getXZImage();
            ImagePlus yz = ov.getYZImage();
            TestAssert.True(xz != null && yz != null, "Expected XZ and YZ images");
            TestAssert.Equal(w, xz!.getWidth());
            TestAssert.Equal(d, xz.getHeight());
            TestAssert.Equal(d, yz!.getWidth());
            TestAssert.Equal(h, yz.getHeight());

            ov.setCrossLoc(3, 4, 2); // slice 3 (0-based z=2)
            int[] loc = ov.getCrossLoc();
            TestAssert.Equal(3, loc[0]);
            TestAssert.Equal(4, loc[1]);
            TestAssert.Equal(2, loc[2]);

            byte expectedVal = (byte)((3 + 4 * 10 + 2 * 20) & 0xff); // 83
            TestAssert.Equal(expectedVal, (byte)xz.getProcessor().get(3, 2));
            TestAssert.Equal(expectedVal, (byte)yz.getProcessor().get(2, 4));

            // Crosshair overlays present on XY, XZ, YZ
            TestAssert.True(imp8.getOverlay() != null && imp8.getOverlay().getIndex("|OV|") >= 0, "Expected |OV| on XY");
            TestAssert.True(xz.getOverlay() != null && xz.getOverlay().getIndex("|OV|") >= 0, "Expected |OV| on XZ");
            TestAssert.True(yz.getOverlay() != null && yz.getOverlay().getIndex("|OV|") >= 0, "Expected |OV| on YZ");

            // Static helpers
            int[] ids = Orthogonal_Views.getImageIDs();
            TestAssert.Equal(3, ids.Length);
            TestAssert.Equal(imp8.getID(), ids[0]);
            TestAssert.Equal(yz.getID(), ids[1]);
            TestAssert.Equal(xz.getID(), ids[2]);
            TestAssert.True(Orthogonal_Views.isOrthoViewsImage(imp8));
            TestAssert.True(Orthogonal_Views.isOrthoViewsImage(xz));
            TestAssert.True(Orthogonal_Views.isOrthoViewsImage(yz));

            Orthogonal_Views.stop();
            TestAssert.True(Orthogonal_Views.getInstance() == null, "Expected instance cleared after stop()");
            TestAssert.True(imp8.getOverlay() == null || imp8.getOverlay().getIndex("|OV|") < 0,
                "Expected |OV| removed after stop()");

            // Test rotateYZ + flipXZ with 16-bit stack
            Prefs.rotateYZ = true;
            Prefs.flipXZ = true;
            var stack16 = new ImageStack(w, h);
            for (int z = 1; z <= d; z++)
            {
                var sp = new ShortProcessor(w, h);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        sp.set(x, y, x * 100 + y * 10 + z);
                stack16.addSlice($"z{z}", sp);
            }
            var imp16 = new ImagePlus("ortho16", stack16);
            Orthogonal_Views.start(imp16);
            ov = Orthogonal_Views.getInstance();
            TestAssert.True(ov != null, "Expected 16-bit Orthogonal_Views instance");
            ov!.setCrossLoc(5, 7, 1); // zIndex=1 -> slice 2
            xz = ov.getXZImage();
            yz = ov.getYZImage();
            // When rotateYZ=true, YZ dimensions are (h, d)
            TestAssert.Equal(h, yz.getWidth());
            TestAssert.Equal(d, yz.getHeight());
            int expected16 = 5 * 100 + 7 * 10 + 2; // 572
            // When flipXZ=true, zIndex=1 maps to row (d - 1 - 1) = d - 2 = 4 in both XZ and rotated YZ
            TestAssert.Equal(expected16, xz.getProcessor().get(5, d - 2));
            TestAssert.Equal(expected16, yz.getProcessor().get(7, d - 2));
        }
        finally
        {
            Orthogonal_Views.stop();
            Prefs.rotateYZ = prevRotateYZ;
            Prefs.flipXZ = prevFlipXZ;
            WindowManager.setTempCurrentImage(null);
        }
    }
}
