using System.Globalization;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Progress;

/// <summary>
/// The progress line a test run shows while it waits: the events consumed during the event test, the time and the
/// requests during the API test. Pure.
/// </summary>
/// <remarks>
/// A line is shown only while there is something to wait for: neither at zero nor once the count reaches its total,
/// when the phase is about to complete. Any start, completion or failure of those two phases removes it; the other
/// phases leave it as it is.
/// </remarks>
internal static class ProgressBar
{
    private const int Width = 20;
    private const char Filled = '\u2588';  // █
    private const char Empty = '\u2591';   // ░

    private static readonly Option<ScreenCommand> NoChange = new Option<ScreenCommand>.None();
    private static readonly ScreenCommand HideCommand = new ScreenCommand.HideProgress();
    private static readonly Option<ScreenCommand> Hide = new Option<ScreenCommand>.Some(HideCommand);

    /// <summary>What <paramref name="progress"/> does to the progress line: show a line, hide it, or nothing.</summary>
    public static Option<ScreenCommand> Render(TestRunProgress progress) =>
        progress.Match(
            started => RenderPhase(started.Phase),
            consumed => RenderEvents(consumed.Received.Value, consumed.Expected.Value),
            counted => RenderRequests(counted.Elapsed.TotalSeconds, counted.Duration.TotalSeconds, counted.Requests),
            completed => RenderPhase(completed.Phase),
            failed => RenderPhase(failed.Phase));

    /// <summary>
    /// <c>  Event Processing: ██████░░░░░░░░░░░░░░  3,000/10,000 events</c>, in the invariant culture.
    /// </summary>
    public static string FormatEventLine(int received, int expected)
    {
        var counts = string.Create(CultureInfo.InvariantCulture, $"{received:N0}/{expected:N0} events");
        return FormatLine("Event Processing", received, expected, counts);
    }

    /// <summary>
    /// <c>  API Testing: ██████████░░░░░░░░░░  15.0/30.0s (1523 req)</c>, in the invariant culture.
    /// </summary>
    public static string FormatRequestLine(double elapsedSeconds, double durationSeconds, int requests)
    {
        var counts = string.Create(CultureInfo.InvariantCulture, $"{elapsedSeconds:F1}/{durationSeconds:F1}s ({requests} req)");
        return FormatLine("API Testing", elapsedSeconds, durationSeconds, counts);
    }

    /// <summary>
    /// The bar: <see cref="Width"/> characters, the share of <paramref name="current"/> in <paramref name="total"/>
    /// filled (at most all of them; none when the total isn't positive).
    /// </summary>
    public static string DrawBar(double current, double total)
    {
        var percent = total > 0 ? Math.Min(100, current / total * 100) : 0;
        var filled = (int)Math.Round(percent / 100 * Width);
        var filledPart = new string(Filled, filled);
        var emptyPart = new string(Empty, Width - filled);
        return filledPart + emptyPart;
    }

    private static Option<ScreenCommand> RenderPhase(TestPhase phase)
    {
        return phase is TestPhase.EventTest or TestPhase.ApiTest or TestPhase.WriteApiTest ? Hide : NoChange;
    }

    private static Option<ScreenCommand> RenderEvents(int received, int expected)
    {
        if (!IsWaiting(received, expected))
        {
            return Hide;
        }

        var line = FormatEventLine(received, expected);
        return Show(line);
    }

    private static Option<ScreenCommand> RenderRequests(double elapsedSeconds, double durationSeconds, int requests)
    {
        if (!IsWaiting(elapsedSeconds, durationSeconds))
        {
            return Hide;
        }

        var line = FormatRequestLine(elapsedSeconds, durationSeconds, requests);
        return Show(line);
    }

    private static bool IsWaiting(double current, double total) => current > 0 && !(total > 0 && current >= total);

    private static Option<ScreenCommand> Show(string line)
    {
        var show = new ScreenCommand.ShowProgress(line);
        return new Option<ScreenCommand>.Some(show);
    }

    // A total that isn't positive shows the phase's name only.
    private static string FormatLine(string phase, double current, double total, string counts)
    {
        if (total <= 0)
        {
            return $"  {phase}: ";
        }

        var bar = DrawBar(current, total);
        return $"  {phase}: {bar}  {counts}";
    }
}
