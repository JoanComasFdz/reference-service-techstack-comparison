using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// The routing key of a kind of event on the exchange, such as <c>instrument.status.changed</c>. Never empty; trimmed.
/// </summary>
public sealed record RoutingKey : NonEmptyString
{
    private RoutingKey(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty.</summary>
    public static Result<RoutingKey, string> Parse(string value) => Parse(value, "Routing key", v => new RoutingKey(v));
}
