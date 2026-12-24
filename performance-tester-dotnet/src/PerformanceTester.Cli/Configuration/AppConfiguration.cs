using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Configuration;

/// <summary>
/// Where the test command finds RabbitMQ and PostgreSQL, and the containers it monitors when no option names them.
/// </summary>
/// <param name="Postgres">The PostgreSQL server.</param>
/// <param name="RabbitMqConnectionString">RabbitMQ connection string (AMQP URI).</param>
/// <param name="RabbitMqManagementPort">RabbitMQ Management API port, on the same host (Setup purges the queues through it).</param>
/// <param name="Containers">The Docker containers to monitor, unless <c>--rabbitmq-container</c> or <c>--postgres-container</c> names another.</param>
internal sealed record AppConfiguration(
    PostgresServer Postgres,
    RabbitMqConnectionString RabbitMqConnectionString,
    Port RabbitMqManagementPort,
    MonitoredContainers Containers)
{
    /// <summary>
    /// Parses the configuration's <paramref name="values"/> (keys without the <c>PERFTEST_</c> prefix, for example
    /// <c>POSTGRES_HOST</c>); a key that is missing takes the default that matches docker-compose.yml. Pure.
    /// </summary>
    /// <remarks>
    /// The values come from outside (environment variables, appsettings.json), so they are cleaned where they enter
    /// (<see cref="ControlCharacters.Clean"/>), and a value the CLI shows in a message stays on one line. The user names
    /// and passwords are kept as they are: they are never shown, and every character of them counts.
    /// </remarks>
    /// <returns>The configuration, or every value that isn't valid and why: PostgreSQL's, then RabbitMQ's, then the containers.</returns>
    public static Result<AppConfiguration, IReadOnlyList<string>> Parse(IReadOnlyDictionary<string, string> values)
    {
        var postgres = ParsePostgresServer(values);
        var rabbitMq = ParseRabbitMq(values);
        var managementPortText = ReadText(values, "RABBITMQ_MANAGEMENT_PORT", "15672");
        var managementPort = Port.Parse(managementPortText).MapError(WrapError);
        var rabbitMqContainerText = ReadText(values, "RABBITMQ_CONTAINER", "performancetest-rabbitmq");
        var postgresContainerText = ReadText(values, "POSTGRES_CONTAINER", "performancetest-postgres");
        var containers = MonitoredContainers.Parse(rabbitMqContainerText, postgresContainerText);
        var configuration = Validation.Combine(
            postgres,
            rabbitMq,
            managementPort,
            containers,
            (pg, rmq, management, monitored) => new AppConfiguration(pg, rmq, management, monitored));
        return configuration.MapError(Validation.Flatten);
    }

    /// <summary>The PostgreSQL server, or every value of it that isn't valid.</summary>
    private static Result<PostgresServer, IReadOnlyList<string>> ParsePostgresServer(IReadOnlyDictionary<string, string> values)
    {
        var hostText = ReadText(values, "POSTGRES_HOST", "localhost");
        var portText = ReadText(values, "POSTGRES_PORT", "5432");
        var userText = ReadSecret(values, "POSTGRES_USER", "admin");
        var passwordText = ReadSecret(values, "POSTGRES_PASSWORD", "admin");
        var databaseText = ReadText(values, "POSTGRES_DB", "postgres");
        var host = HostName.Parse(hostText);
        var port = Port.Parse(portText);
        var user = Username.Parse(userText);
        var password = Password.Parse(passwordText);
        var database = DatabaseName.Parse(databaseText);
        return Validation.Combine(
            host,
            port,
            user,
            password,
            database,
            (h, p, u, pw, db) => new PostgresServer(h, p, db, u, pw));
    }

    /// <summary>The RabbitMQ AMQP URI, or every value of it that isn't valid.</summary>
    private static Result<RabbitMqConnectionString, IReadOnlyList<string>> ParseRabbitMq(IReadOnlyDictionary<string, string> values)
    {
        var hostText = ReadText(values, "RABBITMQ_HOST", "localhost");
        var portText = ReadText(values, "RABBITMQ_PORT", "5672");
        var userText = ReadSecret(values, "RABBITMQ_USER", "admin");
        var passwordText = ReadSecret(values, "RABBITMQ_PASSWORD", "admin");
        var vhost = ReadText(values, "RABBITMQ_VHOST", "/");
        var host = HostName.Parse(hostText);
        var port = Port.Parse(portText);
        var user = Username.Parse(userText);
        var password = Password.Parse(passwordText);
        var parts = Validation.Combine(host, port, user, password, (h, p, u, pw) => (Host: h, Port: p, User: u, Password: pw));
        return
            from part in parts
            from uri in RabbitMqConnectionString.Parse(part.User, part.Password, part.Host, part.Port, vhost).MapError(WrapError)
            select uri;
    }

    /// <summary>One value's failure, as a list to combine with the others'.</summary>
    private static IReadOnlyList<string> WrapError(string error) => [error];

    /// <summary>The value of <paramref name="key"/>, cleaned, or <paramref name="fallback"/> when it is missing.</summary>
    private static string ReadText(IReadOnlyDictionary<string, string> values, string key, string fallback)
    {
        return values.TryGetValue(key, out var value) ? ControlCharacters.Clean(value) : fallback;
    }

    /// <summary>The value of <paramref name="key"/> as it is, or <paramref name="fallback"/> when it is missing.</summary>
    private static string ReadSecret(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.GetValueOrDefault(key, fallback);
}
