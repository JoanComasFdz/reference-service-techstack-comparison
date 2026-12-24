using PerformanceTester.Cli.Screen;

namespace PerformanceTester.Cli.Tests;

/// <summary>
/// What a console line or a screen action shows, as text: records holding lists compare their lists by reference, so
/// tests compare this instead.
/// </summary>
internal static class Shown
{
    /// <summary>The line's text, each coloured part in brackets with its colour: <c>{Green:[OK] done}</c>.</summary>
    public static string ReadText(ConsoleLine line)
    {
        var parts = line.Parts.Select(part => part.Color.Match(
            color => $"{{{color.Value}:{part.Text}}}",
            none => part.Text));
        return string.Concat(parts);
    }

    public static IReadOnlyList<string> ReadTexts(IEnumerable<ConsoleLine> lines) => [.. lines.Select(ReadText)];

    /// <summary><c>erase</c>, or <c>write: text</c>.</summary>
    public static IReadOnlyList<string> DescribeActions(IEnumerable<ScreenAction> actions) =>
        [.. actions.Select(action => action.Match(erase => "erase", write => $"write: {ReadText(write.Line)}"))];
}
