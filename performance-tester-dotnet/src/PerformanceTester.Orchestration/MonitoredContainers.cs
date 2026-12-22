using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration;

/// <summary>
/// The RabbitMQ and PostgreSQL containers the run monitors and reports. Parsed from their names here, so a caller never
/// needs Docker monitoring's value objects.
/// </summary>
public sealed record MonitoredContainers
{
    internal MonitoredContainers(RabbitMqContainerName rabbitMq, PostgresContainerName postgres)
    {
        RabbitMqName = rabbitMq;
        PostgresName = postgres;
    }

    /// <summary>The RabbitMQ container's name.</summary>
    public string RabbitMq => RabbitMqName.Value;

    /// <summary>The PostgreSQL container's name.</summary>
    public string Postgres => PostgresName.Value;

    internal RabbitMqContainerName RabbitMqName { get; }

    internal PostgresContainerName PostgresName { get; }

    /// <summary>
    /// Parses both names. Each fails when it is empty or only white space, and the failure lists both reasons:
    /// RabbitMQ's, then PostgreSQL's.
    /// </summary>
    public static Result<MonitoredContainers, IReadOnlyList<string>> Parse(string rabbitMq, string postgres)
    {
        var rabbitMqName = RabbitMqContainerName.Parse(rabbitMq);
        var postgresName = PostgresContainerName.Parse(postgres);
        return Validation.Combine(rabbitMqName, postgresName, (r, p) => new MonitoredContainers(r, p));
    }

    /// <summary>These containers, with the ones <paramref name="overrides"/> names in their place.</summary>
    public MonitoredContainers With(ContainerOverrides overrides)
    {
        var rabbitMq = overrides.RabbitMq.ValueOr(RabbitMqName);
        var postgres = overrides.Postgres.ValueOr(PostgresName);
        return new MonitoredContainers(rabbitMq, postgres);
    }
}
