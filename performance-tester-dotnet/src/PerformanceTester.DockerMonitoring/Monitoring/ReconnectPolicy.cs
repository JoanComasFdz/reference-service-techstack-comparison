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

    /// <summary>The longest wait between attempts.</summary>
    public static TimeSpan MaxBackoff => TimeSpan.FromSeconds(30);

    // 10 is not negative.
    /// <summary>Failed attempts in a row after which the monitor gives up.</summary>
    public static AttemptCount MaxAttempts { get; } = AttemptCount.Parse(10).OrThrow();

    /// <summary>
    /// Whether another attempt is allowed after <paramref name="failures"/> failed attempts in a row.
    /// </summary>
    public static bool CanRetry(AttemptCount failures) => failures <= MaxAttempts;

    /// <summary>
    /// The backoff after <paramref name="current"/>: doubled, at most <see cref="MaxBackoff"/>.
    /// </summary>
    public static TimeSpan CalculateNextBackoff(TimeSpan current)
    {
        var doubled = current * 2;
        return doubled < MaxBackoff ? doubled : MaxBackoff;
    }
}
