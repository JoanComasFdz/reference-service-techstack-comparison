namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Whether every monitor sampled the whole measured window (<see cref="MonitoringCoverage"/>). A monitor that stopped on
/// its own (the process exited, the machine or a container couldn't be read) or left a stretch of more than
/// <see cref="MaxGapSeconds"/> without a sample leaves averages and peaks that look complete but cover only part of the
/// run. A report written before the coverage was recorded has nothing to check.
/// </summary>
internal static class MonitorGaps
{
    /// <summary>
    /// The longest stretch of the measured window a monitor may leave without a sample. The process and system monitors
    /// sample every 500 ms and Docker pushes stats about once a second; a stream that drops once reconnects within
    /// about a second.
    /// </summary>
    public const double MaxGapSeconds = 5;

    /// <summary>What each incomplete monitor missed, one sentence each; nothing when every monitor covered the window.</summary>
    public static IReadOnlyList<string> Incomplete(TestReport report)
    {
        if (report.Monitoring is not { } monitoring)
        {
            return [];
        }

        IEnumerable<string>[] gaps =
        [
            Gap("service process", monitoring.Service),
            Gap("system", monitoring.System),
            Gap("RabbitMQ container", monitoring.RabbitMq),
            Gap("PostgreSQL container", monitoring.Postgres),
        ];
        return gaps.SelectMany(gap => gap).ToList();
    }

    private static IEnumerable<string> Gap(string monitor, MonitorCoverage coverage)
    {
        var samples = Formatting.Count(coverage.Samples);
        var gap = Formatting.Number(coverage.LargestGapSeconds, 1);
        if (coverage.StopReason is { } reason)
        {
            yield return $"{monitor} monitoring stopped early ({reason}), after {samples} samples; longest gap {gap} s";
        }
        else if (coverage.LargestGapSeconds > MaxGapSeconds)
        {
            yield return $"{monitor} monitoring took no sample for {gap} s ({samples} samples)";
        }
    }
}
