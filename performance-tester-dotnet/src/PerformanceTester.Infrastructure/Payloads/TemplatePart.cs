namespace PerformanceTester.Infrastructure.Payloads;

/// <summary>
/// One piece of a <see cref="PayloadTemplate"/>: text sent as it is, or a placeholder filled in for each message.
/// </summary>
public abstract record TemplatePart
{
    private TemplatePart() { }

    /// <summary>The one <see cref="Id"/>: the case has no data.</summary>
    public static TemplatePart IdValue { get; } = new Id();

    /// <summary>The one <see cref="Sequence"/>: the case has no data.</summary>
    public static TemplatePart SequenceValue { get; } = new Sequence();

    /// <summary>The one <see cref="Now"/>: the case has no data.</summary>
    public static TemplatePart NowValue { get; } = new Now();

    /// <summary>Text sent as it is.</summary>
    /// <param name="Value">The text.</param>
    public sealed record Text(string Value) : TemplatePart;

    /// <summary><c>{{id}}</c>: an ID no other message of the run has.</summary>
    public sealed record Id : TemplatePart;

    /// <summary><c>{{seq}}</c>: the message's number in its batch, from 0.</summary>
    public sealed record Sequence : TemplatePart;

    /// <summary><c>{{now}}</c>: when the message was built, in UTC, as ISO 8601 (<c>2027-01-02T04:50:35.1234567+00:00</c>).</summary>
    public sealed record Now : TemplatePart;

    /// <summary>
    /// <c>{{pick:a,b,c}}</c>: one of <paramref name="Values"/>, in turn: message 0 gets the first, message 1 the
    /// second, and after the last the first again.
    /// </summary>
    /// <param name="Values">The values, never empty.</param>
    public sealed record Pick(IReadOnlyList<string> Values) : TemplatePart;

    /// <summary>
    /// <c>{{cycle:999}}</c>: the numbers 1 to <paramref name="Count"/>, in turn, zero-padded to the digits of
    /// <paramref name="Count"/> (<c>001</c> … <c>999</c>).
    /// </summary>
    /// <param name="Count">How many numbers, at least 1.</param>
    public sealed record Cycle(int Count) : TemplatePart;

    /// <summary>The value of the one function that matches this case.</summary>
    public T Match<T>(
        Func<Text, T> text,
        Func<Id, T> id,
        Func<Sequence, T> sequence,
        Func<Now, T> now,
        Func<Pick, T> pick,
        Func<Cycle, T> cycle) => this switch
        {
            Text value => text(value),
            Id value => id(value),
            Sequence value => sequence(value),
            Now value => now(value),
            Pick value => pick(value),
            Cycle value => cycle(value),
            _ => throw new InvalidOperationException($"Unknown template part: {GetType().Name}"),
        };
}
