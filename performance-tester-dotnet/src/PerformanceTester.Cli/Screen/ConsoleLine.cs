namespace PerformanceTester.Cli.Screen;

/// <summary>
/// One line the CLI writes to the console, in pieces that may have their own colour (a table row's label is grey, its
/// value isn't). Built by <see cref="ConsoleLines"/>; written by <see cref="ConsoleScreen"/>.
/// </summary>
internal sealed record ConsoleLine(IReadOnlyList<ConsoleText> Parts);
