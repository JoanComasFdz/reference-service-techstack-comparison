using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.SystemMonitoring.ValueObjects;

/// <summary>
/// The share of the system's memory in use, in percent. Never negative.
/// </summary>
public sealed record MemoryPercent : NonNegative<double, MemoryPercent>
{
    private MemoryPercent(double value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<MemoryPercent, string> Parse(double value) => Parse(value, "Memory percent", v => new MemoryPercent(v));
}
