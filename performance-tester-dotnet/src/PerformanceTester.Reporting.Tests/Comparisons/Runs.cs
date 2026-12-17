using PerformanceTester.Functional;
using PerformanceTester.Reporting.Tests.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.Tests.Comparisons;

/// <summary>
/// Reports to compare: the report with samples, under another service's name, runtime and CPU.
/// </summary>
internal static class Runs
{
    public static TestReport Of(string service, double runtime, double cpu)
    {
        var report = Reports.WithSamples();
        var process = report.MonitoredProcess with { Name = service };
        IReadOnlyList<ProcessResourceSample> samples = [.. report.ProcessResourceSamples.Select(sample => sample with { CpuPercent = cpu })];
        return report with { MonitoredProcess = process, TotalRuntimeSeconds = runtime, ProcessResourceSamples = samples };
    }

    /// <summary><paramref name="reports"/> as the reports to compare.</summary>
    public static ReportsToCompare ToCompare(params TestReport[] reports) =>
        // Every test passes at least one report.
        ReportsToCompare.Parse(reports).OrThrow();
}
