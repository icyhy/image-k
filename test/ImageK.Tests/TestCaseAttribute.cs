namespace ImageK.Tests;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class TestCaseAttribute : Attribute
{
    public TestCaseAttribute(string name)
    {
        Name = name;
    }

    public string Name { get; }
}
