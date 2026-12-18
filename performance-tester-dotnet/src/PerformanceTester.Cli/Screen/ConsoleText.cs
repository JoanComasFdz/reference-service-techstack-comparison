using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// A piece of a console line: its text, and the colour it is written in (none: the terminal's own).
/// </summary>
internal sealed record ConsoleText(string Text, Option<ConsoleColor> Color);
