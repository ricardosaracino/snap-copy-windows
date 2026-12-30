global using static TestAssertions;
using System;
using System.Threading;
using System.Threading.Tasks;

internal static class TestAssertions
{
    private static int passed;

    internal static void Check(bool condition, string description)
    {
        // An assertion in a fake HTTP response must never count as an expected app exception.
        if (!condition) throw new Exception(description);
        Interlocked.Increment(ref passed);
        Console.WriteLine("PASS: " + description);
    }

    internal static async Task RejectsAsync<TException>(Func<Task> action, string description)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException)
        {
            Check(true, description);
            return;
        }
        throw new Exception($"Expected {typeof(TException).Name} for {description}");
    }

    internal static void Summary(string suite) => Console.WriteLine($"Passed {passed} {suite} checks.");
}
