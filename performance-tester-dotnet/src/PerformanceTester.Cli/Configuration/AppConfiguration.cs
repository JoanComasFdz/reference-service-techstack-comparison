using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Cli.Configuration;

/// <summary>
/// Where the test command finds RabbitMQ and PostgreSQL, and the containers it monitors when no option names them.
/// </summary>
/// <param name="PostgresConnectionString">PostgreSQL connection string.</param>
/// <param name="RabbitMqConnectionString">RabbitMQ connection string (AMQP URI).</param>
/// <param name="RabbitMqManagementPort">RabbitMQ Management API port, on the same host (Setup purges the queues through it).</param>
/// <param name="RabbitMqContainerName">RabbitMQ Docker container to monitor, unless <c>--rabbitmq-container</c> names one.</param>
/// <param name="PostgresContainerName">PostgreSQL Docker container to monitor, unless <c>--postgres-container</c> names one.</param>
internal sealed record AppConfiguration(
    PostgresConnectionString PostgresConnectionString,
    RabbitMqConnectionString RabbitMqConnectionString,
    Port RabbitMqManagementPort,
    RabbitMqContainerName RabbitMqContainerName,
    PostgresContainerName PostgresContainerName)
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
        var postgres = Postgres(values);
        var rabbitMq = RabbitMq(values);
        var managementPortText = Text(values, "RABBITMQ_MANAGEMENT_PORT", "15672");
        var managementPort = Port.Parse(managementPortText).MapError(One);
        var rabbitMqContainerText = Text(values, "RABBITMQ_CONTAINER", "performancetest-rabbitmq");
        var postgresContainerText = Text(values, "POSTGRES_CONTAINER", "performancetest-postgres");
        var rabbitMqContainer = RabbitMqContainerName.Parse(rabbitMqContainerText).MapError(One);
        var postgresContainer = PostgresContainerName.Parse(postgresContainerText).MapError(One);
        var configuration = Validation.Combine(
            postgres,
            rabbitMq,
            managementPort,
            rabbitMqContainer,
            postgresContainer,
            (pg, rmq, management, rmqContainer, pgContainer) => new AppConfiguration(pg, rmq, management, rmqContainer, pgContainer));
        return configuration.MapError(Validation.Flatten);
    }

    /// <summary>The PostgreSQL connection string, or every value of it that isn't valid.</summary>
    private static Result<PostgresConnectionString, IReadOnlyList<string>> Postgres(IReadOnlyDictionary<string, string> values)
    {
        var hostText = Text(values, "POSTGRES_HOST", "localhost");
        var portText = Text(values, "POSTGRES_PORT", "5432");
        var userText = Secret(values, "POSTGRES_USER", "admin");
        var passwordText = Secret(values, "POSTGRES_PASSWORD", "admin");
        var databaseText = Text(values, "POSTGRES_DB", "postgres");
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
            (h, p, u, pw, db) => PostgresConnectionString.From(h, p, db, u, pw));
    }

    /// <summary>The RabbitMQ AMQP URI, or every value of it that isn't valid.</summary>
    private static Result<RabbitMqConnectionString, IReadOnlyList<string>> RabbitMq(IReadOnlyDictionary<string, string> values)
    {
        var hostText = Text(values, "RABBITMQ_HOST", "localhost");
        var portText = Text(values, "RABBITMQ_PORT", "5672");
        var userText = Secret(values, "RABBITMQ_USER", "admin");
        var passwordText = Secret(values, "RABBITMQ_PASSWORD", "admin");
        var vhost = Text(values, "RABBITMQ_VHOST", "/");
        var host = HostName.Parse(hostText);
        var port = Port.Parse(portText);
        var user = Username.Parse(userText);
        var password = Password.Parse(passwordText);
        var parts = Validation.Combine(host, port, user, password, (h, p, u, pw) => (Host: h, Port: p, User: u, Password: pw));
        return
            from part in parts
            from uri in RabbitMqConnectionString.From(part.User, part.Password, part.Host, part.Port, vhost).MapError(One)
            select uri;
    }

    /// <summary>One value's failure, as a list to combine with the others'.</summary>
    private static IReadOnlyList<string> One(string error) => [error];

    /// <summary>The value of <paramref name="key"/>, cleaned, or <paramref name="fallback"/> when it is missing.</summary>
    private static string Text(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.TryGetValue(key, out var value) ? ControlCharacters.Clean(value) : fallback;

    /// <summary>The value of <paramref name="key"/> as it is, or <paramref name="fallback"/> when it is missing.</summary>
    private static string Secret(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.GetValueOrDefault(key, fallback);
}
