using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// The name of the RabbitMQ exchange a service's events go through, such as <c>referenceservice.comparison</c>. Never
/// empty; trimmed.
/// </summary>
public sealed record ExchangeName : NonEmptyString
{
    private ExchangeName(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty.</summary>
    public static Result<ExchangeName, string> Parse(string value) => Parse(value, "Exchange", v => new ExchangeName(v));
}
