using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.ValueObjects;

public abstract record DurationValue
{
    public TimeSpan Value { get; }
    protected DurationValue(TimeSpan value) => Value = value;

    /// <summary>
    /// Parses <c>&lt;number&gt;&lt;unit&gt;</c> (<see cref="DurationText.Parse"/>) into the duration
    /// <paramref name="factory"/> makes.
    /// </summary>
    protected static Result<T, string> Parse<T>(string duration, string displayName, Func<TimeSpan, T> factory)
        where T : DurationValue =>
        from time in DurationText.Parse(duration, displayName)
        select factory(time);

    // Sealed: a derived record would otherwise print itself as "Name { Value = … }".

    public sealed override string ToString() => Value.ToString();
}
