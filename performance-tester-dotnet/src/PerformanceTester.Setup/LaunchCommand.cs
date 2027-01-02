using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// One command the launch runs: a build step, or the service's start. Its arguments are passed as they are, one by one,
/// with no shell in between.
/// </summary>
/// <param name="Command">The program, found on the <c>PATH</c> or relative to <paramref name="Folder"/>.</param>
/// <param name="Arguments">Its arguments.</param>
/// <param name="Folder">The folder it runs in.</param>
public sealed record LaunchCommand(CommandName Command, IReadOnlyList<string> Arguments, WorkingFolder Folder);
