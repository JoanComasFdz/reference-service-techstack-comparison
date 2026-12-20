using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>A user name for PostgreSQL or RabbitMQ. Never empty; kept as given, since every character counts.</summary>
public sealed record Username : NonEmptyString
{
    private Username(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or only white space.</summary>
    public static Result<Username, string> Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new Result<Username, string>.Failure("Username cannot be empty");
        }

        var parsed = new Username(value);
        return new Result<Username, string>.Success(parsed);
    }
}
