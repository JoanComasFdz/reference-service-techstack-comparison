using System.Globalization;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The table of settings a test run shows before it starts. Pure.
/// </summary>
internal static class ConfigurationTable
{
    /// <summary>One row per setting, numbers in the invariant culture.</summary>
    public static IReadOnlyList<ConsoleLine> FormatRows(TestConfiguration config)
    {
        var invariant = CultureInfo.InvariantCulture;
        var events = config.EventCount.Value.ToString("N0", invariant);
        var apiDuration = DurationText.Format(config.Api.Duration);
        var apiWorkers = config.Api.Workers.ToString(invariant);
        var port = config.ServicePort.Value.ToString(invariant);
        var warmupEvents = config.WarmupEventCount.Value.ToString("N0", invariant);
        var warmupApiCalls = config.WarmupApiCallCount.Value.ToString("N0", invariant);
        var warmupMode = config.WarmupMode is WarmupMode.Fixed ? "Fixed (runs to its limits)" : "Until steady (counts are limits)";
        var inactivityTimeout = DurationText.Format(config.InactivityTimeout.Value);
        return
        [
            ConsoleLines.FormatRow("Events", events),
            ConsoleLines.FormatRow("API Duration", apiDuration),
            ConsoleLines.FormatRow("API Workers", apiWorkers),
            ConsoleLines.FormatRow("Port", port),
            ConsoleLines.FormatRow("Database", config.DatabaseName.Value),
            ConsoleLines.FormatRow("Results Folder", config.ResultsFolder.Value),
            ConsoleLines.FormatRow("Warmup Events", warmupEvents),
            ConsoleLines.FormatRow("Warmup API Calls", warmupApiCalls),
            ConsoleLines.FormatRow("Warmup Mode", warmupMode),
            ConsoleLines.FormatRow("Inactivity Timeout", inactivityTimeout),
        ];
    }
}
