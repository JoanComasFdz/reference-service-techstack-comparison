using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing.ValueObjects;

/// <summary>
/// A RabbitMQ AMQP connection string, such as <c>amqp://user:password@host:5672</c>. Never empty; always an
/// absolute <c>amqp://</c> or <c>amqps://</c> URI. Shows itself with the credentials masked, so it can be logged.
/// </summary>
internal sealed record RabbitMqConnectionString : NonEmptyString
{
    private RabbitMqConnectionString(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or not an absolute <c>amqp://</c> or <c>amqps://</c>
    /// URI (the schemes RabbitMQ.Client accepts); trims it otherwise.
    /// </summary>
    public static Result<RabbitMqConnectionString, string> Parse(string value) =>
        from nonEmpty in Parse(value, "RabbitMQ connection string", v => new RabbitMqConnectionString(v))
        from amqp in RequireAmqpUri(nonEmpty)
        select amqp;

    /// <summary>The connection string as a URI, for the RabbitMQ client.</summary>
    public Uri ToUri() => new(Value);

    /// <summary>
    /// Scheme, host and port (when given); the user name and password, if any, become <c>***:***</c>.
    /// </summary>
    protected override string Shown
    {
        get
        {
            var uri = ToUri();
            var credentials = uri.UserInfo.Length > 0 ? "***:***@" : "";
            // .NET knows no default port for amqp, so an omitted port is -1 here; RabbitMQ.Client uses 5672 then.
            var port = uri.Port >= 0 ? $":{uri.Port}" : "";
            return $"{uri.Scheme}://{credentials}{uri.Host}{port}";
        }
    }

    private static Result<RabbitMqConnectionString, string> RequireAmqpUri(RabbitMqConnectionString candidate) =>
        Uri.TryCreate(candidate.Value, UriKind.Absolute, out var uri) && uri.Scheme is "amqp" or "amqps"
            ? new Result<RabbitMqConnectionString, string>.Success(candidate)
            // The value isn't in the message: it may hold a password.
            : new Result<RabbitMqConnectionString, string>.Failure("RabbitMQ connection string must be an amqp:// or amqps:// URI");
}
