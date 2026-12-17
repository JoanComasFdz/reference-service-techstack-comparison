using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.ValueObjects;

/// <summary>
/// The name of the queue the consumer declares and listens on. Never empty.
/// </summary>
internal sealed record QueueName : NonEmptyString
{
    private QueueName(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or only whitespace; trims it otherwise.
    /// </summary>
    public static Result<QueueName, string> Parse(string value) => Parse(value, "Queue name", v => new QueueName(v));
}
