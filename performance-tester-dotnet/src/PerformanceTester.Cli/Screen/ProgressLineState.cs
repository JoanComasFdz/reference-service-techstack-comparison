using Dunet;
using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// Where the progress line is: not started yet, active (with the line shown, if any), or stopped for good.
/// </summary>
[Union]
internal partial record ProgressLineState
{
    /// <summary>No test run has started: lines are written as they come.</summary>
    partial record NotStarted;

    /// <summary>A test run is on: <paramref name="Shown"/> is the line at the bottom of the console, if any.</summary>
    partial record Active(Option<string> Shown);

    /// <summary>The test run ended: lines are written as they come, and no progress line is shown again.</summary>
    partial record Stopped;
}
