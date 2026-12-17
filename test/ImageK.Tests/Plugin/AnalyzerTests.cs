using ImageK;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Filter;
using ImageK.Process;

namespace ImageK.Tests.Plugin;

internal static class AnalyzerTests
{
    [TestCase("Analyzer measure writes area mean min max and rectangle bounds")]
    public static void MeasureWritesAreaMeanMinMaxAndRectangleBounds()
    {
        var pixels = new byte[] { 1, 2, 3, 4, 5, 6 };
        var imp = new ImagePlus("sample", new ByteProcessor(3, 2, pixels));
        imp.setRoi(new Roi(1, 0, 2, 2), false);
        var table = new ResultsTable();
        var analyzer = new Analyzer(imp, Measurements.AREA | Measurements.MEAN | Measurements.MIN_MAX | Measurements.RECT, table);

        analyzer.measure();

        TestAssert.Equal(1, table.size());
        TestAssert.Equal(4.0, table.getValue("Area", 0));
        TestAssert.Equal(4.0, table.getValue("Mean", 0));
        TestAssert.Equal(2.0, table.getValue("Min", 0));
        TestAssert.Equal(6.0, table.getValue("Max", 0));
        TestAssert.Equal(1.0, table.getValue("BX", 0));
        TestAssert.Equal(0.0, table.getValue("BY", 0));
        TestAssert.Equal(2.0, table.getValue("Width", 0));
        TestAssert.Equal(2.0, table.getValue("Height", 0));
    }

    [TestCase("Analyzer setMeasurements controls default analyzer options")]
    public static void SetMeasurementsControlsDefaultAnalyzerOptions()
    {
        int originalMeasurements = Analyzer.getMeasurements();
        try
        {
            var pixels = new byte[] { 10, 20, 30, 40 };
            var imp = new ImagePlus("sample", new ByteProcessor(2, 2, pixels));
            var table = new ResultsTable();

            Analyzer.setMeasurements(Measurements.AREA | Measurements.MEAN);
            new Analyzer(imp, table).measure();

            TestAssert.Equal(1, table.size());
            TestAssert.Equal(4.0, table.getValue("Area", 0));
            TestAssert.Equal(25.0, table.getValue("Mean", 0));
            TestAssert.True(!table.columnExists("Min"));
            TestAssert.True(!table.columnExists("Max"));
        }
        finally
        {
            Analyzer.setMeasurements(originalMeasurements);
        }
    }
}
