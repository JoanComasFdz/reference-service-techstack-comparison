using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>A variable of the CLI's environment configuration, as the user exports it.</summary>
[Union]
public partial record EnvironmentVariable
{
    public partial record PostgresHost;

    public partial record PostgresPort;

    public partial record PostgresUser;

    public partial record PostgresPassword;

    public partial record PostgresDb;

    public partial record RabbitMqHost;

    public partial record RabbitMqPort;

    public partial record RabbitMqUser;

    public partial record RabbitMqPassword;

    public partial record RabbitMqVhost;

    public partial record RabbitMqContainer;

    public partial record PostgresContainer;

    public partial record Unlisted(string Shown);

    /// <summary>The only place the variables' names live.</summary>
    public string ToShownText() => Match(
        postgresHost => "PERFTEST_POSTGRES_HOST",
        postgresPort => "PERFTEST_POSTGRES_PORT",
        postgresUser => "PERFTEST_POSTGRES_USER",
        postgresPassword => "PERFTEST_POSTGRES_PASSWORD",
        postgresDb => "PERFTEST_POSTGRES_DB",
        rabbitMqHost => "PERFTEST_RABBITMQ_HOST",
        rabbitMqPort => "PERFTEST_RABBITMQ_PORT",
        rabbitMqUser => "PERFTEST_RABBITMQ_USER",
        rabbitMqPassword => "PERFTEST_RABBITMQ_PASSWORD",
        rabbitMqVhost => "PERFTEST_RABBITMQ_VHOST",
        rabbitMqContainer => "PERFTEST_RABBITMQ_CONTAINER",
        postgresContainer => "PERFTEST_POSTGRES_CONTAINER",
        unlisted => unlisted.Shown);
}
