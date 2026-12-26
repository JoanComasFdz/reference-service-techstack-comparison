using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.ValueObjects;

/// <summary>
/// How many threads a process runs. Never negative.
/// </summary>
public sealed record ThreadCount : NonNegative<int, ThreadCount>
{
    private ThreadCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<ThreadCount, string> Parse(int value) => Parse(value, "Thread count", v => new ThreadCount(v));
}
