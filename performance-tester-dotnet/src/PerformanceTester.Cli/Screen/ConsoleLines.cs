using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Screen;

/// <summary>
/// The kinds of line the CLI writes, each with its prefix and colour. Pure.
/// </summary>
internal static class ConsoleLines
{
    private const int LabelWidth = 20;

    private static readonly Option<ConsoleColor> NoColor = new Option<ConsoleColor>.None();

    /// <summary>An empty line.</summary>
    public static ConsoleLine Blank { get; } = Plain(string.Empty);

    /// <summary><paramref name="text"/> as it is, in the terminal's colour.</summary>
    public static ConsoleLine Plain(string text)
    {
        var part = new ConsoleText(text, NoColor);
        IReadOnlyList<ConsoleText> parts = [part];
        return new ConsoleLine(parts);
    }

    /// <summary>A section's title, <c>=== title ===</c> in cyan, after an empty line.</summary>
    public static IReadOnlyList<ConsoleLine> Heading(string title)
    {
        var heading = Colored($"=== {title} ===", ConsoleColor.Cyan);
        return [Blank, heading];
    }

    /// <summary>A detail, indented by two spaces.</summary>
    public static ConsoleLine Info(string message) => Plain($"  {message}");

    /// <summary><c>[OK] message</c> in green.</summary>
    public static ConsoleLine Success(string message) => Colored($"[OK] {message}", ConsoleColor.Green);

    /// <summary><c>[WARN] message</c> in yellow.</summary>
    public static ConsoleLine Warning(string message) => Colored($"[WARN] {message}", ConsoleColor.Yellow);

    /// <summary><c>[ERROR] message</c> in red.</summary>
    public static ConsoleLine Error(string message) => Colored($"[ERROR] {message}", ConsoleColor.Red);

    /// <summary>
    /// A table row: the label indented by two spaces and padded to 20 characters, in dark grey, then the value. An empty
    /// label is an empty line, which separates groups of rows.
    /// </summary>
    public static ConsoleLine FormatRow(string label, string value)
    {
        if (label.Length == 0)
        {
            return Blank;
        }

        var color = new Option<ConsoleColor>.Some(ConsoleColor.DarkGray);
        var shownLabel = new ConsoleText($"  {label,-LabelWidth}", color);
        var shownValue = new ConsoleText(value, NoColor);
        IReadOnlyList<ConsoleText> parts = [shownLabel, shownValue];
        return new ConsoleLine(parts);
    }

    private static ConsoleLine Colored(string text, ConsoleColor color)
    {
        var some = new Option<ConsoleColor>.Some(color);
        var part = new ConsoleText(text, some);
        IReadOnlyList<ConsoleText> parts = [part];
        return new ConsoleLine(parts);
    }
}
