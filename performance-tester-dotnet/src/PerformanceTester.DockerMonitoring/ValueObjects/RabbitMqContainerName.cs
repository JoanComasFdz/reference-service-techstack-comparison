using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.ValueObjects;

/// <summary>
/// The name of the RabbitMQ container to monitor. Never empty.
/// </summary>
public sealed record RabbitMqContainerName : NonEmptyString
{
    private RabbitMqContainerName(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or only whitespace; trims it otherwise.
    /// </summary>
    public static Result<RabbitMqContainerName, string> Parse(string value) => Parse(value, "RabbitMQ container name", v => new RabbitMqContainerName(v));

    /// <summary>The same name, as the name of any monitored container.</summary>
    public ContainerName ToContainerName() => ContainerName.Of(this);
}
