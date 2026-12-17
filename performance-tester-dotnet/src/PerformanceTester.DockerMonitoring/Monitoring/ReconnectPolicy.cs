using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// How long to wait between reconnection attempts, and when to give up.
/// </summary>
internal static class ReconnectPolicy
{
    /// <summary>The wait before the first reconnection, and after a stream that was working drops.</summary>
    public static TimeSpan InitialBackoff => TimeSpan.FromSeconds(1);

    /// <summary>The longest wait between attempts, before jitter.</summary>
    public static TimeSpan MaxBackoff => TimeSpan.FromSeconds(30);

    /// <summary>The upper bound of the random delay added to each backoff, so monitors don't retry in step.</summary>
    public static TimeSpan MaxJitter => TimeSpan.FromMilliseconds(500);

    // 10 is not negative.
    /// <summary>Failed attempts in a row after which the monitor gives up.</summary>
    public static AttemptCount MaxAttempts { get; } = AttemptCount.Parse(10).OrThrow();

    /// <summary>
    /// Whether another attempt is allowed after <paramref name="failures"/> failed attempts in a row.
    /// </summary>
    public static bool CanRetry(AttemptCount failures) => failures <= MaxAttempts;

    /// <summary>
    /// The backoff after <paramref name="current"/>: doubled, at most <see cref="MaxBackoff"/>, plus
    /// <paramref name="jitter"/>.
    /// </summary>
    public static TimeSpan NextBackoff(TimeSpan current, TimeSpan jitter)
    {
        var doubled = current * 2;
        var capped = doubled < MaxBackoff ? doubled : MaxBackoff;
        return capped + jitter;
    }
}
