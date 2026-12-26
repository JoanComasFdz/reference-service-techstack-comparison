using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.ValueObjects;

/// <summary>
/// The name of a container to monitor, whichever it is. Never empty. <see cref="RabbitMqContainerName"/> and
/// <see cref="PostgresContainerName"/> stay their own types, so the two can't be swapped, and convert to this one
/// where the code works with any container.
/// </summary>
public sealed record ContainerName : NonEmptyString
{
    private ContainerName(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or only whitespace; trims it otherwise.
    /// </summary>
    public static Result<ContainerName, string> Parse(string value) => Parse(value, "Container name", v => new ContainerName(v));

    /// <summary>The same name, already checked: the source's own rule is this one's.</summary>
    internal static ContainerName Of(RabbitMqContainerName name) => new(name.Value);

    /// <summary>The same name, already checked: the source's own rule is this one's.</summary>
    internal static ContainerName Of(PostgresContainerName name) => new(name.Value);
}
