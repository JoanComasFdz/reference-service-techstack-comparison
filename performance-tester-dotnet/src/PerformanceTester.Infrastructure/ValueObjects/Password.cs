using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// A password for PostgreSQL or RabbitMQ. Never empty; kept as given, since every character counts. Shows itself as
/// <c>***</c>, so it can't leak into a log.
/// </summary>
public sealed record Password : NonEmptyString
{
    private Password(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or only white space.</summary>
    public static Result<Password, string> Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new Result<Password, string>.Failure("Password cannot be empty");
        }

        var parsed = new Password(value);
        return new Result<Password, string>.Success(parsed);
    }

    /// <summary>Never shows the password.</summary>
    protected override string Shown => "***";
}
