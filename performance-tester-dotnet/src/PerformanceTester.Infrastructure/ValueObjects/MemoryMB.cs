using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for memory usage in megabytes (>= 0).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring, SystemMonitoring).
/// </summary>
public sealed record MemoryMB : NonNegative<double, MemoryMB>
{
    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    private MemoryMB(double value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is negative.</summary>
    public static Result<MemoryMB, string> Parse(double value) => Parse(value, "Memory MB", v => new MemoryMB(v));

    /// <summary>
    /// Parses <paramref name="bytes"/> into megabytes (MiB), rounded to two decimals: the one conversion of every
    /// monitor, so the service's memory and the containers' compare in the report. Fails when it is negative.
    /// </summary>
    public static Result<MemoryMB, string> ParseBytes(double bytes)
    {
        var megabytes = Math.Round(bytes / BytesPerMegabyte, 2);
        return Parse(megabytes);
    }
}
