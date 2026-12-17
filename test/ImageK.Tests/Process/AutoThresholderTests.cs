using ImageK.Process;

namespace ImageK.Tests.Process;

internal static class AutoThresholderTests
{
    [TestCase("AutoThresholder exposes ImageJ threshold methods")]
    public static void GetMethodsIncludesImageJMethods()
    {
        var methods = AutoThresholder.getMethods();

        TestAssert.Equal(17, methods.Length);
        TestAssert.True(methods.Contains("Default"));
        TestAssert.True(methods.Contains("Otsu"));
        TestAssert.True(methods.Contains("Triangle"));
    }

    [TestCase("AutoThresholder default threshold separates a bimodal histogram")]
    public static void DefaultThresholdSeparatesBimodalHistogram()
    {
        var histogram = new int[256];
        histogram[10] = 100;
        histogram[200] = 100;

        var threshold = new AutoThresholder().getThreshold(AutoThresholder.Method.Default, histogram);

        TestAssert.Equal(105, threshold);
    }

    [TestCase("AutoThresholder rejects invalid histogram length")]
    public static void GetThresholdRejectsInvalidHistogramLength()
    {
        TestAssert.Throws<ArgumentException>(() =>
            new AutoThresholder().getThreshold(AutoThresholder.Method.Default, new int[16]));
    }
}
