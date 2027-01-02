using System.Text.RegularExpressions;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// The production files that read the system clock (<c>DateTime.Now</c>/<c>UtcNow</c>,
/// <c>DateTimeOffset.Now</c>/<c>UtcNow</c>) without being allowed to. Measurements read
/// <c>Infrastructure/Time/RunClock</c>, which a system clock step can't move, so a duration or a rate is always the
/// time that passed. Only labels may read the system clock, and only the clock itself starts a <c>Stopwatch</c>: a
/// duration is the difference of two <c>RunClock</c> readings, so every measurement reads one clock.
/// </summary>
internal static partial class WallClockReads
{
    /// <summary>The files that read the system clock for a label, never for a duration, and the clock itself.</summary>
    public static readonly IReadOnlyList<string> Allowed =
    [
        // The clock: reads the wall time once, then moves it with Stopwatch.
        "PerformanceTester.Infrastructure/Time/RunClock.cs",
        // The `{{now}}` of an event's or a warmup call's body: content, never measured.
        "PerformanceTester.ApiLoadTesting/ApiWarmup.cs",
        "PerformanceTester.EventPublishing/PublisherConnection.cs",
        // When the comparison was generated: a label.
        "PerformanceTester.Reporting/ComparisonReportGenerator.cs",
    ];

    private static readonly string[] SkippedProjectSuffixes = [".Tests", ".IntegrationTests", ".E2E", ".Analyzers", ".IntegrationTesting", ".Testing"];

    /// <summary>The production files in <paramref name="files"/> that read the system clock and aren't <see cref="Allowed"/>.</summary>
    /// <param name="files">Each file's path relative to <c>src/</c>, with '/', and its text.</param>
    public static IReadOnlyList<string> FindUnexpected(IReadOnlyList<(string Path, string Text)> files) =>
        files
            .Where(file => IsProduction(file.Path))
            .Where(file => !Allowed.Contains(file.Path))
            .Where(file => SystemClock().IsMatch(file.Text))
            .Select(file => file.Path)
            .ToList();

    /// <summary>The clock itself, the one production file that may use <c>Stopwatch</c>.</summary>
    public const string Clock = "PerformanceTester.Infrastructure/Time/RunClock.cs";

    /// <summary>The production files in <paramref name="files"/> other than <see cref="Clock"/> that use <c>Stopwatch</c>.</summary>
    /// <param name="files">Each file's path relative to <c>src/</c>, with '/', and its text.</param>
    public static IReadOnlyList<string> FindUnexpectedStopwatches(IReadOnlyList<(string Path, string Text)> files) =>
        files
            .Where(file => IsProduction(file.Path))
            .Where(file => file.Path != Clock)
            .Where(file => StopwatchUse().IsMatch(file.Text))
            .Select(file => file.Path)
            .ToList();

    private static bool IsProduction(string path)
    {
        var project = path[..path.IndexOf('/')];
        return !SkippedProjectSuffixes.Any(suffix => project.EndsWith(suffix, StringComparison.Ordinal));
    }

    [GeneratedRegex(@"\bDateTime(Offset)?\.(Utc)?Now\b")]
    private static partial Regex SystemClock();

    [GeneratedRegex(@"\bStopwatch\.(StartNew|GetTimestamp|GetElapsedTime)\b")]
    private static partial Regex StopwatchUse();
}
