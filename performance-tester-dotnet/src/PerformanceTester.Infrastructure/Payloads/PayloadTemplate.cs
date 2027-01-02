using System.Globalization;
using System.Text.RegularExpressions;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Payloads;

/// <summary>
/// The body of the messages a test sends, as text with placeholders filled in for each message: <c>{{id}}</c>,
/// <c>{{seq}}</c>, <c>{{now}}</c>, <c>{{pick:a,b,c}}</c> and <c>{{cycle:999}}</c> (<see cref="TemplatePart"/>).
/// Everything else is sent as it is; a placeholder's value is not escaped, so one inside a JSON string must not need
/// escaping.
/// </summary>
/// <remarks>
/// The event publisher renders it in C# (<see cref="Render"/>); the API load test renders the same <see cref="Parts"/>
/// in the k6 script it generates, with the same rules, so a part added here is added there too.
/// </remarks>
public sealed partial record PayloadTemplate
{
    private const string Known = "{{id}}, {{seq}}, {{now}}, {{pick:a,b}}, {{cycle:n}}";

    private static readonly Result<TemplatePart, string> IdPart = new Result<TemplatePart, string>.Success(TemplatePart.IdValue);

    private static readonly Result<TemplatePart, string> SequencePart = new Result<TemplatePart, string>.Success(TemplatePart.SequenceValue);

    private static readonly Result<TemplatePart, string> NowPart = new Result<TemplatePart, string>.Success(TemplatePart.NowValue);

    private PayloadTemplate(IReadOnlyList<TemplatePart> parts) => Parts = parts;

    /// <summary>The template's pieces, in order.</summary>
    public IReadOnlyList<TemplatePart> Parts { get; }

    /// <summary>
    /// Parses <paramref name="text"/>. Fails, naming every mistake, when a placeholder is unknown, has an invalid
    /// argument (<c>{{pick:}}</c> without values, <c>{{cycle:0}}</c>), or a <c>{{</c> is never closed.
    /// </summary>
    public static Result<PayloadTemplate, string> Parse(string text)
    {
        var pieces = PlaceholderPattern().Split(text);
        var parts = pieces.Select((piece, index) => index % 2 == 0 ? ParseText(piece) : ParsePlaceholder(piece));
        var all = Validation.All(parts);
        return all.Select(values => new PayloadTemplate(values)).MapError(errors => string.Join("; ", errors));
    }

    /// <summary>The text of one message: each placeholder filled in from <paramref name="values"/>.</summary>
    public string Render(PayloadValues values)
    {
        var rendered = Parts.Select(part => part.Match(
            text => text.Value,
            id => values.Id,
            sequence => values.Sequence.ToString(CultureInfo.InvariantCulture),
            now => values.Now.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            pick => pick.Values[values.Sequence % pick.Values.Count],
            cycle => FormatCycle(cycle.Count, values.Sequence)));
        return string.Concat(rendered);
    }

    /// <summary>
    /// <c>{{cycle:count}}</c> for message <paramref name="sequence"/>: 1 to <paramref name="count"/> in turn,
    /// zero-padded to the digits of <paramref name="count"/>.
    /// </summary>
    public static string FormatCycle(int count, int sequence)
    {
        var number = (sequence % count) + 1;
        var width = count.ToString(CultureInfo.InvariantCulture).Length;
        return number.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
    }

    private static Result<TemplatePart, string> ParseText(string text)
    {
        if (text.Contains("{{", StringComparison.Ordinal))
        {
            return new Result<TemplatePart, string>.Failure("A placeholder opened with {{ is never closed with }}");
        }

        var part = new TemplatePart.Text(text);
        return new Result<TemplatePart, string>.Success(part);
    }

    private static Result<TemplatePart, string> ParsePlaceholder(string placeholder)
    {
        var separator = placeholder.IndexOf(':', StringComparison.Ordinal);
        var name = separator < 0 ? placeholder : placeholder[..separator];
        var argument = separator < 0 ? string.Empty : placeholder[(separator + 1)..];
        return name switch
        {
            "id" when separator < 0 => IdPart,
            "seq" when separator < 0 => SequencePart,
            "now" when separator < 0 => NowPart,
            "pick" => ParsePick(argument),
            "cycle" => ParseCycle(argument),
            _ => new Result<TemplatePart, string>.Failure($"Unknown placeholder {{{{{placeholder}}}}} (known: {Known})"),
        };
    }

    private static Result<TemplatePart, string> ParsePick(string argument)
    {
        IReadOnlyList<string> values = argument.Split(',');
        if (argument.Length == 0)
        {
            return new Result<TemplatePart, string>.Failure("{{pick:…}} needs at least one value, such as {{pick:IDLE,RUNNING}}");
        }

        var part = new TemplatePart.Pick(values);
        return new Result<TemplatePart, string>.Success(part);
    }

    private static Result<TemplatePart, string> ParseCycle(string argument)
    {
        var isNumber = int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var count);
        if (!isNumber || count < 1)
        {
            return new Result<TemplatePart, string>.Failure($"{{{{cycle:{argument}}}}} needs a whole number of at least 1, such as {{{{cycle:999}}}}");
        }

        var part = new TemplatePart.Cycle(count);
        return new Result<TemplatePart, string>.Success(part);
    }

    /// <summary><c>{{…}}</c>, capturing what is between the braces, so a split keeps it.</summary>
    [GeneratedRegex(@"\{\{(.*?)\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderPattern();
}
