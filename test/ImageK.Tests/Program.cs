using System.Reflection;

namespace ImageK.Tests;

internal static class Program
{
    private static int Main()
    {
        var tests = Assembly.GetExecutingAssembly()
            .GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Select(method => new { Method = method, Attribute = method.GetCustomAttribute<TestCaseAttribute>() })
            .Where(test => test.Attribute != null)
            .OrderBy(test => test.Method.DeclaringType?.FullName)
            .ThenBy(test => test.Attribute!.Name)
            .Select(test => (test.Attribute!.Name, Run: (Action)(() => test.Method.Invoke(null, null))))
            .ToArray();

        var passed = 0;
        var failures = new List<string>();

        foreach (var test in tests)
        {
            try
            {
                test.Run();
                passed++;
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception ex)
            {
                var failure = ex is TargetInvocationException { InnerException: not null }
                    ? ex.InnerException
                    : ex;
                failures.Add($"{test.Name}: {failure.GetType().Name}: {failure.Message}");
                Console.WriteLine($"FAIL {test.Name}");
                Console.WriteLine($"     {failure.GetType().Name}: {failure.Message}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"{passed}/{tests.Length} tests passed");

        if (failures.Count == 0)
            return 0;

        Console.WriteLine("Failures:");
        foreach (var failure in failures)
            Console.WriteLine($"- {failure}");
        return 1;
    }
}
