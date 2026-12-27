using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>
/// A variable of the CLI's environment configuration, or of the machine it runs on (its locale), as the user exports
/// it.
/// </summary>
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

    public partial record RabbitMqManagementPort;

    public partial record RabbitMqContainer;

    public partial record PostgresContainer;

    /// <summary>Where the log file is written (appsettings.json's Serilog file sink, overridden).</summary>
    public partial record LogFilePath;

    /// <summary>How often the log file starts a new one (appsettings.json's Serilog file sink, overridden).</summary>
    public partial record LogFileRollingInterval;

    /// <summary>The machine's locale, which sets its language and culture.</summary>
    public partial record Locale;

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
        rabbitMqManagementPort => "PERFTEST_RABBITMQ_MANAGEMENT_PORT",
        rabbitMqContainer => "PERFTEST_RABBITMQ_CONTAINER",
        postgresContainer => "PERFTEST_POSTGRES_CONTAINER",
        logFilePath => "PERFTEST_Serilog__WriteTo__0__Args__path",
        logFileRollingInterval => "PERFTEST_Serilog__WriteTo__0__Args__rollingInterval",
        locale => "LC_ALL",
        unlisted => unlisted.Shown);
}
