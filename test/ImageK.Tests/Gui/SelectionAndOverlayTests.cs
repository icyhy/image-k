using System;
using System.Drawing;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Process;

namespace ImageK.Tests.Gui;

internal static class SelectionAndOverlayTests
{
    [TestCase("Wand traces 16-bit 32-bit RGB tolerance and skips inner holes")]
    public static void WandMultiTypeAndInnerHoleRejection()
    {
        // 16-bit unsigned values > 32767 with tolerance
        var sp = new ShortProcessor(10, 10);
        short[] spix = (short[])sp.getPixels();
        for (int i = 0; i < spix.Length; i++)
            spix[i] = 1000;
        for (int y = 3; y <= 6; y++)
            for (int x = 2; x <= 5; x++)
                spix[y * 10 + x] = unchecked((short)40000);
        spix[4 * 10 + 4] = unchecked((short)40250);

        var wand16 = new Wand(sp);
        wand16.autoOutline(3, 4, 500.0, Wand.FOUR_CONNECTED);
        TestAssert.Equal(true, wand16.npoints >= 4);
        var roi16 = new PolygonRoi(wand16.xpoints, wand16.ypoints, wand16.npoints, Roi.TRACED_ROI);
        TestAssert.Equal(new Rectangle(2, 3, 4, 4), roi16.getBounds());

        // 32-bit float with NaN handling
        var fp = new FloatProcessor(8, 8);
        float[] fpix = (float[])fp.getPixels();
        for (int i = 0; i < fpix.Length; i++)
            fpix[i] = float.NaN;
        for (int y = 2; y <= 4; y++)
            for (int x = 2; x <= 4; x++)
                fpix[y * 8 + x] = 1.5f;
        var wandFloat = new Wand(fp);
        wandFloat.autoOutline(0, 0, 0.1, Wand.EIGHT_CONNECTED);
        TestAssert.Equal(0, wandFloat.npoints);
        wandFloat.autoOutline(3, 3, 0.1, Wand.EIGHT_CONNECTED);
        TestAssert.Equal(new Rectangle(2, 2, 3, 3), new PolygonRoi(wandFloat.xpoints, wandFloat.ypoints, wandFloat.npoints, Roi.TRACED_ROI).getBounds());

        // RGB exact match vs gray tolerance
        var cp = new ColorProcessor(8, 8);
        cp.setColor(Color.Blue);
        cp.fill();
        cp.setColor(Color.Red);
        cp.setRoi(2, 2, 3, 3);
        cp.fill();
        var wandRgb = new Wand(cp);
        wandRgb.autoOutline(3, 3, 0.0, Wand.FOUR_CONNECTED);
        TestAssert.Equal(new Rectangle(2, 2, 3, 3), new PolygonRoi(wandRgb.xpoints, wandRgb.ypoints, wandRgb.npoints, Roi.TRACED_ROI).getBounds());

        // Outer ring with inner hole: clicking left of the hole at (2, 4) must outline outer ring, not inner hole
        var ring = new ByteProcessor(10, 10);
        for (int y = 1; y <= 7; y++)
            for (int x = 1; x <= 7; x++)
                ring.putPixel(x, y, 255);
        for (int y = 3; y <= 5; y++)
            for (int x = 3; x <= 5; x++)
                ring.putPixel(x, y, 0);
        var wandRing = new Wand(ring);
        wandRing.autoOutline(2, 4, 0.0, Wand.EIGHT_CONNECTED);
        TestAssert.Equal(new Rectangle(1, 1, 7, 7), new PolygonRoi(wandRing.xpoints, wandRing.ypoints, wandRing.npoints, Roi.TRACED_ROI).getBounds());
    }

    [TestCase("BinaryInterpolator and RoiInterpolator interpolate intermediate slices")]
    public static void BinaryAndRoiInterpolatorsInterpolateSlices()
    {
        var r1 = new Roi(2, 2, 10, 10);
        r1.setPosition(1);
        var r5 = new Roi(6, 6, 10, 10);
        r5.setPosition(5);

        var generated = RoiInterpolator.interpolateRois(new[] { r1, r5 });
        TestAssert.Equal(true, generated != null);
        TestAssert.Equal(3, generated.Count);
        TestAssert.Equal(2, generated[0].getPosition());
        TestAssert.Equal(3, generated[1].getPosition());
        TestAssert.Equal(4, generated[2].getPosition());
        Rectangle mid = generated[1].getBounds();
        TestAssert.Equal(4, mid.X);
        TestAssert.Equal(4, mid.Y);
        TestAssert.Equal(10, mid.Width);
        TestAssert.Equal(10, mid.Height);
    }

    [TestCase("SpecifyROI and Straightener create exact ROIs and straighten thick lines")]
    public static void SpecifyRoiAndStraightenerOperateCorrectly()
    {
        var imp = new ImagePlus("spec", new ByteProcessor(30, 30));
        IJ.run(imp, "Specify...", "width=12 height=8 x=10 y=14 centered");
        Roi r = imp.getRoi();
        TestAssert.Equal(true, r != null);
        TestAssert.Equal(Roi.RECTANGLE, r.getType());
        TestAssert.Equal(new Rectangle(4, 10, 12, 8), r.getBounds());

        IJ.run(imp, "Specify...", "width=10 height=10 x=5 y=6 oval");
        TestAssert.Equal(Roi.OVAL, imp.getRoi().getType());
        TestAssert.Equal(new Rectangle(5, 6, 10, 10), imp.getRoi().getBounds());

        // Straighten a horizontal stripe along y=10 with width=3
        var bp = new ByteProcessor(24, 24);
        for (int x = 0; x < 24; x++)
        {
            bp.putPixel(x, 9, 80);
            bp.putPixel(x, 10, 200);
            bp.putPixel(x, 11, 80);
        }
        var stripeImp = new ImagePlus("stripe", bp);
        var line = new Line(2, 10, 14, 10);
        stripeImp.setRoi(line);
        var straight = new Straightener().straighten(stripeImp, line, 3);
        TestAssert.Equal(true, straight != null);
        TestAssert.Equal(3, straight.getHeight());
        TestAssert.Equal(true, straight.getWidth() >= 12);
        TestAssert.Equal(true, Math.Abs(straight.getPixelValue(5, 1) - 200f) < 2f);
        TestAssert.Equal(true, Math.Abs(straight.getPixelValue(5, 0) - 80f) < 2f);
        TestAssert.Equal(true, Math.Abs(straight.getPixelValue(5, 2) - 80f) < 2f);
    }

    [TestCase("Colors RoiProperties OverlayCommands and OverlayLabels update ROI and overlay state")]
    public static void ColorsRoiPropertiesAndOverlayCommandsWorkEndToEnd()
    {
        Color decodedHex = Colors.decode("#ff8040", Color.Empty);
        TestAssert.Equal("#ff8040", Colors.colorToString(decodedHex));
        Color decodedAlpha = Colors.decode("#80ff0000", Color.Empty);
        TestAssert.Equal("#80ff0000", Colors.colorToString(decodedAlpha));
        TestAssert.Equal("red", Colors.colorToString(Colors.decode("red", Color.Empty)));
        TestAssert.Equal("none", Colors.colorToString(Colors.decode("none", Color.Red)));

        var ovStack = new ImageStack(20, 20);
        ovStack.addSlice("1", new ByteProcessor(20, 20));
        ovStack.addSlice("2", new ByteProcessor(20, 20));
        var imp = new ImagePlus("ov", ovStack);
        imp.setRoi(new Roi(3, 4, 6, 5));

        IJ.run(imp, "Properties... ", "name=cellA position=2 group=3 stroke=#ff8040 width=3 fill=#4000ffff");
        Roi roi = imp.getRoi();
        TestAssert.Equal("cellA", roi.getName());
        TestAssert.Equal(2, roi.getPosition());
        TestAssert.Equal(3, roi.getGroup());
        TestAssert.Equal(3f, roi.getStrokeWidth());
        TestAssert.Equal("#ff8040", Colors.colorToString(roi.getStrokeColor()));
        TestAssert.Equal("#4000ffff", Colors.colorToString(roi.getFillColor()));

        IJ.run(imp, "Add Selection...", null);
        Overlay ov = imp.getOverlay();
        TestAssert.Equal(true, ov != null);
        TestAssert.Equal(1, ov.size());

        IJ.run(imp, "Hide Overlay", null);
        TestAssert.Equal(true, imp.getHideOverlay());
        IJ.run(imp, "Show Overlay", null);
        TestAssert.Equal(false, imp.getHideOverlay());

        IJ.run(imp, "Labels...", "color=yellow font=18 show use bold");
        TestAssert.Equal(true, ov.getDrawLabels());
        TestAssert.Equal(true, ov.getDrawNames());
        TestAssert.Equal(Color.Yellow.ToArgb(), ov.getLabelColor().ToArgb());

        ResultsTable table = OverlayCommands.createRoiTable(ov.toArray());
        TestAssert.Equal(1, table.size());
        TestAssert.Equal("cellA", table.getStringValue("Name", 0));
        TestAssert.Equal(2.0, table.getValue("Pos", 0));

        IJ.run(imp, "Remove Overlay", null);
        TestAssert.Equal(true, imp.getOverlay() == null);
    }
}
