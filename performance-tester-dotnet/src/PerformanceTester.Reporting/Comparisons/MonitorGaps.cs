namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Whether the monitors behind the ranked figures, the service's process and the machine, sampled the whole measured
/// window (<see cref="MonitoringCoverage"/>). A monitor that stopped on its own (the process exited, the machine couldn't
/// be read) or left a stretch of more than <see cref="MaxGapSeconds"/> without a sample leaves averages and peaks that
/// look complete but cover only part of the run. The RabbitMQ and PostgreSQL monitors aren't checked: the comparison
/// ranks none of their figures, so a gap there leaves the ranking right. A report written before the coverage was
/// recorded has nothing to check.
/// </summary>
internal static class MonitorGaps
{
    /// <summary>
    /// The longest stretch of the measured window a monitor may leave without a sample. The process and system monitors
    /// sample every 500 ms and Docker pushes stats about once a second; a stream that drops once reconnects within
    /// about a second.
    /// </summary>
    public const double MaxGapSeconds = 5;

    /// <summary>
    /// What the service or system monitor missed, one sentence each; nothing when both covered the window.
    /// </summary>
    public static IReadOnlyList<string> DescribeIncomplete(TestReport report)
    {
        if (report.Monitoring is not { } monitoring)
        {
            return [];
        }

        IEnumerable<string>[] gaps =
        [
            DescribeGap("service process", monitoring.Service),
            DescribeGap("system", monitoring.System),
        ];
        return gaps.SelectMany(gap => gap).ToList();
    }

    private static IEnumerable<string> DescribeGap(string monitor, MonitorCoverage coverage)
    {
        var samples = Formatting.FormatCount(coverage.Samples);
        var gap = Formatting.FormatNumber(coverage.LargestGapSeconds, 1);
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
