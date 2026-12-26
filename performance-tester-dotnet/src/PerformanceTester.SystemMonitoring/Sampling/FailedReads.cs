using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.SystemMonitoring.Sampling;

/// <summary>
/// How many reads in a row couldn't read the system. Never negative.
/// </summary>
internal sealed record FailedReads : NonNegative<int, FailedReads>
{
    private FailedReads(int value) : base(value) { }

    /// <summary>The last read worked.</summary>
    public static FailedReads None { get; } = new(0);

    /// <summary>
    /// How many failed reads in a row stop monitoring. One or two are a blip (a stray error line, a slow query): the
    /// next read covers the longer interval. Three are an outage.
    /// </summary>
    public static FailedReads Limit { get; } = new(3);

    /// <summary>
    /// The count after one more failed read. Can't fail: one more than a valid count is a valid count.
    /// </summary>
    public FailedReads Next() => new(Value + 1);
}
