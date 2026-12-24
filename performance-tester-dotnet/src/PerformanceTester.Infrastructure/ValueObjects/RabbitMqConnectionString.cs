using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// A RabbitMQ AMQP connection string, such as <c>amqp://user:password@host:5672</c>. Never empty; always an
/// absolute <c>amqp://</c> or <c>amqps://</c> URI. Shows itself with the credentials masked, so it can be logged.
/// </summary>
public sealed record RabbitMqConnectionString : NonEmptyString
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

    /// <summary>
    /// The <c>amqp://</c> URI for <paramref name="username"/> on <paramref name="host"/>:<paramref name="port"/> and
    /// <paramref name="vhost"/> (<c>/</c>, RabbitMQ's default vhost, is left out of the URI). The user name, password
    /// and vhost are escaped, so any character in them stays theirs. Fails when <paramref name="host"/> isn't a host
    /// on its own, for example <c>evil@host</c> or <c>host/path</c>, which would change where the URI points.
    /// </summary>
    public static Result<RabbitMqConnectionString, string> Parse(
        Username username,
        Password password,
        HostName host,
        Port port,
        string vhost)
    {
        var path = vhost is "" or "/" ? string.Empty : "/" + Uri.EscapeDataString(vhost);
        var user = Uri.EscapeDataString(username.Value);
        var secret = Uri.EscapeDataString(password.Value);
        var value = $"amqp://{user}:{secret}@{host.Value}:{port.Value}{path}";
        var pointsAtHost = Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && string.Equals(uri.IdnHost, host.Value, StringComparison.OrdinalIgnoreCase)
            && uri.Port == port.Value;
        if (!pointsAtHost)
        {
            // The value isn't in the message: it holds the password.
            return new Result<RabbitMqConnectionString, string>.Failure(
                $"RabbitMQ host '{host.Value}' is not a valid host name or address");
        }

        var connectionString = new RabbitMqConnectionString(value);
        return new Result<RabbitMqConnectionString, string>.Success(connectionString);
    }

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

    private static Result<RabbitMqConnectionString, string> RequireAmqpUri(RabbitMqConnectionString candidate)
    {
        return Uri.TryCreate(candidate.Value, UriKind.Absolute, out var uri) && uri.Scheme is "amqp" or "amqps"
            ? new Result<RabbitMqConnectionString, string>.Success(candidate)
            // The value isn't in the message: it may hold a password.
            : new Result<RabbitMqConnectionString, string>.Failure("RabbitMQ connection string must be an amqp:// or amqps:// URI");
    }
}
