using System.Globalization;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.Cli.Logging;

/// <summary>What the CLI shows when its log couldn't be written. Pure.</summary>
internal static class IncompleteLog
{
    /// <summary>
    /// The warning for the first <paramref name="failure"/>, as Serilog's <c>SelfLog</c> or closing the log reported
    /// it: one line, on its own.
    /// </summary>
    public static IReadOnlyList<ConsoleLine> Describe(string failure)
    {
        var reason = ReadReason(failure);
        var warning = ConsoleLines.FormatWarning($"The log file couldn't be written, so the log is incomplete: {reason}");
        return [ConsoleLines.Blank, warning];
    }

    /// <summary>
    /// The first line of <paramref name="failure"/>, without the time <c>SelfLog</c> puts in front: the rest is a
    /// stack trace.
    /// </summary>
    public static string ReadReason(string failure)
    {
        var firstLine = failure.Split('\n', 2)[0];
        var parts = firstLine.Split(' ', 2);
        var startsWithTime = parts.Length == 2
            && DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _);
        var reason = startsWithTime ? parts[1] : firstLine;
        return ControlCharacters.Clean(reason);
    }
}
