using System.Globalization;
using Npgsql;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup.Launching;

/// <summary>
/// Where a launched service finds what the tester runs it against: the PostgreSQL server and database, RabbitMQ, and the
/// port to listen on. What an <see cref="EnvironmentValue"/>'s placeholders are replaced with.
/// </summary>
internal sealed record ConnectionValues(
    string PostgresHost,
    int PostgresPort,
    string PostgresUser,
    string PostgresPassword,
    DatabaseName Database,
    string RabbitMqHost,
    int RabbitMqPort,
    string RabbitMqUser,
    string RabbitMqPassword,
    string RabbitMqVhost,
    RabbitMqConnectionString RabbitMqUrl,
    Port ServicePort)
{
    /// <summary>The placeholders an <see cref="EnvironmentValue"/> may hold.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        "postgres.host",
        "postgres.port",
        "postgres.user",
        "postgres.password",
        "postgres.database",
        "rabbitmq.host",
        "rabbitmq.port",
        "rabbitmq.user",
        "rabbitmq.password",
        "rabbitmq.vhost",
        "rabbitmq.url",
        "port",
    ];

    /// <summary>
    /// The values for a service that stores in <paramref name="database"/> and listens on <paramref name="servicePort"/>,
    /// read from the tester's own connection strings. RabbitMQ's port is 5672 (amqps: 5671) when the URI names none, its
    /// vhost <c>/</c> when the URI has no path.
    /// </summary>
    public static ConnectionValues From(
        PostgresConnectionString postgres,
        RabbitMqConnectionString rabbitMq,
        DatabaseName database,
        Port servicePort)
    {
        var server = new NpgsqlConnectionStringBuilder(postgres.Value);
        var uri = rabbitMq.ToUri();
        var credentials = uri.UserInfo.Split(':', 2);
        var user = Uri.UnescapeDataString(credentials[0]);
        var password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : string.Empty;
        var defaultPort = uri.Scheme == "amqps" ? 5671 : 5672;
        var port = uri.IsDefaultPort || uri.Port < 0 ? defaultPort : uri.Port;
        var encodedPath = uri.AbsolutePath.TrimStart('/');
        var path = Uri.UnescapeDataString(encodedPath);
        var vhost = path.Length == 0 ? "/" : path;
        return new ConnectionValues(
            server.Host ?? "localhost",
            server.Port,
            server.Username ?? string.Empty,
            server.Password ?? string.Empty,
            database,
            uri.Host,
            port,
            user,
            password,
            vhost,
            rabbitMq,
            servicePort);
    }

    /// <summary>The value of placeholder <paramref name="name"/>, one of <see cref="Names"/>.</summary>
    public string Find(string name) => name switch
    {
        "postgres.host" => PostgresHost,
        "postgres.port" => PostgresPort.ToString(CultureInfo.InvariantCulture),
        "postgres.user" => PostgresUser,
        "postgres.password" => PostgresPassword,
        "postgres.database" => Database.Value,
        "rabbitmq.host" => RabbitMqHost,
        "rabbitmq.port" => RabbitMqPort.ToString(CultureInfo.InvariantCulture),
        "rabbitmq.user" => RabbitMqUser,
        "rabbitmq.password" => RabbitMqPassword,
        "rabbitmq.vhost" => RabbitMqVhost,
        "rabbitmq.url" => RabbitMqUrl.Value,
        "port" => ServicePort.Value.ToString(CultureInfo.InvariantCulture),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Not a known placeholder"),
    };
}
