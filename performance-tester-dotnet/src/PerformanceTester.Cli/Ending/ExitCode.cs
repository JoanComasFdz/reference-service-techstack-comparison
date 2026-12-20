namespace PerformanceTester.Cli.Ending;

/// <summary>
/// How the CLI ends, as the shell sees it.
/// </summary>
internal enum ExitCode
{
    /// <summary>The command did what it was asked.</summary>
    Success = 0,

    /// <summary>
    /// The input or the configuration was rejected, or the comparison couldn't read the reports or write its file.
    /// </summary>
    Error = 1,

    /// <summary>A phase of the performance test failed.</summary>
    TestFailed = 3,

    /// <summary>
    /// Every phase ran and the reports were saved, but an API load test (read or write) was aborted after too many
    /// consecutive failed requests: its numbers are partial.
    /// </summary>
    Partial = 4,

    /// <summary>The user pressed Ctrl+C (the shell's code for SIGINT).</summary>
    Cancelled = 130,
}
