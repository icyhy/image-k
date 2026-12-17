using ImageK.Measure;

namespace ImageK.Tests.Measure;

internal static class ResultsTableTests
{
    [TestCase("ResultsTable addValue creates first row and stores numeric values by heading")]
    public static void AddValueCreatesFirstRowAndStoresNumericValuesByHeading()
    {
        var table = new ResultsTable();

        table.addValue("Area", 12.5);
        table.incrementCounter();
        table.addValue("Area", 7.0);
        table.addValue("Mean", 3.25);

        TestAssert.Equal(2, table.size());
        TestAssert.Equal(2, table.getCounter());
        TestAssert.Equal(12.5, table.getValue("Area", 0));
        TestAssert.Equal(7.0, table.getValue("Area", 1));
        TestAssert.Equal(3.25, table.getValue("Mean", 1));
    }

    [TestCase("ResultsTable addValue stores string columns and exposes string values")]
    public static void AddValueStoresStringColumnsAndExposesStringValues()
    {
        var table = new ResultsTable();

        table.addValue("LabelText", "first");
        table.incrementCounter();
        table.addValue("LabelText", "second");

        TestAssert.Equal(2, table.size());
        TestAssert.Equal("first", table.getStringValue("LabelText", 0));
        TestAssert.Equal("second", table.getStringValue("LabelText", 1));
    }

    [TestCase("ResultsTable formats headings and rows using tab delimiter and precision")]
    public static void FormatsHeadingsAndRowsUsingTabDelimiterAndPrecision()
    {
        var table = new ResultsTable();
        table.setPrecision(2);

        table.addValue("Area", 12.0);
        table.addValue("Mean", 3.14159);
        table.addValue("Name", "cell");

        TestAssert.Equal("Area\tMean\tName", table.getColumnHeadings());
        TestAssert.Equal("12\t3.14\tcell", table.getRowAsString(0));
    }

    [TestCase("ResultsTable reset clears rows headings and string column state")]
    public static void ResetClearsRowsHeadingsAndStringColumnState()
    {
        var table = new ResultsTable();
        table.addValue("Name", "cell");
        table.addValue("Area", 4.0);

        table.reset();
        table.addValue("Area", 9.0);

        TestAssert.Equal(1, table.size());
        TestAssert.Equal("Area", table.getColumnHeadings());
        TestAssert.Equal("9", table.getRowAsString(0));
        TestAssert.Throws<ArgumentException>(() => table.getStringValue("Name", 0));
    }

    [TestCase("ResultsTable setValue pads string columns for existing later rows")]
    public static void SetValuePadsStringColumnsForExistingLaterRows()
    {
        var table = new ResultsTable();
        table.setNaNEmptyCells(true);
        table.incrementCounter();
        table.incrementCounter();

        table.setValue("Name", 1, "later");

        TestAssert.Equal("", table.getStringValue("Name", 0));
        TestAssert.Equal("later", table.getStringValue("Name", 1));
        TestAssert.Equal("", table.getRowAsString(0));
        TestAssert.Equal("later", table.getRowAsString(1));
    }
}
