using Dunet;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// What the CLI asks of the console: lines to write, a log line, or a change to the progress line kept at the bottom.
/// </summary>
[Union]
internal partial record ScreenCommand
{
    /// <summary>The command's own lines (a heading, a table, an <c>[OK]</c> line).</summary>
    partial record Print(IReadOnlyList<ConsoleLine> Lines);

    /// <summary>A log line, already formatted by the log's template.</summary>
    partial record Log(string Message);

    /// <summary>A test run starts: from now on a progress line may be shown.</summary>
    partial record StartProgress;

    /// <summary>Shows <paramref name="Line"/> as the progress line, replacing the one shown.</summary>
    partial record ShowProgress(string Line);

    /// <summary>Removes the progress line, if one is shown.</summary>
    partial record HideProgress;

    /// <summary>The test run ended: the progress line goes, and no other is shown.</summary>
    partial record StopProgress;
}
