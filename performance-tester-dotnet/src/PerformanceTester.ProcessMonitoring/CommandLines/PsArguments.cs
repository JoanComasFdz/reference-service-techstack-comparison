namespace PerformanceTester.ProcessMonitoring.CommandLines;

/// <summary>
/// Reads a command line from what <c>ps -ww -o args= -p PID</c> prints, on macOS, which has no <c>/proc</c>.
/// </summary>
internal static class PsArguments
{
    /// <summary>The program.</summary>
    public const string FileName = "ps";

    /// <summary>How long <c>ps</c> may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Its arguments: the whole command line (<c>-ww</c>, never truncated) of one process, without a header.</summary>
    public static string Arguments(int processId) => $"-ww -o args= -p {processId}";

    /// <summary>
    /// The arguments on the first line, split at whitespace: <c>ps</c> joins them with spaces, so an argument that holds
    /// a space comes back as several. Empty when nothing was printed.
    /// </summary>
    public static IReadOnlyList<string> Parse(string output)
    {
        var lines = output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
        {
            return [];
        }

        return lines[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
