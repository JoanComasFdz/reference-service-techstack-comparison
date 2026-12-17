namespace PerformanceTester.Infrastructure.ProcessFinding;

/// <summary>
/// What a command printed, and how it exited.
/// </summary>
/// <param name="ExitCode">The command's exit code; 0 means success.</param>
/// <param name="StandardOutput">Everything it wrote to standard output.</param>
internal sealed record CommandOutput(int ExitCode, string StandardOutput);
