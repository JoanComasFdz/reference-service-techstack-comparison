using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.ValueObjects;

/// <summary>
/// One line of text: it holds no line break, so a file written line by line has exactly the lines it was given.
/// </summary>
public sealed record Line
{
    private Line(string value) => Value = value;

    /// <summary>The line's text, without a line break.</summary>
    public string Value { get; }

    /// <summary><paramref name="text"/> as a line; a failure when it holds a line break.</summary>
    public static Result<Line, string> Parse(string text)
    {
        if (text.Contains('\n') || text.Contains('\r'))
        {
            return new Result<Line, string>.Failure($"A line can't hold a line break: \"{text}\"");
        }

        var line = new Line(text);
        return new Result<Line, string>.Success(line);
    }

    public override string ToString() => Value;
}
