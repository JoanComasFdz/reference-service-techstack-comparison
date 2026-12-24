using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration;

/// <summary>
/// The containers a run names in place of the configured ones (<see cref="MonitoredContainers.With"/>); none where it
/// names none. Checked on their own, so their failures can be listed with every other.
/// </summary>
public sealed record ContainerOverrides
{
    private ContainerOverrides(Option<RabbitMqContainerName> rabbitMq, Option<PostgresContainerName> postgres)
    {
        RabbitMq = rabbitMq;
        Postgres = postgres;
    }

    internal Option<RabbitMqContainerName> RabbitMq { get; }

    internal Option<PostgresContainerName> Postgres { get; }

    /// <summary>
    /// Parses each name that is given. A given name fails when it is empty or only white space, and the failure lists
    /// both reasons: RabbitMQ's, then PostgreSQL's.
    /// </summary>
    public static Result<ContainerOverrides, IReadOnlyList<string>> Parse(Option<string> rabbitMq, Option<string> postgres)
    {
        var rabbitMqName = ParseGiven(rabbitMq, RabbitMqContainerName.Parse);
        var postgresName = ParseGiven(postgres, PostgresContainerName.Parse);
        return Validation.Combine(rabbitMqName, postgresName, (r, p) => new ContainerOverrides(r, p));
    }

    /// <summary>The value <paramref name="parse"/> makes of the given text, or none when none is given.</summary>
    private static Result<Option<T>, string> ParseGiven<T>(Option<string> given, Func<string, Result<T, string>> parse)
    {
        Option<T> notGiven = new Option<T>.None();
        return given.Match(
            some => parse(some.Value).Select(value => (Option<T>)new Option<T>.Some(value)),
            none => new Result<Option<T>, string>.Success(notGiven));
    }
}
