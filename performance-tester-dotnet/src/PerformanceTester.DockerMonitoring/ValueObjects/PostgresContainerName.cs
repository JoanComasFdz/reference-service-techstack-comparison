using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.ValueObjects;

/// <summary>
/// The name of the PostgreSQL container to monitor. Never empty.
/// </summary>
public sealed record PostgresContainerName : NonEmptyString
{
    private PostgresContainerName(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or only whitespace; trims it otherwise.
    /// </summary>
    public static Result<PostgresContainerName, string> Parse(string value) => Parse(value, "PostgreSQL container name", v => new PostgresContainerName(v));

    /// <summary>The same name, as the name of any monitored container.</summary>
    public ContainerName ToContainerName() => ContainerName.Of(this);
}
