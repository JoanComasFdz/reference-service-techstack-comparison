using PerformanceTester.Cli.Screen;

namespace PerformanceTester.Cli.Ending;

/// <summary>
/// How a command ends: the lines it writes last, and its exit code.
/// </summary>
internal sealed record CommandEnding(IReadOnlyList<ConsoleLine> Lines, ExitCode ExitCode);
