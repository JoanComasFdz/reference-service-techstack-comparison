using System.Globalization;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The table of settings a test run shows before it starts. Pure.
/// </summary>
internal static class ConfigurationTable
{
    /// <summary>One row per setting, numbers in the invariant culture.</summary>
    public static IReadOnlyList<ConsoleLine> Rows(TestConfiguration config)
    {
        var invariant = CultureInfo.InvariantCulture;
        var events = config.EventCount.Value.ToString("N0", invariant);
        var apiDuration = DurationText.Format(config.ApiDuration.Value);
        var apiWorkers = config.ApiWorkers.Value.ToString(invariant);
        var port = config.ServicePort.Value.ToString(invariant);
        var warmupEvents = config.WarmupEventCount.Value.ToString("N0", invariant);
        var warmupApiCalls = config.WarmupApiCallCount.Value.ToString("N0", invariant);
        var warmupMode = config.WarmupMode is WarmupMode.Fixed ? "Fixed (runs to its limits)" : "Until steady (counts are limits)";
        var inactivityTimeout = DurationText.Format(config.InactivityTimeout.Value);
        return
        [
            ConsoleLines.Row("Events", events),
            ConsoleLines.Row("API Duration", apiDuration),
            ConsoleLines.Row("API Workers", apiWorkers),
            ConsoleLines.Row("Port", port),
            ConsoleLines.Row("Database", config.DatabaseName.Value),
            ConsoleLines.Row("Results Folder", config.ResultsFolder.Value),
            ConsoleLines.Row("Warmup Events", warmupEvents),
            ConsoleLines.Row("Warmup API Calls", warmupApiCalls),
            ConsoleLines.Row("Warmup Mode", warmupMode),
            ConsoleLines.Row("Inactivity Timeout", inactivityTimeout),
        ];
    }
}
