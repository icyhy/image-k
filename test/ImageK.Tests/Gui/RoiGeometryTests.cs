using ImageK.Gui;
using ImageK.Java;
using ImageK.Measure;
using ImageK.Process;

namespace ImageK.Tests.Gui;

internal static class RoiGeometryTests
{
    [TestCase("Rectangle Roi contains points using ImageJ pixel bounds")]
    public static void RectangleContainsUsesImageJPixelBounds()
    {
        var roi = new Roi(10, 20, 5, 4);

        TestAssert.True(roi.contains(10, 20));
        TestAssert.True(roi.contains(14, 23));
        TestAssert.True(!roi.contains(15, 23));
        TestAssert.True(!roi.contains(14, 24));
    }

    [TestCase("Oval Roi contains continuous points inside ellipse")]
    public static void OvalContainsPointUsesEllipseBoundary()
    {
        var roi = new OvalRoi(10, 20, 8, 6);

        TestAssert.True(roi.containsPoint(14.0, 23.0));
        TestAssert.True(!roi.containsPoint(10.0, 20.0));
        TestAssert.True(!roi.containsPoint(18.0, 23.0));
    }

    [TestCase("Oval Roi exposes float outline points")]
    public static void OvalFloatPolygonApproximatesEllipse()
    {
        var roi = new OvalRoi(10, 20, 8, 6);

        var polygon = roi.getFloatPolygon();

        TestAssert.True(polygon.npoints >= 12, "Expected an oval outline with multiple points.");
        for (var i = 0; i < polygon.npoints; i++)
        {
            TestAssert.True(polygon.xpoints[i] >= 10f && polygon.xpoints[i] <= 18f);
            TestAssert.True(polygon.ypoints[i] >= 20f && polygon.ypoints[i] <= 26f);
        }
    }

    [TestCase("Oval Roi getPolygon dispatches through Roi reference")]
    public static void OvalGetPolygonDispatchesThroughRoiReference()
    {
        Roi roi = new OvalRoi(10, 20, 8, 6);

        var polygon = roi.getPolygon();

        TestAssert.True(polygon.npoints > 4, $"Expected oval outline points, got {polygon.npoints}.");
        AssertPolygonWithinBounds(polygon, 10, 20, 18, 26);
        TestAssert.Equal(polygon.npoints, roi.size());
    }

    [TestCase("Oval Roi getPolygon traces mask outline for single pixel oval")]
    public static void OvalGetPolygonTracesMaskOutlineForSinglePixelOval()
    {
        var roi = new OvalRoi(10, 20, 1, 1);

        var polygon = roi.getPolygon();

        AssertPolygon(polygon, new[] { 11, 10, 10, 11 }, new[] { 21, 21, 20, 20 });
        TestAssert.Equal(4, roi.size());
    }

    [TestCase("Oval Roi drawPixels draws mask outline through Roi reference")]
    public static void OvalDrawPixelsDrawsMaskOutlineThroughRoiReference()
    {
        var processor = new ByteProcessor(8, 6);
        processor.setValue(255);
        var oval = new OvalRoi(1, 1, 5, 3);
        Roi roi = oval;
        var expected = new ByteProcessor(8, 6);
        expected.setValue(255);
        expected.drawPolygon(oval.getPolygon());

        roi.drawPixels(processor);

        AssertPixelsEqual(expected, processor);
    }

    [TestCase("Oval Roi drawPixels restores processor line width")]
    public static void OvalDrawPixelsRestoresProcessorLineWidth()
    {
        var processor = new ByteProcessor(6, 6);
        processor.setValue(255);
        processor.setLineWidth(4);
        var roi = new OvalRoi(1, 1, 3, 3);
        roi.setStrokeWidth(2f);

        roi.drawPixels(processor);

        TestAssert.Equal(4, processor.getLineWidth());
    }

    [TestCase("RotatedRectRoi exposes center line parameters and width")]
    public static void RotatedRectRoiExposesCenterLineParametersAndWidth()
    {
        var roi = new RotatedRectRoi(1.0, 1.0, 3.0, 1.0, 3.0);

        var parameters = roi.getParams();
        var polygon = roi.getFloatPolygon();

        AssertClose(1.0, parameters[0]);
        AssertClose(1.0, parameters[1]);
        AssertClose(3.0, parameters[2]);
        AssertClose(1.0, parameters[3]);
        AssertClose(3.0, parameters[4]);
        TestAssert.Equal(4, polygon.npoints);
    }

    [TestCase("EllipseRoi Feret values use exact major and minor axes")]
    public static void EllipseRoiFeretValuesUseExactMajorAndMinorAxes()
    {
        var ellipse = new EllipseRoi(2.0, 6.0, 12.0, 6.0, 0.4);

        AssertEllipseFeretValues(ellipse.getFeretValues());
        Roi roi = ellipse;
        AssertEllipseFeretValues(roi.getFeretValues());
    }

    [TestCase("ShapeRoi getPolygon dispatches through Roi reference")]
    public static void ShapeRoiGetPolygonDispatchesThroughRoiReference()
    {
        var source = new PolygonRoi(
            new[] { 10, 30, 20 },
            new[] { 10, 10, 25 },
            3,
            Roi.POLYGON);
        Roi roi = new ShapeRoi(source);

        var polygon = roi.getPolygon();

        AssertPolygon(polygon, new[] { 10, 30, 20 }, new[] { 10, 10, 25 });
        TestAssert.Equal(3, roi.size());
    }

    [TestCase("ShapeRoi getFloatPolygon exports Line2D endpoints")]
    public static void ShapeRoiGetFloatPolygonExportsLineEndpoints()
    {
        Shape source = new Line2D.Double(2.25, 3.5, 6.75, 7.25);
        var shape = new ShapeRoi(10, 20, source);

        var polygon = shape.getFloatPolygon();

        TestAssert.Equal(2, polygon.npoints);
        AssertClose(12.25, polygon.xpoints[0]);
        AssertClose(23.5, polygon.ypoints[0]);
        AssertClose(16.75, polygon.xpoints[1]);
        AssertClose(27.25, polygon.ypoints[1]);
    }

    [TestCase("ShapeRoi getPolygon exports Line2D endpoints through Roi reference")]
    public static void ShapeRoiGetPolygonExportsLineEndpointsThroughRoiReference()
    {
        Shape source = new Line2D.Double(2.0, 3.0, 6.0, 7.0);
        Roi roi = new ShapeRoi(10, 20, source);

        var polygon = roi.getPolygon();

        AssertPolygon(polygon, new[] { 12, 16 }, new[] { 23, 27 });
        TestAssert.Equal(2, roi.size());
    }

    [TestCase("ShapeRoi getFloatPolygon accepts any Shape with PathIterator")]
    public static void ShapeRoiGetFloatPolygonAcceptsAnyShapeWithPathIterator()
    {
        Shape source = new IteratorBackedShape(new[]
        {
            (float)PathIterator.SEG_MOVETO, 1f, 2f,
            (float)PathIterator.SEG_LINETO, 5f, 2f,
            (float)PathIterator.SEG_LINETO, 5f, 6f,
            (float)PathIterator.SEG_CLOSE
        });
        var shape = new ShapeRoi(10, 20, source);

        var polygon = shape.getFloatPolygon("close");

        TestAssert.Equal(4, polygon.npoints);
        AssertClose(11.0, polygon.xpoints[0]);
        AssertClose(22.0, polygon.ypoints[0]);
        AssertClose(15.0, polygon.xpoints[1]);
        AssertClose(22.0, polygon.ypoints[1]);
        AssertClose(15.0, polygon.xpoints[2]);
        AssertClose(26.0, polygon.ypoints[2]);
        AssertClose(11.0, polygon.xpoints[3]);
        AssertClose(22.0, polygon.ypoints[3]);
    }

    [TestCase("ShapeRoi getFloatPolygon separate omits trailing separator for Polygon")]
    public static void ShapeRoiGetFloatPolygonSeparateOmitsTrailingSeparatorForPolygon()
    {
        Shape source = new Polygon(
            new[] { 0, 3, 1 },
            new[] { 0, 0, 3 },
            3);
        var shape = new ShapeRoi(4, 3, source);

        var polygon = shape.getFloatPolygon("separate");

        TestAssert.Equal(3, polygon.npoints);
        AssertFloatPoint(polygon, 0, 4f, 3f);
        AssertFloatPoint(polygon, 1, 7f, 3f);
        AssertFloatPoint(polygon, 2, 5f, 6f);
        AssertNoNaNInUsedPoints(polygon);
    }

    [TestCase("ShapeRoi getFloatPolygon close separate omits trailing separator for Polygon")]
    public static void ShapeRoiGetFloatPolygonCloseSeparateOmitsTrailingSeparatorForPolygon()
    {
        Shape source = new Polygon(
            new[] { 0, 3, 1 },
            new[] { 0, 0, 3 },
            3);
        var shape = new ShapeRoi(4, 3, source);

        var polygon = shape.getFloatPolygon("close separate");

        TestAssert.Equal(4, polygon.npoints);
        AssertFloatPoint(polygon, 0, 4f, 3f);
        AssertFloatPoint(polygon, 1, 7f, 3f);
        AssertFloatPoint(polygon, 2, 5f, 6f);
        AssertFloatPoint(polygon, 3, 4f, 3f);
        AssertNoNaNInUsedPoints(polygon);
    }

    [TestCase("ShapeRoi getFloatPolygon returns empty path for negative rectangle")]
    public static void ShapeRoiGetFloatPolygonReturnsEmptyPathForNegativeRectangle()
    {
        Shape source = new Rectangle2D.Double(2.0, 3.0, -5.0, 4.0);
        var shape = new ShapeRoi(10, 20, source);

        var polygon = shape.getFloatPolygon();

        TestAssert.Equal(0, polygon.npoints);
    }

    [TestCase("ShapeRoi drawPixels draws polygon path through Roi reference")]
    public static void ShapeRoiDrawPixelsDrawsPolygonPathThroughRoiReference()
    {
        var source = new PolygonRoi(
            new[] { 1, 5, 3 },
            new[] { 1, 1, 4 },
            3,
            Roi.POLYGON);
        var shape = new ShapeRoi(source);
        Roi roi = shape;
        var actual = new ByteProcessor(7, 6);
        actual.setValue(255);
        var expected = new ByteProcessor(7, 6);
        expected.setValue(255);
        expected.drawPolygon(shape.getPolygon());

        roi.drawPixels(actual);

        AssertPixelsEqual(expected, actual);
    }

    [TestCase("ShapeRoi shape constructor normalizes polygon relative to bounds")]
    public static void ShapeRoiShapeConstructorNormalizesPolygonRelativeToBounds()
    {
        var source = new Polygon(
            new[] { 2, 6, 4 },
            new[] { 1, 1, 5 },
            3);
        var shape = new ShapeRoi(source);
        Roi roi = shape;

        var bounds = roi.getBounds();
        var polygon = roi.getPolygon();
        var actual = new ByteProcessor(8, 7);
        actual.setValue(255);
        var expected = new ByteProcessor(8, 7);
        expected.setValue(255);
        expected.drawPolygon(polygon);

        roi.drawPixels(actual);

        TestAssert.Equal(2, bounds.X);
        TestAssert.Equal(1, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertPolygon(polygon, new[] { 2, 6, 4 }, new[] { 1, 1, 5 });
        AssertPixelsEqual(expected, actual);
    }

    [TestCase("ShapeRoi coordinate shape constructor uses explicit origin")]
    public static void ShapeRoiCoordinateShapeConstructorUsesExplicitOrigin()
    {
        var source = new Polygon(
            new[] { 0, 3, 1 },
            new[] { 0, 0, 3 },
            3);
        var constructor = typeof(ShapeRoi).GetConstructor(new[] { typeof(int), typeof(int), typeof(Shape) });
        TestAssert.True(constructor != null, "Expected ShapeRoi(int, int, Shape) constructor.");
        var shape = (ShapeRoi)constructor!.Invoke(new object[] { 4, 3, source });
        Roi roi = shape;

        var bounds = roi.getBounds();
        var polygon = roi.getPolygon();
        var actual = new ByteProcessor(9, 8);
        actual.setValue(255);
        var expected = new ByteProcessor(9, 8);
        expected.setValue(255);
        expected.drawPolygon(polygon);

        roi.drawPixels(actual);

        TestAssert.Equal(4, bounds.X);
        TestAssert.Equal(3, bounds.Y);
        TestAssert.Equal(3, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertPolygon(polygon, new[] { 4, 7, 5 }, new[] { 3, 3, 6 });
        AssertPixelsEqual(expected, actual);
    }

    [TestCase("ShapeRoi composite constructor clones existing shape roi")]
    public static void ShapeRoiCompositeConstructorClonesExistingShapeRoi()
    {
        var source = new Polygon(
            new[] { 0, 4, 2 },
            new[] { 0, 0, 4 },
            3);
        var original = new ShapeRoi(3, 2, source);
        Roi roi = new ShapeRoi(original);

        var bounds = roi.getBounds();
        var polygon = roi.getPolygon();
        var actual = new ByteProcessor(9, 8);
        actual.setValue(255);
        var expected = new ByteProcessor(9, 8);
        expected.setValue(255);
        expected.drawPolygon(original.getPolygon());

        roi.drawPixels(actual);

        TestAssert.Equal(3, bounds.X);
        TestAssert.Equal(2, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertPolygon(polygon, new[] { 3, 7, 5 }, new[] { 2, 2, 6 });
        AssertPixelsEqual(expected, actual);
    }

    [TestCase("ShapeRoi path array constructor builds closed linear path")]
    public static void ShapeRoiPathArrayConstructorBuildsClosedLinearPath()
    {
        const float moveTo = 0f;
        const float lineTo = 1f;
        const float close = 4f;
        var shapeArray = new[]
        {
            moveTo, 2f, 1f,
            lineTo, 6f, 1f,
            lineTo, 4f, 5f,
            close
        };
        Roi roi = new ShapeRoi(shapeArray);

        var bounds = roi.getBounds();
        var polygon = roi.getPolygon();
        var actual = new ByteProcessor(8, 7);
        actual.setValue(255);
        var expected = new ByteProcessor(8, 7);
        expected.setValue(255);
        expected.drawPolygon(polygon);

        roi.drawPixels(actual);

        TestAssert.Equal(2, bounds.X);
        TestAssert.Equal(1, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertPolygon(polygon, new[] { 2, 6, 4 }, new[] { 1, 1, 5 });
        AssertPixelsEqual(expected, actual);
    }

    [TestCase("ShapeRoi path array constructor flattens quadratic curve")]
    public static void ShapeRoiPathArrayConstructorFlattensQuadraticCurve()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 5f,
            (float)PathIterator.SEG_QUADTO, 4f, 1f, 6f, 5f,
            (float)PathIterator.SEG_CLOSE
        };
        var shape = new ShapeRoi(shapeArray);
        Roi roi = shape;

        var bounds = roi.getBounds();
        var polygon = shape.getFloatPolygon("close");
        var actual = new ByteProcessor(8, 7);
        actual.setValue(255);

        roi.drawPixels(actual);

        TestAssert.Equal(2, bounds.X);
        TestAssert.Equal(1, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        TestAssert.True(polygon.npoints > 4, $"Expected quadratic curve to be flattened into more than 4 points, got {polygon.npoints}.");
        AssertClose(2.0, polygon.xpoints[0]);
        AssertClose(5.0, polygon.ypoints[0]);
        AssertClose(2.0, polygon.xpoints[polygon.npoints - 1]);
        AssertClose(5.0, polygon.ypoints[polygon.npoints - 1]);
        AssertContainsFloatPoint(polygon, 4f, 3f, 0.15f);
        TestAssert.Equal(255, actual.getPixel(4, 3), "Expected the flattened curve to draw through its midpoint.");
        TestAssert.Equal(255, actual.getPixel(4, 5), "Expected SEG_CLOSE to draw the closing baseline.");
    }

    [TestCase("ShapeRoi path array constructor flattens cubic curve")]
    public static void ShapeRoiPathArrayConstructorFlattensCubicCurve()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 5f,
            (float)PathIterator.SEG_CUBICTO, 3f, 1f, 5f, 1f, 6f, 5f,
            (float)PathIterator.SEG_CLOSE
        };
        var shape = new ShapeRoi(shapeArray);
        Roi roi = shape;

        var bounds = roi.getBounds();
        var polygon = shape.getFloatPolygon("close");
        var actual = new ByteProcessor(8, 7);
        actual.setValue(255);

        roi.drawPixels(actual);

        TestAssert.Equal(2, bounds.X);
        TestAssert.Equal(1, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        TestAssert.True(polygon.npoints > 4, $"Expected cubic curve to be flattened into more than 4 points, got {polygon.npoints}.");
        AssertClose(2.0, polygon.xpoints[0]);
        AssertClose(5.0, polygon.ypoints[0]);
        AssertClose(2.0, polygon.xpoints[polygon.npoints - 1]);
        AssertClose(5.0, polygon.ypoints[polygon.npoints - 1]);
        AssertContainsFloatPoint(polygon, 4f, 2f, 0.35f);
        TestAssert.Equal(255, actual.getPixel(4, 2), "Expected the flattened cubic curve to draw through its midpoint.");
        TestAssert.Equal(255, actual.getPixel(4, 5), "Expected SEG_CLOSE to draw the closing baseline.");
    }

    [TestCase("ShapeRoi getShapeAsArray returns original path segments in image coordinates")]
    public static void ShapeRoiGetShapeAsArrayReturnsOriginalPathSegmentsInImageCoordinates()
    {
        var source = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 6f,
            (float)PathIterator.SEG_LINETO, 3f, 4f,
            (float)PathIterator.SEG_QUADTO, 4f, 2f, 5f, 4f,
            (float)PathIterator.SEG_CUBICTO, 6f, 1f, 7f, 2f, 8f, 6f,
            (float)PathIterator.SEG_CLOSE
        };
        var shape = new ShapeRoi(source);

        var exported = shape.getShapeAsArray();

        AssertFloatArray(source, exported);
    }

    [TestCase("ShapeRoi getShapeAsArray exports polygon segments in image coordinates")]
    public static void ShapeRoiGetShapeAsArrayExportsPolygonSegmentsInImageCoordinates()
    {
        var source = new Polygon(
            new[] { 0, 3, 1 },
            new[] { 0, 0, 3 },
            3);
        var shape = new ShapeRoi(4, 3, source);
        var expected = new[]
        {
            (float)PathIterator.SEG_MOVETO, 4f, 3f,
            (float)PathIterator.SEG_LINETO, 7f, 3f,
            (float)PathIterator.SEG_LINETO, 5f, 6f,
            (float)PathIterator.SEG_CLOSE
        };

        var exported = shape.getShapeAsArray();

        AssertFloatArray(expected, exported);
    }

    [TestCase("ShapeRoi getShapeAsArray exports rectangle segments in image coordinates")]
    public static void ShapeRoiGetShapeAsArrayExportsRectangleSegmentsInImageCoordinates()
    {
        Shape source = new Rectangle2D.Double(2.0, 3.0, 5.0, 4.0);
        var shape = new ShapeRoi(10, 20, source);
        var expected = new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 23f,
            (float)PathIterator.SEG_CLOSE
        };

        var exported = shape.getShapeAsArray();

        AssertFloatArray(expected, exported);
    }

    [TestCase("ShapeRoi getShapeAsArray exports Line2D segments in image coordinates")]
    public static void ShapeRoiGetShapeAsArrayExportsLineSegmentsInImageCoordinates()
    {
        Shape source = new Line2D.Double(2.0, 3.0, 6.0, 7.0);
        var shape = new ShapeRoi(10, 20, source);
        var expected = new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 27f
        };

        var exported = shape.getShapeAsArray();

        AssertFloatArray(expected, exported);
    }

    [TestCase("ShapeRoi getShapeAsArray keeps Line2D absolute coordinates")]
    public static void ShapeRoiGetShapeAsArrayKeepsLineAbsoluteCoordinates()
    {
        Shape source = new Line2D.Double(2.0, 3.0, 6.0, 7.0);
        var shape = new ShapeRoi(source);
        var expected = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 3f,
            (float)PathIterator.SEG_LINETO, 6f, 7f
        };

        var exported = shape.getShapeAsArray();

        AssertFloatArray(expected, exported);
    }

    [TestCase("ShapeRoi getShapeAsArray exports Ellipse2D cubic segments in image coordinates")]
    public static void ShapeRoiGetShapeAsArrayExportsEllipseSegmentsInImageCoordinates()
    {
        Shape source = new Ellipse2D.Double(2.0, 3.0, 6.0, 4.0);
        var shape = new ShapeRoi(10, 20, source);

        var exported = shape.getShapeAsArray();

        TestAssert.Equal((float)PathIterator.SEG_MOVETO, exported[0]);
        AssertClose(18.0, exported[1]);
        AssertClose(25.0, exported[2]);
        TestAssert.Equal((float)PathIterator.SEG_CUBICTO, exported[3]);
        AssertClose(18.0, exported[4]);
        AssertClose(26.1045695, exported[5], 1e-5);
        AssertClose(16.656854249, exported[6], 1e-5);
        AssertClose(27.0, exported[7]);
        AssertClose(15.0, exported[8]);
        AssertClose(27.0, exported[9]);
        TestAssert.Equal((float)PathIterator.SEG_CLOSE, exported[31]);
        TestAssert.Equal(32, exported.Length);
    }

    [TestCase("ShapeRoi getShapeAsArray exports RoundRectangle2D cubic segments in image coordinates")]
    public static void ShapeRoiGetShapeAsArrayExportsRoundRectangleSegmentsInImageCoordinates()
    {
        Shape source = new RoundRectangle2D.Double(2.0, 3.0, 6.0, 4.0, 2.0, 2.0);
        var shape = new ShapeRoi(10, 20, source);

        var exported = shape.getShapeAsArray();

        TestAssert.Equal((float)PathIterator.SEG_MOVETO, exported[0]);
        AssertClose(12.0, exported[1]);
        AssertClose(24.0, exported[2]);
        TestAssert.Equal((float)PathIterator.SEG_LINETO, exported[3]);
        AssertClose(12.0, exported[4]);
        AssertClose(26.0, exported[5]);
        TestAssert.Equal((float)PathIterator.SEG_CUBICTO, exported[6]);
        AssertClose(12.0, exported[7]);
        AssertClose(26.55228475, exported[8], 1e-5);
        AssertClose(12.44771525, exported[9], 1e-5);
        AssertClose(27.0, exported[10]);
        AssertClose(13.0, exported[11]);
        AssertClose(27.0, exported[12]);
        TestAssert.Equal(44, exported.Length);
        TestAssert.Equal((float)PathIterator.SEG_CLOSE, exported[43]);
    }

    [TestCase("ShapeRoi Roi constructor preserves rounded rectangle corners")]
    public static void ShapeRoiRoiConstructorPreservesRoundedRectangleCorners()
    {
        var source = new Roi(10, 20, 6, 4, 2);
        var shape = new ShapeRoi(source);

        var exported = shape.getShapeAsArray();

        TestAssert.Equal((float)PathIterator.SEG_MOVETO, exported[0]);
        AssertClose(10.0, exported[1]);
        AssertClose(21.0, exported[2]);
        TestAssert.Equal((float)PathIterator.SEG_LINETO, exported[3]);
        AssertClose(10.0, exported[4]);
        AssertClose(23.0, exported[5]);
        TestAssert.Equal((float)PathIterator.SEG_CUBICTO, exported[6]);
        AssertClose(10.0, exported[7]);
        AssertClose(23.55228475, exported[8], 1e-5);
        AssertClose(10.44771525, exported[9], 1e-5);
        AssertClose(24.0, exported[10]);
        AssertClose(11.0, exported[11]);
        AssertClose(24.0, exported[12]);
        TestAssert.Equal(44, exported.Length);
        TestAssert.Equal((float)PathIterator.SEG_CLOSE, exported[43]);
    }

    [TestCase("Rectangle2D PathIterator exports rectangle boundary")]
    public static void Rectangle2DPathIteratorExportsRectangleBoundary()
    {
        Shape shape = new Rectangle2D.Double(2.0, 3.0, 5.0, 4.0);
        var iterator = shape.getPathIterator();
        var coords = new float[6];

        TestAssert.Equal(PathIterator.SEG_MOVETO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(3.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(7.0, coords[0]);
        AssertClose(3.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(7.0, coords[0]);
        AssertClose(7.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(7.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(3.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_CLOSE, iterator.currentSegment(coords));
        iterator.next();
        TestAssert.True(iterator.isDone());
    }

    [TestCase("RoundRectangle2D PathIterator exports cubic rounded rectangle boundary")]
    public static void RoundRectangle2DPathIteratorExportsCubicRoundedRectangleBoundary()
    {
        Shape shape = new RoundRectangle2D.Double(2.0, 3.0, 6.0, 4.0, 2.0, 2.0);
        var iterator = shape.getPathIterator();
        var coords = new float[6];

        TestAssert.Equal(PathIterator.SEG_MOVETO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(4.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(6.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_CUBICTO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(6.55228475, coords[1], 1e-5);
        AssertClose(2.44771525, coords[2], 1e-5);
        AssertClose(7.0, coords[3]);
        AssertClose(3.0, coords[4]);
        AssertClose(7.0, coords[5]);
        iterator.next();

        for (int i = 0; i < 6; i++)
            iterator.next();

        TestAssert.Equal(PathIterator.SEG_CLOSE, iterator.currentSegment(coords));
        iterator.next();
        TestAssert.True(iterator.isDone());
    }

    [TestCase("Area intersects rectangle shapes as Java path")]
    public static void AreaIntersectsRectangleShapesAsJavaPath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.intersect(new Area(new Rectangle2D.Double(16.0, 24.0, 12.0, 11.0)));
        var bounds = area.getBounds();

        TestAssert.Equal(16, bounds.X);
        TestAssert.Equal(24, bounds.Y);
        TestAssert.Equal(6, bounds.Width);
        TestAssert.Equal(6, bounds.Height);
        var iterator = area.getPathIterator();
        var coords = new float[6];
        TestAssert.Equal(PathIterator.SEG_MOVETO, iterator.currentSegment(coords));
        AssertClose(16.0, coords[0]);
        AssertClose(24.0, coords[1]);
        iterator.next();
        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(16.0, coords[0]);
        AssertClose(30.0, coords[1]);
        iterator.next();
        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(22.0, coords[0]);
        AssertClose(30.0, coords[1]);
        iterator.next();
        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(22.0, coords[0]);
        AssertClose(24.0, coords[1]);
        iterator.next();
        TestAssert.Equal(PathIterator.SEG_CLOSE, iterator.currentSegment(coords));
        iterator.next();
        TestAssert.True(iterator.isDone());
    }

    [TestCase("Area unions overlapping rectangle shapes as Java path")]
    public static void AreaUnionsOverlappingRectangleShapesAsJavaPath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.add(new Area(new Rectangle2D.Double(16.0, 24.0, 12.0, 11.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area unions top-right overlapping rectangle shapes as Java path")]
    public static void AreaUnionsTopRightOverlappingRectangleShapesAsJavaPath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.add(new Area(new Rectangle2D.Double(16.0, 14.0, 12.0, 11.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 14f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 14f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area unions touching rectangle edges as Java path")]
    public static void AreaUnionsTouchingRectangleEdgesAsJavaPath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.add(new Area(new Rectangle2D.Double(22.0, 20.0, 5.0, 10.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 27f, 30f,
            (float)PathIterator.SEG_LINETO, 27f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area exclusiveOr splits overlapping rectangle shapes")]
    public static void AreaExclusiveOrSplitsOverlappingRectangleShapes()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.exclusiveOr(new Area(new Rectangle2D.Double(16.0, 24.0, 12.0, 11.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area exclusiveOr splits top-right overlapping rectangle shapes")]
    public static void AreaExclusiveOrSplitsTopRightOverlappingRectangleShapes()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.exclusiveOr(new Area(new Rectangle2D.Double(16.0, 14.0, 12.0, 11.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 14f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 14f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area exclusiveOr contained rectangle creates Java hole path")]
    public static void AreaExclusiveOrContainedRectangleCreatesJavaHolePath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.exclusiveOr(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area subtracts overlapping rectangle shapes as Java path")]
    public static void AreaSubtractsOverlappingRectangleShapesAsJavaPath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(16.0, 24.0, 12.0, 11.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area subtracts top-right overlapping rectangle shapes as Java path")]
    public static void AreaSubtractsTopRightOverlappingRectangleShapesAsJavaPath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(16.0, 14.0, 12.0, 11.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area subtracts contained rectangle as Java hole path")]
    public static void AreaSubtractsContainedRectangleAsJavaHolePath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(area));
    }

    [TestCase("Area subtracts contained rectangle after restoring hole path")]
    public static void AreaSubtractsContainedRectangleAfterRestoringHolePath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.subtract(new Area(new Rectangle2D.Double(18.0, 23.0, 2.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area add fills restored contained rectangle hole")]
    public static void AreaAddFillsRestoredContainedRectangleHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.add(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area add fills one restored hole while preserving another")]
    public static void AreaAddFillsOneRestoredHoleWhilePreservingAnother()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(18.0, 23.0, 2.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.add(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr fills restored contained rectangle hole")]
    public static void AreaExclusiveOrFillsRestoredContainedRectangleHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr adds contained rectangle hole to restored hole path")]
    public static void AreaExclusiveOrAddsContainedRectangleHoleToRestoredHolePath()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(18.0, 23.0, 2.0, 3.0)));

        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing outer bounds keeps hole and outside slice")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(8.0, 21.0, 4.0, 3.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(8, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(14, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 21f,
            (float)PathIterator.SEG_LINETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 21f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 21f,
            (float)PathIterator.SEG_LINETO, 12f, 21f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing right outer bounds keeps hole and outside slice")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingRightOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(20.0, 21.0, 4.0, 3.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(14, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 22f, 21f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 24f, 24f,
            (float)PathIterator.SEG_LINETO, 24f, 21f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 21f,
            (float)PathIterator.SEG_LINETO, 22f, 21f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing top outer bounds keeps hole and outside slice")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingTopOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(11.0, 18.0, 3.0, 4.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(18, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(12, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 11f, 18f,
            (float)PathIterator.SEG_LINETO, 11f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 22f,
            (float)PathIterator.SEG_LINETO, 11f, 22f,
            (float)PathIterator.SEG_LINETO, 11f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing bottom outer bounds keeps hole and outside slice")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingBottomOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(11.0, 28.0, 3.0, 4.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(12, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 11f, 30f,
            (float)PathIterator.SEG_LINETO, 11f, 28f,
            (float)PathIterator.SEG_LINETO, 14f, 28f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 11f, 30f,
            (float)PathIterator.SEG_LINETO, 11f, 32f,
            (float)PathIterator.SEG_LINETO, 14f, 32f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing left outer bounds and hole")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingLeftOuterBoundsAndHole()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(8.0, 24.0, 6.0, 1.0),
            8,
            20,
            14,
            10,
            XorCrossingLeftOuterAndHolePath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing left outer bounds and top-left hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingLeftOuterBoundsAndTopLeftHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(8.0, 22.0, 6.0, 2.0),
            8,
            20,
            14,
            10,
            XorCrossingLeftOuterAndTopLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing left outer bounds and bottom-left hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingLeftOuterBoundsAndBottomLeftHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(8.0, 25.0, 6.0, 2.0),
            8,
            20,
            14,
            10,
            XorCrossingLeftOuterAndBottomLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing right outer bounds and hole")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingRightOuterBoundsAndHole()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(16.0, 24.0, 7.0, 1.0),
            10,
            20,
            13,
            10,
            XorCrossingRightOuterAndHolePath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing right outer bounds and top-right hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingRightOuterBoundsAndTopRightHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(16.0, 22.0, 7.0, 2.0),
            10,
            20,
            13,
            10,
            XorCrossingRightOuterAndTopRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing right outer bounds and bottom-right hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingRightOuterBoundsAndBottomRightHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(16.0, 25.0, 7.0, 2.0),
            10,
            20,
            13,
            10,
            XorCrossingRightOuterAndBottomRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing top outer bounds and hole")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingTopOuterBoundsAndHole()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(14.0, 18.0, 1.0, 6.0),
            10,
            18,
            12,
            12,
            XorCrossingTopOuterAndHolePath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing top outer bounds and top-left hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingTopOuterBoundsAndTopLeftHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(12.0, 18.0, 2.0, 6.0),
            10,
            18,
            12,
            12,
            XorCrossingTopOuterAndTopLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing top outer bounds and top-right hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingTopOuterBoundsAndTopRightHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(16.0, 18.0, 2.0, 6.0),
            10,
            18,
            12,
            12,
            XorCrossingTopOuterAndTopRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing bottom outer bounds and hole")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingBottomOuterBoundsAndHole()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(14.0, 25.0, 1.0, 6.0),
            10,
            20,
            12,
            11,
            XorCrossingBottomOuterAndHolePath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing bottom outer bounds and bottom-left hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingBottomOuterBoundsAndBottomLeftHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(12.0, 25.0, 2.0, 6.0),
            10,
            20,
            12,
            11,
            XorCrossingBottomOuterAndBottomLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored hole path crossing bottom outer bounds and bottom-right hole corner")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingBottomOuterBoundsAndBottomRightHoleCorner()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(16.0, 25.0, 2.0, 6.0),
            10,
            20,
            12,
            11,
            XorCrossingBottomOuterAndBottomRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left outer bounds and one hole")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndOneHole()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(8.0, 24.0, 6.0, 1.0),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstHolePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left outer bounds and first top-left hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndFirstTopLeftHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(8.0, 22.0, 6.0, 2.0),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstTopLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left outer bounds and first bottom-left hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndFirstBottomLeftHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(8.0, 25.0, 6.0, 2.0),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstBottomLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and one hole")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndOneHole()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(22.0, 24.0, 6.0, 1.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndSecondHolePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and second top-right hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndSecondTopRightHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(22.0, 22.0, 6.0, 2.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndSecondTopRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and second bottom-right hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndSecondBottomRightHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(22.0, 25.0, 6.0, 2.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndSecondBottomRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and one hole")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndOneHole()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(14.0, 18.0, 1.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstHolePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and first top-left hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstTopLeftHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 18.0, 2.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstTopLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and first top-right hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstTopRightHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 18.0, 2.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstTopRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and second top-left hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndSecondTopLeftHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(19.0, 18.0, 2.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndSecondTopLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and second top-right hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndSecondTopRightHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(22.0, 18.0, 2.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndSecondTopRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and both hole top edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndBothHoleTopEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 18.0, 13.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and first hole top edge and second top-left corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstHoleTopEdgeAndSecondTopLeftCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 18.0, 9.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstHoleTopEdgeAndSecondTopLeftCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and first top-right corner and second hole top edge")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstTopRightCornerAndSecondHoleTopEdge()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 18.0, 9.0, 6.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstTopRightCornerAndSecondHoleTopEdgePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing top outer bounds and both hole bottom edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingTopOuterBoundsAndBothHoleBottomEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 18.0, 13.0, 8.0),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and one hole")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndOneHole()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(14.0, 25.0, 1.0, 6.0),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndFirstHolePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and both hole bottom edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndBothHoleBottomEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 25.0, 13.0, 7.0),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and first hole bottom edge and second bottom-left corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstHoleBottomEdgeAndSecondBottomLeftCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 25.0, 9.0, 7.0),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndFirstHoleBottomEdgeAndSecondBottomLeftCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and first bottom-right corner and second hole bottom edge")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstBottomRightCornerAndSecondHoleBottomEdge()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 25.0, 9.0, 7.0),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndFirstBottomRightCornerAndSecondHoleBottomEdgePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and both hole top edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndBothHoleTopEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 23.0, 13.0, 9.0),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and first bottom-left hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstBottomLeftHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 25.0, 2.0, 6.0),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndFirstBottomLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and first bottom-right hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstBottomRightHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 25.0, 2.0, 6.0),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndFirstBottomRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and second bottom-left hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndSecondBottomLeftHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(19.0, 25.0, 2.0, 6.0),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndSecondBottomLeftHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing bottom outer bounds and second bottom-right hole corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndSecondBottomRightHoleCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(22.0, 25.0, 2.0, 6.0),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndSecondBottomRightHoleCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path partially crossing first hole top-left")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathPartiallyCrossingFirstHoleTopLeft()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 22.0, 3.0, 3.0),
            10,
            20,
            16,
            10,
            XorDoubleHolePartialFirstTopLeftPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path partially crossing second hole top-right")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathPartiallyCrossingSecondHoleTopRight()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(21.0, 22.0, 3.0, 3.0),
            10,
            20,
            16,
            10,
            XorDoubleHolePartialSecondTopRightPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing both hole upper edges and upper band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBothHoleUpperEdgesAndUpperBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 22.0, 13.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingBothHoleUpperEdgesAndUpperBandPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left hole upper edge and right hole upper-left band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 22.0, 9.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBandPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right hole upper edge and left hole upper-right band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 22.0, 9.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBandPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing center upper band through both holes")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingCenterUpperBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(15.0, 22.0, 7.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingCenterUpperBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing center lower band through both holes")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingCenterLowerBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(15.0, 25.0, 7.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingCenterLowerBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left hole lower edge and right hole lower-left band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 25.0, 9.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBandPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right hole lower edge and left hole lower-right band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 25.0, 9.0, 2.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBandPath());
    }

    [TestCase("Area exclusiveOr with restored staggered double-hole path crossing left lower band and right upper band")]
    public static void AreaExclusiveOrWithRestoredStaggeredDoubleHolePathCrossingLeftLowerBandAndRightUpperBand()
    {
        AssertAreaXorWithRestoredStaggeredDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 3.0),
            XorStaggeredDoubleHoleCrossingLeftLowerBandAndRightUpperBandPath());
    }

    [TestCase("Area exclusiveOr with restored mirrored staggered double-hole path crossing right upper band and left lower band")]
    public static void AreaExclusiveOrWithRestoredMirroredStaggeredDoubleHolePathCrossingRightUpperBandAndLeftLowerBand()
    {
        AssertAreaXorWithRestoredMirroredStaggeredDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 3.0),
            XorMirroredStaggeredDoubleHoleCrossingRightUpperBandAndLeftLowerBandPath());
    }

    [TestCase("Area exclusiveOr with restored offset different-height double-hole path crossing left lower band and right upper band")]
    public static void AreaExclusiveOrWithRestoredOffsetDifferentHeightDoubleHolePathCrossingLeftLowerBandAndRightUpperBand()
    {
        AssertAreaXorWithRestoredOffsetDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 5.0),
            XorOffsetDifferentHeightDoubleHoleCrossingLeftLowerBandAndRightUpperBandPath());
    }

    [TestCase("Area exclusiveOr with restored mirrored offset different-height double-hole path crossing right lower band and left upper band")]
    public static void AreaExclusiveOrWithRestoredMirroredOffsetDifferentHeightDoubleHolePathCrossingRightLowerBandAndLeftUpperBand()
    {
        AssertAreaXorWithRestoredMirroredOffsetDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 5.0),
            XorMirroredOffsetDifferentHeightDoubleHoleCrossingRightLowerBandAndLeftUpperBandPath());
    }

    [TestCase("Area exclusiveOr with restored partial-overlap different-height double-hole path crossing left hole and middle band")]
    public static void AreaExclusiveOrWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingLeftHoleAndMiddleBand()
    {
        AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 7.0, 5.0),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleAndMiddleBandPath());
    }

    [TestCase("Area exclusiveOr with restored mirrored partial-overlap different-height double-hole path crossing right hole and middle band")]
    public static void AreaExclusiveOrWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingRightHoleAndMiddleBand()
    {
        AssertAreaXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(18.0, 24.0, 7.0, 5.0),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingRightHoleAndMiddleBandPath());
    }

    [TestCase("Area exclusiveOr with restored mirrored partial-overlap different-height double-hole path crossing left hole right band and right hole")]
    public static void AreaExclusiveOrWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingLeftHoleRightBandAndRightHole()
    {
        AssertAreaXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(16.0, 24.0, 9.0, 5.0),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleRightBandAndRightHolePath());
    }

    [TestCase("Area exclusiveOr with restored mirrored partial-overlap different-height double-hole path crossing different-height upper band through both holes")]
    public static void AreaExclusiveOrWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightUpperBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 2.0),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightUpperBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored mirrored partial-overlap different-height double-hole path crossing different-height lower band through both holes")]
    public static void AreaExclusiveOrWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightLowerBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 26.0, 13.0, 3.0),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightLowerBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored partial-overlap different-height double-hole path crossing left hole and right hole left band")]
    public static void AreaExclusiveOrWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingLeftHoleAndRightHoleLeftBand()
    {
        AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 9.0, 5.0),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleAndRightHoleLeftBandPath());
    }

    [TestCase("Area exclusiveOr with restored partial-overlap different-height double-hole path crossing upper band and right hole left band")]
    public static void AreaExclusiveOrWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingUpperBandAndRightHoleLeftBand()
    {
        AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 9.0, 2.0),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingUpperBandAndRightHoleLeftBandPath());
    }

    [TestCase("Area exclusiveOr with restored partial-overlap different-height double-hole path crossing lower band and right hole left band")]
    public static void AreaExclusiveOrWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingLowerBandAndRightHoleLeftBand()
    {
        AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 26.0, 9.0, 3.0),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingLowerBandAndRightHoleLeftBandPath());
    }

    [TestCase("Area exclusiveOr with restored partial-overlap different-height double-hole path crossing different-height upper band through both holes")]
    public static void AreaExclusiveOrWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightUpperBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 2.0),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightUpperBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored partial-overlap different-height double-hole path crossing different-height lower band through both holes")]
    public static void AreaExclusiveOrWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightLowerBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Rectangle2D.Double(12.0, 26.0, 13.0, 3.0),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightLowerBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing both hole lower halves and lower band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBothHoleLowerHalvesAndLowerBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 4.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingBothHoleLowerHalvesAndLowerBandPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing center band through both holes")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingCenterBandThroughBothHoles()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(15.0, 22.0, 7.0, 7.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingCenterBandThroughBothHolesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path containing both holes as independent islands")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathContainingBothHolesAsIndependentIslands()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 22.0, 13.0, 7.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleContainingBothHolesAsIndependentIslandsPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path containing left hole and right hole left band")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathContainingLeftHoleAndRightHoleLeftBand()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 22.0, 9.0, 7.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleContainingLeftHoleAndRightHoleLeftBandPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path containing left hole right band and right hole")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathContainingLeftHoleRightBandAndRightHole()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(16.0, 22.0, 9.0, 7.0),
            10,
            20,
            16,
            10,
            XorDoubleHoleContainingLeftHoleRightBandAndRightHolePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left outer bounds and both hole top edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndBothHoleTopEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(8.0, 22.0, 16.0, 2.0),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left outer bounds and first hole top edge and second top-left corner")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndFirstHoleTopEdgeAndSecondTopLeftCorner()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(8.0, 22.0, 13.0, 2.0),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstHoleTopEdgeAndSecondTopLeftCornerPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing left outer bounds and both hole bottom edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndBothHoleBottomEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(8.0, 25.0, 16.0, 2.0),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and both hole top edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndBothHoleTopEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 22.0, 16.0, 2.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and first top-right corner and second hole top edge")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndFirstTopRightCornerAndSecondHoleTopEdge()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(15.0, 22.0, 13.0, 2.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndFirstTopRightCornerAndSecondHoleTopEdgePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and both hole bottom edges")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndBothHoleBottomEdges()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(12.0, 25.0, 16.0, 2.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing right outer bounds and first bottom-right corner and second hole bottom edge")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingRightOuterBoundsAndFirstBottomRightCornerAndSecondHoleBottomEdge()
    {
        AssertAreaXorWithRestoredDoubleHolePath(
            new Rectangle2D.Double(15.0, 25.0, 13.0, 2.0),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndFirstBottomRightCornerAndSecondHoleBottomEdgePath());
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing both holes horizontally")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBothHolesHorizontally()
    {
        AssertAreaXorWithRestoredHorizontalDoubleHolePath(
            new Rectangle2D.Double(12.0, 24.0, 13.0, 1.0),
            XorHorizontalDoubleHolePath());
    }

    [TestCase("Area exclusiveOr with restored horizontal double-hole path touching outer bounds is unsupported")]
    public static void AreaExclusiveOrWithRestoredHorizontalDoubleHolePathTouchingOuterBoundsIsUnsupported()
    {
        AssertAreaXorWithRestoredHorizontalDoubleHolePathIsUnsupported(
            new Rectangle2D.Double(10.0, 24.0, 15.0, 1.0));
    }

    [TestCase("Area exclusiveOr with restored double-hole path crossing both holes vertically")]
    public static void AreaExclusiveOrWithRestoredDoubleHolePathCrossingBothHolesVertically()
    {
        AssertAreaXorWithRestoredVerticalDoubleHolePath(
            new Rectangle2D.Double(14.0, 22.0, 1.0, 13.0),
            XorVerticalDoubleHolePath());
    }

    [TestCase("Area exclusiveOr with restored vertical double-hole path touching outer bounds is unsupported")]
    public static void AreaExclusiveOrWithRestoredVerticalDoubleHolePathTouchingOuterBoundsIsUnsupported()
    {
        AssertAreaXorWithRestoredVerticalDoubleHolePathIsUnsupported(
            new Rectangle2D.Double(14.0, 20.0, 1.0, 15.0));
    }

    [TestCase("Area exclusiveOr with restored outer rectangle returns former hole")]
    public static void AreaExclusiveOrWithRestoredOuterRectangleReturnsFormerHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(13, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing hole horizontally")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingHoleHorizontally()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(12.0, 23.0, 8.0, 3.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path crossing hole vertically")]
    public static void AreaExclusiveOrWithRestoredHolePathCrossingHoleVertically()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(new Rectangle2D.Double(13.0, 22.0, 4.0, 6.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 22f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 28f,
            (float)PathIterator.SEG_LINETO, 13f, 28f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole top-left")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleTopLeft()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(12.0, 22.0, 3.0, 3.0),
            XorPartialHoleTopLeftPath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole top-right")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleTopRight()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(15.0, 22.0, 3.0, 3.0),
            XorPartialHoleTopRightPath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole bottom-left")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleBottomLeft()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(12.0, 24.0, 3.0, 3.0),
            XorPartialHoleBottomLeftPath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole bottom-right")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleBottomRight()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(15.0, 24.0, 3.0, 3.0),
            XorPartialHoleBottomRightPath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole left edge")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleLeftEdge()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(12.0, 24.0, 3.0, 1.0),
            XorPartialHoleLeftEdgePath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole right edge")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleRightEdge()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(15.0, 24.0, 3.0, 1.0),
            XorPartialHoleRightEdgePath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole top edge")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleTopEdge()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(14.0, 22.0, 2.0, 3.0),
            XorPartialHoleTopEdgePath());
    }

    [TestCase("Area exclusiveOr with restored hole path partially crossing hole bottom edge")]
    public static void AreaExclusiveOrWithRestoredHolePathPartiallyCrossingHoleBottomEdge()
    {
        AssertAreaXorWithRestoredHolePath(
            new Rectangle2D.Double(14.0, 24.0, 2.0, 3.0),
            XorPartialHoleBottomEdgePath());
    }

    [TestCase("Area intersects restored hole path with contained rectangle outside hole")]
    public static void AreaIntersectsRestoredHolePathWithContainedRectangleOutsideHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(18.0, 23.0, 2.0, 3.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(18, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(2, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 18f, 23f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored hole path with rectangle crossing outer bounds")]
    public static void AreaIntersectsRestoredHolePathWithRectangleCrossingOuterBounds()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(8.0, 21.0, 4.0, 3.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(21, bounds.Y);
        TestAssert.Equal(2, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 21f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 21f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored hole path with rectangle containing hole")]
    public static void AreaIntersectsRestoredHolePathWithRectangleContainingHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(12.0, 22.0, 6.0, 6.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(12, bounds.X);
        TestAssert.Equal(22, bounds.Y);
        TestAssert.Equal(6, bounds.Width);
        TestAssert.Equal(6, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 12f, 22f,
            (float)PathIterator.SEG_LINETO, 12f, 28f,
            (float)PathIterator.SEG_LINETO, 18f, 28f,
            (float)PathIterator.SEG_LINETO, 18f, 22f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored hole path with rectangle partially crossing hole")]
    public static void AreaIntersectsRestoredHolePathWithRectanglePartiallyCrossingHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(12.0, 22.0, 4.0, 4.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(12, bounds.X);
        TestAssert.Equal(22, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 22f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 22f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored hole path with rectangle split horizontally by hole")]
    public static void AreaIntersectsRestoredHolePathWithRectangleSplitHorizontallyByHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(12.0, 23.0, 8.0, 3.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(12, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(8, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 23f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored hole path with rectangle split vertically by hole")]
    public static void AreaIntersectsRestoredHolePathWithRectangleSplitVerticallyByHole()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(13.0, 22.0, 4.0, 8.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(13, bounds.X);
        TestAssert.Equal(22, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(8, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 22f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored double-hole path into three columns")]
    public static void AreaIntersectsRestoredDoubleHolePathIntoThreeColumns()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 14.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 2.0, 4.0)));
        area.subtract(new Area(new Rectangle2D.Double(18.0, 23.0, 2.0, 4.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(11.0, 23.0, 12.0, 4.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(11, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 11f, 23f,
            (float)PathIterator.SEG_LINETO, 11f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 18f, 27f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored double-hole path into three rows")]
    public static void AreaIntersectsRestoredDoubleHolePathIntoThreeRows()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 10.0, 14.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 2.0)));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 28.0, 4.0, 2.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(13.0, 21.0, 4.0, 12.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(13, bounds.X);
        TestAssert.Equal(21, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(12, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 21f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 21f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 28f,
            (float)PathIterator.SEG_LINETO, 17f, 28f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 33f,
            (float)PathIterator.SEG_LINETO, 17f, 33f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored mixed double-hole path into hole and columns")]
    public static void AreaIntersectsRestoredMixedDoubleHolePathIntoHoleAndColumns()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 24.0, 2.0, 2.0)));
        area.subtract(new Area(new Rectangle2D.Double(19.0, 23.0, 2.0, 4.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(11.0, 23.0, 14.0, 4.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(11, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(14, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 11f, 23f,
            (float)PathIterator.SEG_LINETO, 11f, 27f,
            (float)PathIterator.SEG_LINETO, 19f, 27f,
            (float)PathIterator.SEG_LINETO, 19f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 21f, 27f,
            (float)PathIterator.SEG_LINETO, 25f, 27f,
            (float)PathIterator.SEG_LINETO, 25f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersects restored mixed double-hole path into hole and rows")]
    public static void AreaIntersectsRestoredMixedDoubleHolePathIntoHoleAndRows()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 10.0, 16.0));
        area.subtract(new Area(new Rectangle2D.Double(14.0, 23.0, 2.0, 2.0)));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 29.0, 4.0, 2.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(13.0, 21.0, 4.0, 14.0)));

        var bounds = restored.getBounds();
        TestAssert.Equal(13, bounds.X);
        TestAssert.Equal(21, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(14, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 21f,
            (float)PathIterator.SEG_LINETO, 13f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 21f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 31f,
            (float)PathIterator.SEG_LINETO, 13f, 35f,
            (float)PathIterator.SEG_LINETO, 17f, 35f,
            (float)PathIterator.SEG_LINETO, 17f, 31f,
            (float)PathIterator.SEG_CLOSE
        }, ShapeToArray(restored));
    }

    [TestCase("Area intersection inside restored hole path is empty")]
    public static void AreaIntersectionInsideRestoredHolePathIsEmpty()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.intersect(new Area(new Rectangle2D.Double(14.0, 24.0, 1.0, 1.0)));

        TestAssert.Equal(Rectangle.Empty, restored.getBounds());
        TestAssert.True(restored.getPathIterator().isDone());
    }

    [TestCase("Area intersection of disjoint rectangles is empty")]
    public static void AreaIntersectionOfDisjointRectanglesIsEmpty()
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.intersect(new Area(new Rectangle2D.Double(30.0, 40.0, 4.0, 5.0)));

        TestAssert.Equal(Rectangle.Empty, area.getBounds());
        TestAssert.True(area.getPathIterator().isDone());
    }

    [TestCase("Ellipse2D PathIterator exports cubic ellipse boundary")]
    public static void Ellipse2DPathIteratorExportsCubicEllipseBoundary()
    {
        Shape shape = new Ellipse2D.Double(2.0, 3.0, 6.0, 4.0);
        var iterator = shape.getPathIterator();
        var coords = new float[6];

        TestAssert.Equal(PathIterator.SEG_MOVETO, iterator.currentSegment(coords));
        AssertClose(8.0, coords[0]);
        AssertClose(5.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_CUBICTO, iterator.currentSegment(coords));
        AssertClose(8.0, coords[0]);
        AssertClose(6.1045695, coords[1]);
        AssertClose(6.656854249, coords[2]);
        AssertClose(7.0, coords[3]);
        AssertClose(5.0, coords[4]);
        AssertClose(7.0, coords[5]);
        iterator.next();

        for (int i = 0; i < 3; i++)
        {
            TestAssert.Equal(PathIterator.SEG_CUBICTO, iterator.currentSegment(coords));
            iterator.next();
        }

        TestAssert.Equal(PathIterator.SEG_CLOSE, iterator.currentSegment(coords));
        iterator.next();
        TestAssert.True(iterator.isDone());
    }

    [TestCase("Line2D PathIterator exports line boundary")]
    public static void Line2DPathIteratorExportsLineBoundary()
    {
        Shape shape = new Line2D.Double(2.0, 3.0, 6.0, 7.0);
        var iterator = shape.getPathIterator();
        var coords = new float[6];

        TestAssert.Equal(PathIterator.SEG_MOVETO, iterator.currentSegment(coords));
        AssertClose(2.0, coords[0]);
        AssertClose(3.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(6.0, coords[0]);
        AssertClose(7.0, coords[1]);
        iterator.next();

        TestAssert.True(iterator.isDone());
    }

    [TestCase("Polygon PathIterator exports closed polygon boundary")]
    public static void PolygonPathIteratorExportsClosedPolygonBoundary()
    {
        Shape shape = new Polygon(
            new[] { 0, 3, 1 },
            new[] { 0, 0, 3 },
            3);
        var iterator = shape.getPathIterator();
        var coords = new float[6];

        TestAssert.Equal(PathIterator.SEG_MOVETO, iterator.currentSegment(coords));
        AssertClose(0.0, coords[0]);
        AssertClose(0.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(3.0, coords[0]);
        AssertClose(0.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_LINETO, iterator.currentSegment(coords));
        AssertClose(1.0, coords[0]);
        AssertClose(3.0, coords[1]);
        iterator.next();

        TestAssert.Equal(PathIterator.SEG_CLOSE, iterator.currentSegment(coords));
        iterator.next();
        TestAssert.True(iterator.isDone());
    }

    [TestCase("Polygon PathIterator is empty for empty polygon")]
    public static void PolygonPathIteratorIsEmptyForEmptyPolygon()
    {
        Shape shape = new Polygon();

        var iterator = shape.getPathIterator();

        TestAssert.True(iterator.isDone());
    }

    [TestCase("ShapeRoi getLength measures an open linear path")]
    public static void ShapeRoiGetLengthMeasuresOpenLinearPath()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 1f,
            (float)PathIterator.SEG_LINETO, 5f, 5f
        };
        var shape = new ShapeRoi(shapeArray);
        Roi roi = shape;

        AssertClose(5.0, roi.getLength());
    }

    [TestCase("ShapeRoi getLength includes close segment for linear paths")]
    public static void ShapeRoiGetLengthIncludesCloseSegmentForLinearPaths()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 1f, 2f,
            (float)PathIterator.SEG_LINETO, 5f, 2f,
            (float)PathIterator.SEG_LINETO, 5f, 5f,
            (float)PathIterator.SEG_LINETO, 1f, 5f,
            (float)PathIterator.SEG_CLOSE
        };
        Roi roi = new ShapeRoi(shapeArray);

        AssertClose(14.0, roi.getLength());
    }

    [TestCase("ShapeRoi getLength measures quadratic Bezier paths")]
    public static void ShapeRoiGetLengthMeasuresQuadraticBezierPaths()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 0f, 0f,
            (float)PathIterator.SEG_QUADTO, 3f, 6f, 6f, 0f
        };
        Roi roi = new ShapeRoi(shapeArray);

        AssertClose(8.878020159888962, roi.getLength(), 1e-9);
    }

    [TestCase("ShapeRoi getLength measures cubic Bezier paths")]
    public static void ShapeRoiGetLengthMeasuresCubicBezierPaths()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 0f, 0f,
            (float)PathIterator.SEG_CUBICTO, 2f, 6f, 4f, 6f, 6f, 0f
        };
        Roi roi = new ShapeRoi(shapeArray);

        AssertClose(11.305297660629062, roi.getLength(), 1e-9);
    }

    [TestCase("ShapeRoi getLength applies spatial calibration")]
    public static void ShapeRoiGetLengthAppliesSpatialCalibration()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 0f, 0f,
            (float)PathIterator.SEG_LINETO, 3f, 0f,
            (float)PathIterator.SEG_LINETO, 3f, 4f,
            (float)PathIterator.SEG_LINETO, 0f, 4f,
            (float)PathIterator.SEG_CLOSE
        };
        Roi roi = new ShapeRoi(shapeArray);
        var imp = new ImagePlus("calibrated-shape-roi", new ByteProcessor(6, 6));
        var calibration = new Calibration
        {
            pixelWidth = 2.0,
            pixelHeight = 3.0
        };
        imp.setCalibration(calibration);
        imp.setRoi(roi);

        AssertClose(36.0, roi.getLength());
    }

    [TestCase("ShapeRoi polygon getLength applies spatial calibration")]
    public static void ShapeRoiPolygonGetLengthAppliesSpatialCalibration()
    {
        var polygon = new Polygon(
            new[] { 0, 3, 3, 0 },
            new[] { 0, 0, 4, 4 },
            4);
        Roi roi = new ShapeRoi(0, 0, polygon);
        var imp = new ImagePlus("calibrated-polygon-shape-roi", new ByteProcessor(6, 6));
        var calibration = new Calibration
        {
            pixelWidth = 2.0,
            pixelHeight = 3.0
        };
        imp.setCalibration(calibration);
        imp.setRoi(roi);

        AssertClose(36.0, roi.getLength());
    }

    [TestCase("ShapeRoi getRois splits closed linear subpaths")]
    public static void ShapeRoiGetRoisSplitsClosedLinearSubpaths()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 1f, 1f,
            (float)PathIterator.SEG_LINETO, 4f, 1f,
            (float)PathIterator.SEG_LINETO, 3f, 3f,
            (float)PathIterator.SEG_LINETO, 1f, 3f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 7f, 2f,
            (float)PathIterator.SEG_LINETO, 9f, 2f,
            (float)PathIterator.SEG_LINETO, 8f, 5f,
            (float)PathIterator.SEG_CLOSE
        };
        var shape = new ShapeRoi(shapeArray);

        var rois = shape.getRois();

        TestAssert.Equal(2, rois.Length);
        TestAssert.Equal(Roi.POLYGON, rois[0].getType());
        TestAssert.Equal(Roi.POLYGON, rois[1].getType());
        AssertPolygon(rois[0].getPolygon(), new[] { 1, 4, 3, 1 }, new[] { 1, 1, 3, 3 });
        AssertPolygon(rois[1].getPolygon(), new[] { 7, 9, 8 }, new[] { 2, 2, 5 });
    }

    [TestCase("ShapeRoi getRois converts open two point subpaths to lines")]
    public static void ShapeRoiGetRoisConvertsOpenTwoPointSubpathsToLines()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 3f,
            (float)PathIterator.SEG_LINETO, 6f, 7f
        };
        var shape = new ShapeRoi(shapeArray);

        var rois = shape.getRois();

        TestAssert.Equal(1, rois.Length);
        TestAssert.Equal(Roi.LINE, rois[0].getType());
        AssertClose(Math.Sqrt(32.0), rois[0].getLength());
    }

    [TestCase("ShapeRoi getRois converts Line2D shape to Line")]
    public static void ShapeRoiGetRoisConvertsLineShapeToLine()
    {
        Shape source = new Line2D.Double(2.0, 3.0, 6.0, 7.0);
        var shape = new ShapeRoi(10, 20, source);

        var rois = shape.getRois();

        TestAssert.Equal(1, rois.Length);
        TestAssert.Equal(Roi.LINE, rois[0].getType());
        var line = (Line)rois[0];
        AssertClose(12.0, line.x1d);
        AssertClose(23.0, line.y1d);
        AssertClose(16.0, line.x2d);
        AssertClose(27.0, line.y2d);
    }

    [TestCase("ShapeRoi getRois converts Ellipse2D shape to OvalRoi")]
    public static void ShapeRoiGetRoisConvertsEllipseShapeToOvalRoi()
    {
        Shape source = new Ellipse2D.Double(2.0, 3.0, 6.0, 4.0);
        var shape = new ShapeRoi(10, 20, source);

        var rois = shape.getRois();

        TestAssert.Equal(1, rois.Length);
        TestAssert.Equal(Roi.OVAL, rois[0].getType());
        var bounds = rois[0].getBounds();
        TestAssert.Equal(12, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(6, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
    }

    [TestCase("ShapeRoi and intersects overlapping rectangle shapes")]
    public static void ShapeRoiAndIntersectsOverlappingRectangleShapes()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(16, 24, 12, 11));

        ShapeRoi result = left.and(right);

        TestAssert.True(object.ReferenceEquals(left, result), "Expected unary ShapeRoi operator to update and return the caller.");
        var bounds = left.getBounds();
        TestAssert.Equal(16, bounds.X);
        TestAssert.Equal(24, bounds.Y);
        TestAssert.Equal(6, bounds.Width);
        TestAssert.Equal(6, bounds.Height);
        Roi[] rois = left.getRois();
        TestAssert.Equal(1, rois.Length);
        TestAssert.Equal(Roi.RECTANGLE, rois[0].getType());
        var roiBounds = rois[0].getBounds();
        TestAssert.Equal(16, roiBounds.X);
        TestAssert.Equal(24, roiBounds.Y);
        TestAssert.Equal(6, roiBounds.Width);
        TestAssert.Equal(6, roiBounds.Height);
    }

    [TestCase("ShapeRoi or unions overlapping rectangle shapes as Java path")]
    public static void ShapeRoiOrUnionsOverlappingRectangleShapesAsJavaPath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(16, 24, 12, 11));

        ShapeRoi result = left.or(right);

        TestAssert.True(object.ReferenceEquals(left, result), "Expected unary ShapeRoi operator to update and return the caller.");
        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(18, bounds.Width);
        TestAssert.Equal(15, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi or unions top-right overlapping rectangle shapes as Java path")]
    public static void ShapeRoiOrUnionsTopRightOverlappingRectangleShapesAsJavaPath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(16, 14, 12, 11));

        left.or(right);

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(14, bounds.Y);
        TestAssert.Equal(18, bounds.Width);
        TestAssert.Equal(16, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 14f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 14f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor splits overlapping rectangle shapes as Java path")]
    public static void ShapeRoiXorSplitsOverlappingRectangleShapesAsJavaPath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(16, 24, 12, 11));

        ShapeRoi result = left.xor(right);

        TestAssert.True(object.ReferenceEquals(left, result), "Expected unary ShapeRoi operator to update and return the caller.");
        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(18, bounds.Width);
        TestAssert.Equal(15, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 35f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi not subtracts overlapping rectangle shapes as Java path")]
    public static void ShapeRoiNotSubtractsOverlappingRectangleShapesAsJavaPath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(16, 24, 12, 11));

        ShapeRoi result = left.not(right);

        TestAssert.True(object.ReferenceEquals(left, result), "Expected unary ShapeRoi operator to update and return the caller.");
        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi not subtracts contained rectangle as Java hole path")]
    public static void ShapeRoiNotSubtractsContainedRectangleAsJavaHolePath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(13, 23, 4, 3));

        left.not(right);

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi not can subtract a second contained rectangle from restored hole path")]
    public static void ShapeRoiNotCanSubtractSecondContainedRectangleFromRestoredHolePath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.not(new ShapeRoi(new Roi(18, 23, 2, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi or fills a restored contained rectangle hole")]
    public static void ShapeRoiOrFillsRestoredContainedRectangleHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.or(new ShapeRoi(new Roi(13, 23, 4, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor fills a restored contained rectangle hole")]
    public static void ShapeRoiXorFillsRestoredContainedRectangleHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(13, 23, 4, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor adds a contained rectangle hole to restored hole path")]
    public static void ShapeRoiXorAddsContainedRectangleHoleToRestoredHolePath()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(18, 23, 2, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing outer bounds keeps hole and outside slice")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(8, 21, 4, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(8, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(14, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 21f,
            (float)PathIterator.SEG_LINETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 21f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 21f,
            (float)PathIterator.SEG_LINETO, 12f, 21f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing right outer bounds keeps hole and outside slice")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingRightOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(20, 21, 4, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(14, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 22f, 21f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 24f, 24f,
            (float)PathIterator.SEG_LINETO, 24f, 21f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 21f,
            (float)PathIterator.SEG_LINETO, 22f, 21f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing top outer bounds keeps hole and outside slice")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingTopOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(11, 18, 3, 4)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(18, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(12, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 11f, 18f,
            (float)PathIterator.SEG_LINETO, 11f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 22f,
            (float)PathIterator.SEG_LINETO, 11f, 22f,
            (float)PathIterator.SEG_LINETO, 11f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing bottom outer bounds keeps hole and outside slice")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingBottomOuterBoundsKeepsHoleAndOutsideSlice()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(11, 28, 3, 4)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(12, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 11f, 30f,
            (float)PathIterator.SEG_LINETO, 11f, 28f,
            (float)PathIterator.SEG_LINETO, 14f, 28f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 11f, 30f,
            (float)PathIterator.SEG_LINETO, 11f, 32f,
            (float)PathIterator.SEG_LINETO, 14f, 32f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing left outer bounds and hole")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingLeftOuterBoundsAndHole()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(8, 24, 6, 1),
            8,
            20,
            14,
            10,
            XorCrossingLeftOuterAndHolePath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing left outer bounds and top-left hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingLeftOuterBoundsAndTopLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(8, 22, 6, 2),
            8,
            20,
            14,
            10,
            XorCrossingLeftOuterAndTopLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing left outer bounds and bottom-left hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingLeftOuterBoundsAndBottomLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(8, 25, 6, 2),
            8,
            20,
            14,
            10,
            XorCrossingLeftOuterAndBottomLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing right outer bounds and hole")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingRightOuterBoundsAndHole()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(16, 24, 7, 1),
            10,
            20,
            13,
            10,
            XorCrossingRightOuterAndHolePath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing right outer bounds and top-right hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingRightOuterBoundsAndTopRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(16, 22, 7, 2),
            10,
            20,
            13,
            10,
            XorCrossingRightOuterAndTopRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing right outer bounds and bottom-right hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingRightOuterBoundsAndBottomRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(16, 25, 7, 2),
            10,
            20,
            13,
            10,
            XorCrossingRightOuterAndBottomRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing top outer bounds and hole")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingTopOuterBoundsAndHole()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(14, 18, 1, 6),
            10,
            18,
            12,
            12,
            XorCrossingTopOuterAndHolePath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing top outer bounds and top-left hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingTopOuterBoundsAndTopLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(12, 18, 2, 6),
            10,
            18,
            12,
            12,
            XorCrossingTopOuterAndTopLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing top outer bounds and top-right hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingTopOuterBoundsAndTopRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(16, 18, 2, 6),
            10,
            18,
            12,
            12,
            XorCrossingTopOuterAndTopRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing bottom outer bounds and hole")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingBottomOuterBoundsAndHole()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(14, 25, 1, 6),
            10,
            20,
            12,
            11,
            XorCrossingBottomOuterAndHolePath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing bottom outer bounds and bottom-left hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingBottomOuterBoundsAndBottomLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(12, 25, 2, 6),
            10,
            20,
            12,
            11,
            XorCrossingBottomOuterAndBottomLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing bottom outer bounds and bottom-right hole corner")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingBottomOuterBoundsAndBottomRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredHolePath(
            new Roi(16, 25, 2, 6),
            10,
            20,
            12,
            11,
            XorCrossingBottomOuterAndBottomRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left outer bounds and one hole")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndOneHole()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(8, 24, 6, 1),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstHolePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left outer bounds and first top-left hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndFirstTopLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(8, 22, 6, 2),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstTopLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left outer bounds and first bottom-left hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndFirstBottomLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(8, 25, 6, 2),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstBottomLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and one hole")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndOneHole()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(22, 24, 6, 1),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndSecondHolePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and second top-right hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndSecondTopRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(22, 22, 6, 2),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndSecondTopRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and second bottom-right hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndSecondBottomRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(22, 25, 6, 2),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndSecondBottomRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and one hole")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndOneHole()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(14, 18, 1, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstHolePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and first top-left hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstTopLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 18, 2, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstTopLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and first top-right hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstTopRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 18, 2, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstTopRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and second top-left hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndSecondTopLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(19, 18, 2, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndSecondTopLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and second top-right hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndSecondTopRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(22, 18, 2, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndSecondTopRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and both hole top edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndBothHoleTopEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 18, 13, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and first hole top edge and second top-left corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstHoleTopEdgeAndSecondTopLeftCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 18, 9, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstHoleTopEdgeAndSecondTopLeftCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and first top-right corner and second hole top edge")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndFirstTopRightCornerAndSecondHoleTopEdge()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 18, 9, 6),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndFirstTopRightCornerAndSecondHoleTopEdgePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing top outer bounds and both hole bottom edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingTopOuterBoundsAndBothHoleBottomEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 18, 13, 8),
            10,
            18,
            16,
            12,
            XorDoubleHoleCrossingTopOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and one hole")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndOneHole()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(14, 25, 1, 6),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndFirstHolePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and both hole bottom edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndBothHoleBottomEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 25, 13, 7),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and first hole bottom edge and second bottom-left corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstHoleBottomEdgeAndSecondBottomLeftCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 25, 9, 7),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndFirstHoleBottomEdgeAndSecondBottomLeftCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and first bottom-right corner and second hole bottom edge")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstBottomRightCornerAndSecondHoleBottomEdge()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 25, 9, 7),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndFirstBottomRightCornerAndSecondHoleBottomEdgePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and both hole top edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndBothHoleTopEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 23, 13, 9),
            10,
            20,
            16,
            12,
            XorDoubleHoleCrossingBottomOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and first bottom-left hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstBottomLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 25, 2, 6),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndFirstBottomLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and first bottom-right hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndFirstBottomRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 25, 2, 6),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndFirstBottomRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and second bottom-left hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndSecondBottomLeftHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(19, 25, 2, 6),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndSecondBottomLeftHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing bottom outer bounds and second bottom-right hole corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBottomOuterBoundsAndSecondBottomRightHoleCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(22, 25, 2, 6),
            10,
            20,
            16,
            11,
            XorDoubleHoleCrossingBottomOuterAndSecondBottomRightHoleCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path partially crossing first hole top-left")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathPartiallyCrossingFirstHoleTopLeft()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 22, 3, 3),
            10,
            20,
            16,
            10,
            XorDoubleHolePartialFirstTopLeftPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path partially crossing second hole top-right")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathPartiallyCrossingSecondHoleTopRight()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(21, 22, 3, 3),
            10,
            20,
            16,
            10,
            XorDoubleHolePartialSecondTopRightPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing both hole upper edges and upper band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBothHoleUpperEdgesAndUpperBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 22, 13, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingBothHoleUpperEdgesAndUpperBandPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left hole upper edge and right hole upper-left band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 22, 9, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBandPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right hole upper edge and left hole upper-right band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 22, 9, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBandPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing center upper band through both holes")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingCenterUpperBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(15, 22, 7, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingCenterUpperBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing center lower band through both holes")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingCenterLowerBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(15, 25, 7, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingCenterLowerBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left hole lower edge and right hole lower-left band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 25, 9, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBandPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right hole lower edge and left hole lower-right band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 25, 9, 2),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBandPath());
    }

    [TestCase("ShapeRoi xor with restored staggered double-hole path crossing left lower band and right upper band")]
    public static void ShapeRoiXorWithRestoredStaggeredDoubleHolePathCrossingLeftLowerBandAndRightUpperBand()
    {
        AssertShapeRoiXorWithRestoredStaggeredDoubleHolePath(
            new Roi(12, 24, 13, 3),
            XorStaggeredDoubleHoleCrossingLeftLowerBandAndRightUpperBandPath());
    }

    [TestCase("ShapeRoi xor with restored mirrored staggered double-hole path crossing right upper band and left lower band")]
    public static void ShapeRoiXorWithRestoredMirroredStaggeredDoubleHolePathCrossingRightUpperBandAndLeftLowerBand()
    {
        AssertShapeRoiXorWithRestoredMirroredStaggeredDoubleHolePath(
            new Roi(12, 24, 13, 3),
            XorMirroredStaggeredDoubleHoleCrossingRightUpperBandAndLeftLowerBandPath());
    }

    [TestCase("ShapeRoi xor with restored offset different-height double-hole path crossing left lower band and right upper band")]
    public static void ShapeRoiXorWithRestoredOffsetDifferentHeightDoubleHolePathCrossingLeftLowerBandAndRightUpperBand()
    {
        AssertShapeRoiXorWithRestoredOffsetDifferentHeightDoubleHolePath(
            new Roi(12, 24, 13, 5),
            XorOffsetDifferentHeightDoubleHoleCrossingLeftLowerBandAndRightUpperBandPath());
    }

    [TestCase("ShapeRoi xor with restored mirrored offset different-height double-hole path crossing right lower band and left upper band")]
    public static void ShapeRoiXorWithRestoredMirroredOffsetDifferentHeightDoubleHolePathCrossingRightLowerBandAndLeftUpperBand()
    {
        AssertShapeRoiXorWithRestoredMirroredOffsetDifferentHeightDoubleHolePath(
            new Roi(12, 24, 13, 5),
            XorMirroredOffsetDifferentHeightDoubleHoleCrossingRightLowerBandAndLeftUpperBandPath());
    }

    [TestCase("ShapeRoi xor with restored partial-overlap different-height double-hole path crossing left hole and middle band")]
    public static void ShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingLeftHoleAndMiddleBand()
    {
        AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 24, 7, 5),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleAndMiddleBandPath());
    }

    [TestCase("ShapeRoi xor with restored mirrored partial-overlap different-height double-hole path crossing right hole and middle band")]
    public static void ShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingRightHoleAndMiddleBand()
    {
        AssertShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(18, 24, 7, 5),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingRightHoleAndMiddleBandPath());
    }

    [TestCase("ShapeRoi xor with restored mirrored partial-overlap different-height double-hole path crossing left hole right band and right hole")]
    public static void ShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingLeftHoleRightBandAndRightHole()
    {
        AssertShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(16, 24, 9, 5),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleRightBandAndRightHolePath());
    }

    [TestCase("ShapeRoi xor with restored mirrored partial-overlap different-height double-hole path crossing different-height upper band through both holes")]
    public static void ShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightUpperBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 24, 13, 2),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightUpperBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored mirrored partial-overlap different-height double-hole path crossing different-height lower band through both holes")]
    public static void ShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightLowerBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 26, 13, 3),
            XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightLowerBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored partial-overlap different-height double-hole path crossing left hole and right hole left band")]
    public static void ShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingLeftHoleAndRightHoleLeftBand()
    {
        AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 24, 9, 5),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleAndRightHoleLeftBandPath());
    }

    [TestCase("ShapeRoi xor with restored partial-overlap different-height double-hole path crossing upper band and right hole left band")]
    public static void ShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingUpperBandAndRightHoleLeftBand()
    {
        AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 24, 9, 2),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingUpperBandAndRightHoleLeftBandPath());
    }

    [TestCase("ShapeRoi xor with restored partial-overlap different-height double-hole path crossing lower band and right hole left band")]
    public static void ShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingLowerBandAndRightHoleLeftBand()
    {
        AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 26, 9, 3),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingLowerBandAndRightHoleLeftBandPath());
    }

    [TestCase("ShapeRoi xor with restored partial-overlap different-height double-hole path crossing different-height upper band through both holes")]
    public static void ShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightUpperBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 24, 13, 2),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightUpperBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored partial-overlap different-height double-hole path crossing different-height lower band through both holes")]
    public static void ShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePathCrossingDifferentHeightLowerBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
            new Roi(12, 26, 13, 3),
            XorPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightLowerBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing both hole lower halves and lower band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBothHoleLowerHalvesAndLowerBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 24, 13, 4),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingBothHoleLowerHalvesAndLowerBandPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing center band through both holes")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingCenterBandThroughBothHoles()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(15, 22, 7, 7),
            10,
            20,
            16,
            10,
            XorDoubleHoleCrossingCenterBandThroughBothHolesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path containing both holes as independent islands")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathContainingBothHolesAsIndependentIslands()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 22, 13, 7),
            10,
            20,
            16,
            10,
            XorDoubleHoleContainingBothHolesAsIndependentIslandsPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path containing left hole and right hole left band")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathContainingLeftHoleAndRightHoleLeftBand()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 22, 9, 7),
            10,
            20,
            16,
            10,
            XorDoubleHoleContainingLeftHoleAndRightHoleLeftBandPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path containing left hole right band and right hole")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathContainingLeftHoleRightBandAndRightHole()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(16, 22, 9, 7),
            10,
            20,
            16,
            10,
            XorDoubleHoleContainingLeftHoleRightBandAndRightHolePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left outer bounds and both hole top edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndBothHoleTopEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(8, 22, 16, 2),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left outer bounds and first hole top edge and second top-left corner")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndFirstHoleTopEdgeAndSecondTopLeftCorner()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(8, 22, 13, 2),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndFirstHoleTopEdgeAndSecondTopLeftCornerPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing left outer bounds and both hole bottom edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingLeftOuterBoundsAndBothHoleBottomEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(8, 25, 16, 2),
            8,
            20,
            18,
            10,
            XorDoubleHoleCrossingLeftOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and both hole top edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndBothHoleTopEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 22, 16, 2),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndBothHoleTopEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and first top-right corner and second hole top edge")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndFirstTopRightCornerAndSecondHoleTopEdge()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(15, 22, 13, 2),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndFirstTopRightCornerAndSecondHoleTopEdgePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and both hole bottom edges")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndBothHoleBottomEdges()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(12, 25, 16, 2),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndBothHoleBottomEdgesPath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing right outer bounds and first bottom-right corner and second hole bottom edge")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingRightOuterBoundsAndFirstBottomRightCornerAndSecondHoleBottomEdge()
    {
        AssertShapeRoiXorWithRestoredDoubleHolePath(
            new Roi(15, 25, 13, 2),
            10,
            20,
            18,
            10,
            XorDoubleHoleCrossingRightOuterAndFirstBottomRightCornerAndSecondHoleBottomEdgePath());
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing both holes horizontally")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBothHolesHorizontally()
    {
        AssertShapeRoiXorWithRestoredHorizontalDoubleHolePath(
            new Roi(12, 24, 13, 1),
            XorHorizontalDoubleHolePath());
    }

    [TestCase("ShapeRoi xor with restored horizontal double-hole path touching outer bounds is unsupported")]
    public static void ShapeRoiXorWithRestoredHorizontalDoubleHolePathTouchingOuterBoundsIsUnsupported()
    {
        AssertShapeRoiXorWithRestoredHorizontalDoubleHolePathIsUnsupported(
            new Roi(10, 24, 15, 1));
    }

    [TestCase("ShapeRoi xor with restored double-hole path crossing both holes vertically")]
    public static void ShapeRoiXorWithRestoredDoubleHolePathCrossingBothHolesVertically()
    {
        AssertShapeRoiXorWithRestoredVerticalDoubleHolePath(
            new Roi(14, 22, 1, 13),
            XorVerticalDoubleHolePath());
    }

    [TestCase("ShapeRoi xor with restored vertical double-hole path touching outer bounds is unsupported")]
    public static void ShapeRoiXorWithRestoredVerticalDoubleHolePathTouchingOuterBoundsIsUnsupported()
    {
        AssertShapeRoiXorWithRestoredVerticalDoubleHolePathIsUnsupported(
            new Roi(14, 20, 1, 15));
    }

    [TestCase("ShapeRoi xor with restored hole path crossing hole horizontally")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingHoleHorizontally()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(12, 23, 8, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path crossing hole vertically")]
    public static void ShapeRoiXorWithRestoredHolePathCrossingHoleVertically()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(new Roi(13, 22, 4, 6)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(20, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(10, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 22f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 28f,
            (float)PathIterator.SEG_LINETO, 13f, 28f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole top-left")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleTopLeft()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(12, 22, 3, 3), XorPartialHoleTopLeftPath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole top-right")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleTopRight()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(15, 22, 3, 3), XorPartialHoleTopRightPath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole bottom-left")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleBottomLeft()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(12, 24, 3, 3), XorPartialHoleBottomLeftPath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole bottom-right")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleBottomRight()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(15, 24, 3, 3), XorPartialHoleBottomRightPath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole left edge")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleLeftEdge()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(12, 24, 3, 1), XorPartialHoleLeftEdgePath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole right edge")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleRightEdge()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(15, 24, 3, 1), XorPartialHoleRightEdgePath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole top edge")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleTopEdge()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(14, 22, 2, 3), XorPartialHoleTopEdgePath());
    }

    [TestCase("ShapeRoi xor with restored hole path partially crossing hole bottom edge")]
    public static void ShapeRoiXorWithRestoredHolePathPartiallyCrossingHoleBottomEdge()
    {
        AssertShapeRoiXorWithRestoredHolePath(new Roi(14, 24, 2, 3), XorPartialHoleBottomEdgePath());
    }

    [TestCase("ShapeRoi and intersects restored hole path with contained rectangle outside hole")]
    public static void ShapeRoiAndIntersectsRestoredHolePathWithContainedRectangleOutsideHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.and(new ShapeRoi(new Roi(18, 23, 2, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(18, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(2, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 18f, 23f,
            (float)PathIterator.SEG_LINETO, 18f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and intersects restored hole path with rectangle crossing outer bounds")]
    public static void ShapeRoiAndIntersectsRestoredHolePathWithRectangleCrossingOuterBounds()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.and(new ShapeRoi(new Roi(8, 21, 4, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(10, bounds.X);
        TestAssert.Equal(21, bounds.Y);
        TestAssert.Equal(2, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 21f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 21f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and intersects restored hole path with rectangle partially crossing hole")]
    public static void ShapeRoiAndIntersectsRestoredHolePathWithRectanglePartiallyCrossingHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.and(new ShapeRoi(new Roi(12, 22, 4, 4)));

        var bounds = left.getBounds();
        TestAssert.Equal(12, bounds.X);
        TestAssert.Equal(22, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 22f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 22f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and intersects restored hole path with rectangle split horizontally by hole")]
    public static void ShapeRoiAndIntersectsRestoredHolePathWithRectangleSplitHorizontallyByHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.and(new ShapeRoi(new Roi(12, 23, 8, 3)));

        var bounds = left.getBounds();
        TestAssert.Equal(12, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(8, bounds.Width);
        TestAssert.Equal(3, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 23f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and intersects restored hole path with rectangle split vertically by hole")]
    public static void ShapeRoiAndIntersectsRestoredHolePathWithRectangleSplitVerticallyByHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.and(new ShapeRoi(new Roi(13, 22, 4, 8)));

        var bounds = left.getBounds();
        TestAssert.Equal(13, bounds.X);
        TestAssert.Equal(22, bounds.Y);
        TestAssert.Equal(4, bounds.Width);
        TestAssert.Equal(8, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 22f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and intersects restored double-hole path into three columns")]
    public static void ShapeRoiAndIntersectsRestoredDoubleHolePathIntoThreeColumns()
    {
        var left = new ShapeRoi(new Roi(10, 20, 14, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 2, 4)));
        left.not(new ShapeRoi(new Roi(18, 23, 2, 4)));

        left.and(new ShapeRoi(new Roi(11, 23, 12, 4)));

        var bounds = left.getBounds();
        TestAssert.Equal(11, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(12, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 11f, 23f,
            (float)PathIterator.SEG_LINETO, 11f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 18f, 27f,
            (float)PathIterator.SEG_LINETO, 18f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and intersects restored mixed double-hole path into hole and columns")]
    public static void ShapeRoiAndIntersectsRestoredMixedDoubleHolePathIntoHoleAndColumns()
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 10));
        left.not(new ShapeRoi(new Roi(13, 24, 2, 2)));
        left.not(new ShapeRoi(new Roi(19, 23, 2, 4)));

        left.and(new ShapeRoi(new Roi(11, 23, 14, 4)));

        var bounds = left.getBounds();
        TestAssert.Equal(11, bounds.X);
        TestAssert.Equal(23, bounds.Y);
        TestAssert.Equal(14, bounds.Width);
        TestAssert.Equal(4, bounds.Height);
        AssertFloatArray(new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 11f, 23f,
            (float)PathIterator.SEG_LINETO, 11f, 27f,
            (float)PathIterator.SEG_LINETO, 19f, 27f,
            (float)PathIterator.SEG_LINETO, 19f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 21f, 27f,
            (float)PathIterator.SEG_LINETO, 25f, 27f,
            (float)PathIterator.SEG_LINETO, 25f, 23f,
            (float)PathIterator.SEG_CLOSE
        }, left.getShapeAsArray());
    }

    [TestCase("ShapeRoi and returns empty path for restored hole")]
    public static void ShapeRoiAndReturnsEmptyPathForRestoredHole()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.and(new ShapeRoi(new Roi(14, 24, 1, 1)));

        TestAssert.Equal(Rectangle.Empty, left.getBounds());
        TestAssert.Equal(0, left.getShapeAsArray().Length);
    }

    [TestCase("ShapeRoi and returns empty path for disjoint rectangle shapes")]
    public static void ShapeRoiAndReturnsEmptyPathForDisjointRectangleShapes()
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        var right = new ShapeRoi(new Roi(30, 40, 4, 5));

        left.and(right);

        TestAssert.Equal(Rectangle.Empty, left.getBounds());
        TestAssert.Equal(0, left.getShapeAsArray().Length);
    }

    [TestCase("ShapeRoi trySimplify converts a single linear path to Roi")]
    public static void ShapeRoiTrySimplifyConvertsSingleLinearPathToRoi()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 2f, 3f,
            (float)PathIterator.SEG_LINETO, 6f, 7f
        };
        var shape = new ShapeRoi(shapeArray);

        Roi simplified = shape.trySimplify();

        TestAssert.Equal(Roi.LINE, simplified.getType());
        AssertClose(Math.Sqrt(32.0), simplified.getLength());
    }

    [TestCase("ShapeRoi trySimplify keeps composite paths as ShapeRoi")]
    public static void ShapeRoiTrySimplifyKeepsCompositePathsAsShapeRoi()
    {
        var shapeArray = new[]
        {
            (float)PathIterator.SEG_MOVETO, 1f, 1f,
            (float)PathIterator.SEG_LINETO, 4f, 1f,
            (float)PathIterator.SEG_LINETO, 3f, 3f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 7f, 2f,
            (float)PathIterator.SEG_LINETO, 9f, 2f,
            (float)PathIterator.SEG_LINETO, 8f, 5f,
            (float)PathIterator.SEG_CLOSE
        };
        var shape = new ShapeRoi(shapeArray);

        Roi simplified = shape.trySimplify();

        TestAssert.True(object.ReferenceEquals(shape, simplified), "Expected a multi-subpath shape to remain composite.");
    }

    [TestCase("FlatteningPathIterator converts curved GeneralPath segments to lines")]
    public static void FlatteningPathIteratorConvertsCurvedGeneralPathSegmentsToLines()
    {
        var path = new GeneralPath();
        path.moveTo(2f, 6f);
        path.quadTo(4f, 2f, 6f, 6f);
        path.curveTo(7f, 2f, 9f, 2f, 10f, 6f);
        path.closePath();
        var iterator = new FlatteningPathIterator(path.getPathIterator(), 0.1);
        var coords = new float[6];
        var sawMoveTo = false;
        var sawClose = false;
        var lineCount = 0;
        var flattened = new FloatPolygon(new float[64], new float[64], 0);

        while (!iterator.isDone())
        {
            int segmentType = iterator.currentSegment(coords);
            TestAssert.True(segmentType != PathIterator.SEG_QUADTO && segmentType != PathIterator.SEG_CUBICTO,
                $"Expected flattened iterator to omit curved segment type {segmentType}.");
            if (segmentType == PathIterator.SEG_MOVETO)
                sawMoveTo = true;
            else if (segmentType == PathIterator.SEG_LINETO)
            {
                flattened.xpoints[flattened.npoints] = coords[0];
                flattened.ypoints[flattened.npoints] = coords[1];
                flattened.npoints++;
                lineCount++;
            }
            else if (segmentType == PathIterator.SEG_CLOSE)
                sawClose = true;
            iterator.next();
        }

        TestAssert.True(sawMoveTo, "Expected flattened iterator to preserve MOVETO.");
        TestAssert.True(sawClose, "Expected flattened iterator to preserve CLOSE.");
        TestAssert.True(lineCount > 3, $"Expected curved path to flatten into multiple lines, got {lineCount}.");
        AssertContainsFloatPoint(flattened, 4f, 4f, 0.2f);
        AssertContainsFloatPoint(flattened, 8f, 3f, 0.5f);
    }

    private static void AssertClose(double expected, double actual, double tolerance = 1e-6)
    {
        TestAssert.True(Math.Abs(expected - actual) < tolerance, $"Expected {expected}, got {actual}.");
    }

    private static void AssertPolygonWithinBounds(Polygon polygon, int minX, int minY, int maxX, int maxY)
    {
        for (int i = 0; i < polygon.npoints; i++)
        {
            TestAssert.True(polygon.xpoints[i] >= minX && polygon.xpoints[i] <= maxX, $"Expected x[{i}] within [{minX}, {maxX}], got {polygon.xpoints[i]}.");
            TestAssert.True(polygon.ypoints[i] >= minY && polygon.ypoints[i] <= maxY, $"Expected y[{i}] within [{minY}, {maxY}], got {polygon.ypoints[i]}.");
        }
    }

    private static void AssertPolygon(Polygon polygon, int[] expectedX, int[] expectedY)
    {
        TestAssert.Equal(expectedX.Length, polygon.npoints, $"Expected {expectedX.Length} points, got {polygon.npoints}.");
        for (int i = 0; i < expectedX.Length; i++)
        {
            TestAssert.Equal(expectedX[i], polygon.xpoints[i], $"Expected x[{i}]={expectedX[i]}, got {polygon.xpoints[i]}.");
            TestAssert.Equal(expectedY[i], polygon.ypoints[i], $"Expected y[{i}]={expectedY[i]}, got {polygon.ypoints[i]}.");
        }
    }

    private static void AssertFloatPoint(FloatPolygon polygon, int index, float expectedX, float expectedY)
    {
        TestAssert.True(index < polygon.npoints, $"Expected point {index}, got {polygon.npoints} points.");
        AssertClose(expectedX, polygon.xpoints[index]);
        AssertClose(expectedY, polygon.ypoints[index]);
    }

    private static void AssertNoNaNInUsedPoints(FloatPolygon polygon)
    {
        for (int i = 0; i < polygon.npoints; i++)
        {
            TestAssert.True(!float.IsNaN(polygon.xpoints[i]), $"Expected x[{i}] not to be NaN.");
            TestAssert.True(!float.IsNaN(polygon.ypoints[i]), $"Expected y[{i}] not to be NaN.");
        }
    }

    private static void AssertContainsFloatPoint(FloatPolygon polygon, float expectedX, float expectedY, float tolerance)
    {
        for (int i = 0; i < polygon.npoints; i++)
        {
            if (Math.Abs(polygon.xpoints[i] - expectedX) <= tolerance &&
                Math.Abs(polygon.ypoints[i] - expectedY) <= tolerance)
                return;
        }
        throw new Exception($"Expected polygon to contain a point near ({expectedX}, {expectedY}).");
    }

    private static void AssertFloatArray(float[] expected, float[] actual)
    {
        TestAssert.Equal(expected.Length, actual.Length, $"Expected {expected.Length} values, got {actual.Length}.");
        for (int i = 0; i < expected.Length; i++)
            TestAssert.True(Math.Abs(expected[i] - actual[i]) < 1e-6f, $"Expected value[{i}]={expected[i]}, got {actual[i]}.");
    }

    private static void AssertAreaXorWithRestoredHolePath(Rectangle2D.Double rhs, float[] expectedPath)
    {
        AssertAreaXorWithRestoredHolePath(rhs, 10, 20, 12, 10, expectedPath);
    }

    private static void AssertAreaXorWithRestoredHolePath(
        Rectangle2D.Double rhs,
        int expectedX,
        int expectedY,
        int expectedWidth,
        int expectedHeight,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 12.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), expectedX, expectedY, expectedWidth, expectedHeight);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredHolePath(Roi rhs, float[] expectedPath)
    {
        AssertShapeRoiXorWithRestoredHolePath(rhs, 10, 20, 12, 10, expectedPath);
    }

    private static void AssertShapeRoiXorWithRestoredHolePath(
        Roi rhs,
        int expectedX,
        int expectedY,
        int expectedWidth,
        int expectedHeight,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 12, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), expectedX, expectedY, expectedWidth, expectedHeight);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredHorizontalDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 18.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 18, 10);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertAreaXorWithRestoredHorizontalDoubleHolePathIsUnsupported(Rectangle2D.Double rhs)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 18.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 23.0, 4.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 18, 10);
        TestAssert.True(restored.contains(11.0, 21.0), "Point outside band and holes should remain inside.");
        TestAssert.True(restored.contains(15.0, 24.5), "Hole interior covered by rhs should become filled.");
        TestAssert.True(!restored.contains(11.0, 24.5), "Solid band covered by rhs should become empty.");
    }

    private static void AssertShapeRoiXorWithRestoredHorizontalDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 18, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));
        left.not(new ShapeRoi(new Roi(20, 23, 4, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 18, 10);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertShapeRoiXorWithRestoredHorizontalDoubleHolePathIsUnsupported(Roi rhs)
    {
        var left = new ShapeRoi(new Roi(10, 20, 18, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));
        left.not(new ShapeRoi(new Roi(20, 23, 4, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 18, 10);
        TestAssert.True(left.contains(11, 21), "Point outside band and holes should remain inside ShapeRoi.");
        TestAssert.True(left.contains(15, 24), "Hole covered by rhs should become inside ShapeRoi.");
        TestAssert.True(!left.contains(11, 24), "Solid band covered by rhs should be excluded.");
    }

    private static void AssertAreaXorWithRestoredVerticalDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 10.0, 18.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 3.0, 4.0)));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 30.0, 3.0, 4.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 10, 18);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertAreaXorWithRestoredVerticalDoubleHolePathIsUnsupported(Rectangle2D.Double rhs)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 10.0, 18.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 3.0, 4.0)));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 30.0, 3.0, 4.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 10, 18);
        TestAssert.True(areaContainsCheck(restored, 11.0, 21.0), "Point outside vertical band should remain inside.");
        TestAssert.True(areaContainsCheck(restored, 14.5, 25.0), "Top hole covered by rhs should become filled.");
        TestAssert.True(!areaContainsCheck(restored, 14.5, 21.0), "Solid top band covered by rhs should become empty.");
    }

    private static bool areaContainsCheck(Area area, double x, double y) => area.contains(x, y);

    private static void AssertShapeRoiXorWithRestoredVerticalDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 10, 18));
        left.not(new ShapeRoi(new Roi(13, 23, 3, 4)));
        left.not(new ShapeRoi(new Roi(13, 30, 3, 4)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 10, 18);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertShapeRoiXorWithRestoredVerticalDoubleHolePathIsUnsupported(Roi rhs)
    {
        var left = new ShapeRoi(new Roi(10, 20, 10, 18));
        left.not(new ShapeRoi(new Roi(13, 23, 3, 4)));
        left.not(new ShapeRoi(new Roi(13, 30, 3, 4)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 10, 18);
        TestAssert.True(left.contains(11, 21), "Point outside vertical band should remain inside ShapeRoi.");
        TestAssert.True(left.contains(14, 25), "Top hole covered by rhs should become inside ShapeRoi.");
        TestAssert.True(!left.contains(14, 21), "Solid top band covered by rhs should be excluded.");
    }

    private static void AssertAreaXorWithRestoredDoubleHolePath(
        Rectangle2D.Double rhs,
        int expectedX,
        int expectedY,
        int expectedWidth,
        int expectedHeight,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 10.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 23.0, 3.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), expectedX, expectedY, expectedWidth, expectedHeight);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredDoubleHolePath(
        Roi rhs,
        int expectedX,
        int expectedY,
        int expectedWidth,
        int expectedHeight,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 10));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));
        left.not(new ShapeRoi(new Roi(20, 23, 3, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), expectedX, expectedY, expectedWidth, expectedHeight);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredStaggeredDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 12.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 25.0, 3.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 16, 12);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredStaggeredDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 12));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 3)));
        left.not(new ShapeRoi(new Roi(20, 25, 3, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 16, 12);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredMirroredStaggeredDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 12.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 25.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 23.0, 3.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 16, 12);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredMirroredStaggeredDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 12));
        left.not(new ShapeRoi(new Roi(13, 25, 4, 3)));
        left.not(new ShapeRoi(new Roi(20, 23, 3, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 16, 12);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredOffsetDifferentHeightDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 14.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 2.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 27.0, 3.0, 3.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredOffsetDifferentHeightDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 14));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 2)));
        left.not(new ShapeRoi(new Roi(20, 27, 3, 3)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredMirroredOffsetDifferentHeightDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 14.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 27.0, 4.0, 3.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 23.0, 3.0, 2.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredMirroredOffsetDifferentHeightDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 14));
        left.not(new ShapeRoi(new Roi(13, 27, 4, 3)));
        left.not(new ShapeRoi(new Roi(20, 23, 3, 2)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 14.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 23.0, 4.0, 4.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 25.0, 3.0, 5.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredPartialOverlapDifferentHeightDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 14));
        left.not(new ShapeRoi(new Roi(13, 23, 4, 4)));
        left.not(new ShapeRoi(new Roi(20, 25, 3, 5)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertAreaXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
        Rectangle2D.Double rhs,
        float[] expectedPath)
    {
        var area = new Area(new Rectangle2D.Double(10.0, 20.0, 16.0, 14.0));
        area.subtract(new Area(new Rectangle2D.Double(13.0, 25.0, 4.0, 5.0)));
        area.subtract(new Area(new Rectangle2D.Double(20.0, 23.0, 3.0, 4.0)));
        Area restored = new Area(area.toGeneralPath());

        restored.exclusiveOr(new Area(rhs));

        AssertBounds(restored.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, ShapeToArray(restored));
    }

    private static void AssertShapeRoiXorWithRestoredMirroredPartialOverlapDifferentHeightDoubleHolePath(
        Roi rhs,
        float[] expectedPath)
    {
        var left = new ShapeRoi(new Roi(10, 20, 16, 14));
        left.not(new ShapeRoi(new Roi(13, 25, 4, 5)));
        left.not(new ShapeRoi(new Roi(20, 23, 3, 4)));

        left.xor(new ShapeRoi(rhs));

        AssertBounds(left.getBounds(), 10, 20, 16, 14);
        AssertFloatArray(expectedPath, left.getShapeAsArray());
    }

    private static void AssertRestoredHoleOuterBounds(Rectangle bounds)
    {
        AssertBounds(bounds, 10, 20, 12, 10);
    }

    private static void AssertBounds(Rectangle bounds, int expectedX, int expectedY, int expectedWidth, int expectedHeight)
    {
        TestAssert.Equal(expectedX, bounds.X);
        TestAssert.Equal(expectedY, bounds.Y);
        TestAssert.Equal(expectedWidth, bounds.Width);
        TestAssert.Equal(expectedHeight, bounds.Height);
    }

    private static float[] XorCrossingLeftOuterAndHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 8f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingLeftOuterAndTopLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 22f,
            (float)PathIterator.SEG_LINETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_LINETO, 14f, 22f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingLeftOuterAndBottomLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 8f, 25f,
            (float)PathIterator.SEG_LINETO, 8f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingRightOuterAndHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingRightOuterAndTopRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 22f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 22f,
            (float)PathIterator.SEG_LINETO, 22f, 22f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingRightOuterAndBottomRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 22f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 27f,
            (float)PathIterator.SEG_LINETO, 16f, 27f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingTopOuterAndHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 18f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingTopOuterAndTopLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 18f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingTopOuterAndTopRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 18f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingBottomOuterAndHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 31f,
            (float)PathIterator.SEG_LINETO, 15f, 31f,
            (float)PathIterator.SEG_LINETO, 15f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingBottomOuterAndBottomLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 31f,
            (float)PathIterator.SEG_LINETO, 14f, 31f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorCrossingBottomOuterAndBottomRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 18f, 25f,
            (float)PathIterator.SEG_LINETO, 18f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 31f,
            (float)PathIterator.SEG_LINETO, 18f, 31f,
            (float)PathIterator.SEG_LINETO, 18f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorHorizontalDoubleHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 24f, 23f,
            (float)PathIterator.SEG_LINETO, 24f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 28f, 30f,
            (float)PathIterator.SEG_LINETO, 28f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorVerticalDoubleHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 34f,
            (float)PathIterator.SEG_LINETO, 15f, 34f,
            (float)PathIterator.SEG_LINETO, 15f, 30f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 15f, 22f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 34f,
            (float)PathIterator.SEG_LINETO, 15f, 34f,
            (float)PathIterator.SEG_LINETO, 15f, 35f,
            (float)PathIterator.SEG_LINETO, 14f, 35f,
            (float)PathIterator.SEG_LINETO, 14f, 34f,
            (float)PathIterator.SEG_LINETO, 13f, 34f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 38f,
            (float)PathIterator.SEG_LINETO, 20f, 38f,
            (float)PathIterator.SEG_LINETO, 20f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftOuterAndFirstHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 8f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftOuterAndFirstTopLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 22f,
            (float)PathIterator.SEG_LINETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_LINETO, 14f, 22f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftOuterAndFirstBottomLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 8f, 25f,
            (float)PathIterator.SEG_LINETO, 8f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndSecondHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndSecondTopRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 22f, 23f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_LINETO, 28f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 22f, 23f,
            (float)PathIterator.SEG_LINETO, 22f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndSecondBottomRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 27f,
            (float)PathIterator.SEG_LINETO, 28f, 27f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 27f,
            (float)PathIterator.SEG_LINETO, 22f, 27f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndFirstHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 18f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 20f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndFirstTopLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 18f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 20f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndFirstTopRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 18f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 20f,
            (float)PathIterator.SEG_LINETO, 18f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndSecondTopLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 19f, 18f,
            (float)PathIterator.SEG_LINETO, 19f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 19f, 24f,
            (float)PathIterator.SEG_LINETO, 19f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndSecondTopRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 22f, 18f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_LINETO, 24f, 20f,
            (float)PathIterator.SEG_LINETO, 24f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 23f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 24f, 20f,
            (float)PathIterator.SEG_LINETO, 24f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 22f, 23f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndBothHoleTopEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 18f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndFirstHoleTopEdgeAndSecondTopLeftCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 18f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 20f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndFirstTopRightCornerAndSecondHoleTopEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 18f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingTopOuterAndBothHoleBottomEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 12f, 18f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 18f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 20f,
            (float)PathIterator.SEG_LINETO, 25f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndFirstHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 25f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 14f, 31f,
            (float)PathIterator.SEG_LINETO, 15f, 31f,
            (float)PathIterator.SEG_LINETO, 15f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndBothHoleBottomEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 25f, 25f,
            (float)PathIterator.SEG_LINETO, 25f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 32f,
            (float)PathIterator.SEG_LINETO, 25f, 32f,
            (float)PathIterator.SEG_LINETO, 25f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndFirstHoleBottomEdgeAndSecondBottomLeftCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 32f,
            (float)PathIterator.SEG_LINETO, 21f, 32f,
            (float)PathIterator.SEG_LINETO, 21f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndFirstBottomRightCornerAndSecondHoleBottomEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 25f, 25f,
            (float)PathIterator.SEG_LINETO, 25f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 32f,
            (float)PathIterator.SEG_LINETO, 25f, 32f,
            (float)PathIterator.SEG_LINETO, 25f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndBothHoleTopEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 25f, 23f,
            (float)PathIterator.SEG_LINETO, 25f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 32f,
            (float)PathIterator.SEG_LINETO, 25f, 32f,
            (float)PathIterator.SEG_LINETO, 25f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndFirstBottomLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 12f, 30f,
            (float)PathIterator.SEG_LINETO, 12f, 31f,
            (float)PathIterator.SEG_LINETO, 14f, 31f,
            (float)PathIterator.SEG_LINETO, 14f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndFirstBottomRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 18f, 25f,
            (float)PathIterator.SEG_LINETO, 18f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 30f,
            (float)PathIterator.SEG_LINETO, 16f, 31f,
            (float)PathIterator.SEG_LINETO, 18f, 31f,
            (float)PathIterator.SEG_LINETO, 18f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndSecondBottomLeftHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 19f, 30f,
            (float)PathIterator.SEG_LINETO, 19f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 19f, 30f,
            (float)PathIterator.SEG_LINETO, 19f, 31f,
            (float)PathIterator.SEG_LINETO, 21f, 31f,
            (float)PathIterator.SEG_LINETO, 21f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBottomOuterAndSecondBottomRightHoleCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 25f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 31f,
            (float)PathIterator.SEG_LINETO, 24f, 31f,
            (float)PathIterator.SEG_LINETO, 24f, 30f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHolePartialFirstTopLeftPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 15f, 22f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHolePartialSecondTopRightPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 24f, 22f,
            (float)PathIterator.SEG_LINETO, 24f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 21f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBothHoleLowerHalvesAndLowerBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 28f,
            (float)PathIterator.SEG_LINETO, 12f, 28f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingBothHoleUpperEdgesAndUpperBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 25f, 22f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftHoleUpperEdgeAndRightHoleUpperLeftBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 21f, 22f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightHoleUpperEdgeAndLeftHoleUpperRightBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 25f, 22f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftHoleLowerEdgeAndRightHoleLowerLeftBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightHoleLowerEdgeAndLeftHoleLowerRightBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 25f, 25f,
            (float)PathIterator.SEG_LINETO, 25f, 27f,
            (float)PathIterator.SEG_LINETO, 16f, 27f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorStaggeredDoubleHoleCrossingLeftLowerBandAndRightUpperBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 28f,
            (float)PathIterator.SEG_LINETO, 20f, 28f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 32f,
            (float)PathIterator.SEG_LINETO, 26f, 32f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorMirroredStaggeredDoubleHoleCrossingRightUpperBandAndLeftLowerBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 28f,
            (float)PathIterator.SEG_LINETO, 13f, 28f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 32f,
            (float)PathIterator.SEG_LINETO, 26f, 32f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorOffsetDifferentHeightDoubleHoleCrossingLeftLowerBandAndRightUpperBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorMirroredOffsetDifferentHeightDoubleHoleCrossingRightLowerBandAndLeftUpperBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleAndMiddleBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 19f, 24f,
            (float)PathIterator.SEG_LINETO, 19f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingRightHoleAndMiddleBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 18f, 29f,
            (float)PathIterator.SEG_LINETO, 18f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleRightBandAndRightHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightUpperBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorMirroredPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightLowerBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 27f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 25f, 26f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 29f,
            (float)PathIterator.SEG_LINETO, 17f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 30f,
            (float)PathIterator.SEG_LINETO, 13f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialOverlapDifferentHeightDoubleHoleCrossingLeftHoleAndRightHoleLeftBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 21f, 29f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialOverlapDifferentHeightDoubleHoleCrossingUpperBandAndRightHoleLeftBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialOverlapDifferentHeightDoubleHoleCrossingLowerBandAndRightHoleLeftBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 21f, 29f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightUpperBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 24f,
            (float)PathIterator.SEG_LINETO, 25f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialOverlapDifferentHeightDoubleHoleCrossingDifferentHeightLowerBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 27f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 25f, 26f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 29f,
            (float)PathIterator.SEG_LINETO, 23f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 30f,
            (float)PathIterator.SEG_LINETO, 20f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 34f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingCenterUpperBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 24f,
            (float)PathIterator.SEG_LINETO, 22f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 22f,
            (float)PathIterator.SEG_LINETO, 22f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingCenterLowerBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingCenterBandThroughBothHolesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 22f, 22f,
            (float)PathIterator.SEG_LINETO, 22f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 26f,
            (float)PathIterator.SEG_LINETO, 22f, 29f,
            (float)PathIterator.SEG_LINETO, 15f, 29f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleContainingBothHolesAsIndependentIslandsPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 25f, 22f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleContainingLeftHoleAndRightHoleLeftBandPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 21f, 22f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 26f,
            (float)PathIterator.SEG_LINETO, 21f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 29f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleContainingLeftHoleRightBandAndRightHolePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 25f, 22f,
            (float)PathIterator.SEG_LINETO, 25f, 29f,
            (float)PathIterator.SEG_LINETO, 16f, 29f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 16f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftOuterAndBothHoleTopEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 22f,
            (float)PathIterator.SEG_LINETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_LINETO, 24f, 22f,
            (float)PathIterator.SEG_LINETO, 24f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftOuterAndFirstHoleTopEdgeAndSecondTopLeftCornerPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 8f, 22f,
            (float)PathIterator.SEG_LINETO, 8f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 24f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 22f,
            (float)PathIterator.SEG_LINETO, 21f, 22f,
            (float)PathIterator.SEG_LINETO, 21f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 24f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingLeftOuterAndBothHoleBottomEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 8f, 25f,
            (float)PathIterator.SEG_LINETO, 8f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 25f,
            (float)PathIterator.SEG_LINETO, 24f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 27f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndBothHoleTopEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_LINETO, 28f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndFirstTopRightCornerAndSecondHoleTopEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 28f, 24f,
            (float)PathIterator.SEG_LINETO, 28f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 24f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 20f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 22f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndBothHoleBottomEdgesPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 27f,
            (float)PathIterator.SEG_LINETO, 28f, 27f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorDoubleHoleCrossingRightOuterAndFirstBottomRightCornerAndSecondHoleBottomEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 26f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 27f,
            (float)PathIterator.SEG_LINETO, 28f, 27f,
            (float)PathIterator.SEG_LINETO, 28f, 25f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 30f,
            (float)PathIterator.SEG_LINETO, 26f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 25f,
            (float)PathIterator.SEG_LINETO, 20f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 23f,
            (float)PathIterator.SEG_LINETO, 23f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 25f,
            (float)PathIterator.SEG_LINETO, 26f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleTopLeftPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 15f, 22f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleTopRightPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 18f, 22f,
            (float)PathIterator.SEG_LINETO, 18f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 23f,
            (float)PathIterator.SEG_LINETO, 15f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleBottomLeftPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 27f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleBottomRightPath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 18f, 24f,
            (float)PathIterator.SEG_LINETO, 18f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 27f,
            (float)PathIterator.SEG_LINETO, 15f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleLeftEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 15f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 25f,
            (float)PathIterator.SEG_LINETO, 12f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 24f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleRightEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 15f, 24f,
            (float)PathIterator.SEG_LINETO, 15f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 24f,
            (float)PathIterator.SEG_LINETO, 18f, 24f,
            (float)PathIterator.SEG_LINETO, 18f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 25f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleTopEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 25f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 16f, 22f,
            (float)PathIterator.SEG_LINETO, 16f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 23f,
            (float)PathIterator.SEG_LINETO, 14f, 22f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] XorPartialHoleBottomEdgePath()
    {
        return new[]
        {
            (float)PathIterator.SEG_MOVETO, 14f, 24f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 16f, 24f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 17f, 23f,
            (float)PathIterator.SEG_LINETO, 17f, 26f,
            (float)PathIterator.SEG_LINETO, 16f, 26f,
            (float)PathIterator.SEG_LINETO, 16f, 27f,
            (float)PathIterator.SEG_LINETO, 14f, 27f,
            (float)PathIterator.SEG_LINETO, 14f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 26f,
            (float)PathIterator.SEG_LINETO, 13f, 23f,
            (float)PathIterator.SEG_CLOSE,
            (float)PathIterator.SEG_MOVETO, 10f, 20f,
            (float)PathIterator.SEG_LINETO, 10f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 30f,
            (float)PathIterator.SEG_LINETO, 22f, 20f,
            (float)PathIterator.SEG_CLOSE
        };
    }

    private static float[] ShapeToArray(Shape shape)
    {
        var values = new List<float>();
        var iterator = shape.getPathIterator();
        var coords = new float[6];
        while (!iterator.isDone())
        {
            int segmentType = iterator.currentSegment(coords);
            values.Add(segmentType);
            int coordinateCount = segmentType switch
            {
                PathIterator.SEG_MOVETO => 2,
                PathIterator.SEG_LINETO => 2,
                PathIterator.SEG_QUADTO => 4,
                PathIterator.SEG_CUBICTO => 6,
                PathIterator.SEG_CLOSE => 0,
                _ => throw new InvalidOperationException("Invalid path segment type.")
            };
            for (int i = 0; i < coordinateCount; i++)
                values.Add(coords[i]);
            iterator.next();
        }
        return values.ToArray();
    }

    private static void AssertPixelsEqual(ByteProcessor expected, ByteProcessor actual)
    {
        TestAssert.Equal(expected.getWidth(), actual.getWidth());
        TestAssert.Equal(expected.getHeight(), actual.getHeight());
        for (int y = 0; y < actual.getHeight(); y++)
        {
            for (int x = 0; x < actual.getWidth(); x++)
            {
                int expectedValue = expected.getPixel(x, y);
                TestAssert.Equal(expectedValue, actual.getPixel(x, y), $"Expected pixel ({x},{y}) to be {expectedValue}.");
            }
        }
    }

    private static void AssertEllipseFeretValues(double[] feret)
    {
        TestAssert.Equal(Roi.FERET_ARRAYSIZE, feret.Length);
        AssertClose(10.0, feret[0]);
        AssertClose(4.0, feret[2]);
        AssertClose(2.0, feret[8]);
        AssertClose(6.0, feret[9]);
        AssertClose(12.0, feret[10]);
        AssertClose(6.0, feret[11]);
        AssertClose(7.0, feret[12]);
        AssertClose(4.0, feret[13]);
        AssertClose(7.0, feret[14]);
        AssertClose(8.0, feret[15]);
    }

    private sealed class IteratorBackedShape : Shape
    {
        private readonly float[] path;
        private readonly Rectangle bounds;

        public IteratorBackedShape(float[] path)
        {
            this.path = path;
            bounds = calculateBounds(path);
        }

        public Rectangle getBounds()
        {
            return bounds;
        }

        public RectangleF getBounds2D()
        {
            return new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }

        public bool contains(double x, double y)
        {
            return false;
        }

        public bool contains(PointF p)
        {
            return false;
        }

        public bool intersects(double x, double y, double w, double h)
        {
            return false;
        }

        public bool intersects(Rectangle2D r)
        {
            return false;
        }

        public bool contains(double x, double y, double w, double h)
        {
            return false;
        }

        public PathIterator getPathIterator()
        {
            return new ArrayPathIterator(path);
        }

        public PathIterator getPathIterator(double flatness)
        {
            return getPathIterator();
        }

        private static Rectangle calculateBounds(float[] path)
        {
            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;
            float[] coords = new float[6];
            var iterator = new ArrayPathIterator(path);
            while (!iterator.isDone())
            {
                int segType = iterator.currentSegment(coords);
                int coordinateCount = SegmentCoordinateCount(segType);
                for (int i = 0; i < coordinateCount; i += 2)
                {
                    minX = Math.Min(minX, coords[i]);
                    minY = Math.Min(minY, coords[i + 1]);
                    maxX = Math.Max(maxX, coords[i]);
                    maxY = Math.Max(maxY, coords[i + 1]);
                }
                iterator.next();
            }
            if (float.IsInfinity(minX))
                return new Rectangle();
            return new Rectangle((int)minX, (int)minY, (int)(maxX - minX), (int)(maxY - minY));
        }
    }

    private sealed class ArrayPathIterator : PathIterator
    {
        private readonly float[] path;
        private int index;

        public ArrayPathIterator(float[] path)
        {
            this.path = path;
        }

        public bool isDone()
        {
            return index >= path.Length;
        }

        public void next()
        {
            if (isDone())
                return;
            int segType = (int)path[index];
            index += 1 + SegmentCoordinateCount(segType);
        }

        public int currentSegment(float[] coords)
        {
            if (isDone())
                throw new InvalidOperationException("path iterator out of bounds");
            int segType = (int)path[index];
            int coordinateCount = SegmentCoordinateCount(segType);
            for (int i = 0; i < coordinateCount; i++)
                coords[i] = path[index + 1 + i];
            return segType;
        }
    }

    private static int SegmentCoordinateCount(int segmentType)
    {
        return segmentType switch
        {
            PathIterator.SEG_MOVETO => 2,
            PathIterator.SEG_LINETO => 2,
            PathIterator.SEG_QUADTO => 4,
            PathIterator.SEG_CUBICTO => 6,
            PathIterator.SEG_CLOSE => 0,
            _ => throw new ArgumentException($"Invalid Segment Type: {segmentType}")
        };
    }
}
