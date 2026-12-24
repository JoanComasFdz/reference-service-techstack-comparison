using System.Globalization;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Reporting;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The table of what a test run measured. Pure.
/// </summary>
internal static class ResultsTable
{
    /// <summary>
    /// The service, the throughputs, the API's requests and the process's peak resources, in groups separated by an
    /// empty line; numbers in the invariant culture. Without process samples, the resources are 0.
    /// </summary>
    public static IReadOnlyList<ConsoleLine> FormatRows(TestReport report)
    {
        var samples = report.ProcessResourceSamples;
        var peakCpu = samples.Count > 0 ? samples.Max(s => s.CpuPercent) : 0.0;
        var peakMemory = samples.Count > 0 ? samples.Max(s => s.MemoryRssMb) : 0.0;
        var avgThreads = samples.Count > 0 ? samples.Average(s => s.Threads) : 0.0;
        var results = report.Results;
        var invariant = CultureInfo.InvariantCulture;
        var processId = report.MonitoredProcess.Pid.ToString(invariant);
        var totalDuration = string.Create(invariant, $"{report.TotalRuntimeSeconds:F1}s");
        var publish = string.Create(invariant, $"{results.Phase1Publish.ThroughputEventsPerSec:F1} events/sec");
        var consume = string.Create(invariant, $"{results.Phase2Consume.ThroughputEventsPerSec:F1} events/sec");
        var api = string.Create(invariant, $"{results.Phase3Api.ThroughputCallsPerSec:F1} req/sec");
        var totalRequests = results.Phase3Api.TotalRequests.ToString("N0", invariant);
        var successRate = string.Create(invariant, $"{results.Phase3Api.SuccessPercentage:F1}%");
        var writeApi = results.Phase4WriteApi;
        var writeThroughput = writeApi is null ? "-" : string.Create(invariant, $"{writeApi.ThroughputCallsPerSec:F1} req/sec");
        var writeRequests = writeApi is null ? "-" : writeApi.TotalRequests.ToString("N0", invariant);
        var writeSuccessRate = writeApi is null ? "-" : string.Create(invariant, $"{writeApi.SuccessPercentage:F1}%");
        var cpu = string.Create(invariant, $"{peakCpu:F1}%");
        var memory = string.Create(invariant, $"{peakMemory:F1} MB");
        var threads = avgThreads.ToString("F0", invariant);
        return
        [
            ConsoleLines.FormatRow("Service", report.MonitoredProcess.Name),
            ConsoleLines.FormatRow("Process ID", processId),
            ConsoleLines.FormatRow("Total Duration", totalDuration),
            ConsoleLines.Blank,
            ConsoleLines.FormatRow("Publish Throughput", publish),
            ConsoleLines.FormatRow("Consume Throughput", consume),
            ConsoleLines.Blank,
            ConsoleLines.FormatRow("API Throughput", api),
            ConsoleLines.FormatRow("Total Requests", totalRequests),
            ConsoleLines.FormatRow("Success Rate", successRate),
            ConsoleLines.Blank,
            ConsoleLines.FormatRow("Write Throughput", writeThroughput),
            ConsoleLines.FormatRow("Write Requests", writeRequests),
            ConsoleLines.FormatRow("Write Success Rate", writeSuccessRate),
            ConsoleLines.Blank,
            ConsoleLines.FormatRow("Peak CPU", cpu),
            ConsoleLines.FormatRow("Peak Memory", memory),
            ConsoleLines.FormatRow("Avg Threads", threads),
        ];
    }
}
