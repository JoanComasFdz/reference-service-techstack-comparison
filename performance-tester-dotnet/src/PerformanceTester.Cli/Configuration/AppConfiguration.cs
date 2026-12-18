using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;

namespace PerformanceTester.Cli.Configuration;

/// <summary>
/// Where the test command finds RabbitMQ and PostgreSQL, and the containers it monitors when no option names them.
/// </summary>
/// <param name="PostgresConnectionString">PostgreSQL connection string.</param>
/// <param name="RabbitMqConnectionString">RabbitMQ connection string (AMQP URI).</param>
/// <param name="RabbitMqContainerName">RabbitMQ Docker container to monitor, unless <c>--rabbitmq-container</c> names one.</param>
/// <param name="PostgresContainerName">PostgreSQL Docker container to monitor, unless <c>--postgres-container</c> names one.</param>
internal sealed record AppConfiguration(
    string PostgresConnectionString,
    string RabbitMqConnectionString,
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
    /// <returns>The configuration, or the first value that isn't valid, and why.</returns>
    public static Result<AppConfiguration, string> Parse(IReadOnlyDictionary<string, string> values)
    {
        var pgHostText = Text(values, "POSTGRES_HOST", "localhost");
        var pgPortText = Text(values, "POSTGRES_PORT", "5432");
        var pgUserText = Secret(values, "POSTGRES_USER", "admin");
        var pgPasswordText = Secret(values, "POSTGRES_PASSWORD", "admin");
        var pgDatabaseText = Text(values, "POSTGRES_DB", "postgres");
        var rmqHostText = Text(values, "RABBITMQ_HOST", "localhost");
        var rmqPortText = Text(values, "RABBITMQ_PORT", "5672");
        var rmqUserText = Secret(values, "RABBITMQ_USER", "admin");
        var rmqPasswordText = Secret(values, "RABBITMQ_PASSWORD", "admin");
        var rmqVhost = Text(values, "RABBITMQ_VHOST", "/");
        var rmqContainerText = Text(values, "RABBITMQ_CONTAINER", "performancetest-rabbitmq");
        var pgContainerText = Text(values, "POSTGRES_CONTAINER", "performancetest-postgres");
        return
            // PostgreSQL
            from pgHost in Host.Parse(pgHostText)
            from pgPort in Port.Create(pgPortText)
            from pgUser in Username.Parse(pgUserText)
            from pgPassword in Password.Parse(pgPasswordText)
            from pgDatabase in DatabaseName.Create(pgDatabaseText)
                // RabbitMQ
            from rmqHost in Host.Parse(rmqHostText)
            from rmqPort in Port.Create(rmqPortText)
            from rmqUser in Username.Parse(rmqUserText)
            from rmqPassword in Password.Parse(rmqPasswordText)
                // Container names
            from rmqContainer in RabbitMqContainerName.Parse(rmqContainerText)
            from pgContainer in PostgresContainerName.Parse(pgContainerText)
            let postgres = $"Host={pgHost.Value};Port={pgPort.Value};Database={pgDatabase.Value};Username={pgUser.Value};Password={pgPassword.Value}"
            let rabbitMq = BuildRabbitMqUri(rmqUser, rmqPassword, rmqHost, rmqPort, rmqVhost)
            select new AppConfiguration(postgres, rabbitMq, rmqContainer, pgContainer);
    }

    /// <summary>The value of <paramref name="key"/>, cleaned, or <paramref name="fallback"/> when it is missing.</summary>
    private static string Text(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.TryGetValue(key, out var value) ? ControlCharacters.Clean(value) : fallback;

    /// <summary>The value of <paramref name="key"/> as it is, or <paramref name="fallback"/> when it is missing.</summary>
    private static string Secret(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.GetValueOrDefault(key, fallback);

    /// <summary>
    /// The AMQP URI: user and password escaped, and the vhost as its path ("/" is RabbitMQ's default vhost, which
    /// the URI leaves out).
    /// </summary>
    private static string BuildRabbitMqUri(Username user, Password password, Host host, Port port, string vhost)
    {
        var path = vhost == "/" ? string.Empty : "/" + Uri.EscapeDataString(vhost);
        var escapedUser = Uri.EscapeDataString(user.Value);
        var escapedPassword = Uri.EscapeDataString(password.Value);
        return $"amqp://{escapedUser}:{escapedPassword}@{host.Value}:{port.Value}{path}";
    }
}
