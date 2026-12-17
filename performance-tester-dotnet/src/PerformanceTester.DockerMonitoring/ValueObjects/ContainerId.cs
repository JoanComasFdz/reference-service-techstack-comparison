using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.ValueObjects;

/// <summary>
/// A Docker container ID (the full SHA-256). Never empty.
/// </summary>
public sealed record ContainerId : NonEmptyString
{
    private ContainerId(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or only whitespace; trims it otherwise.
    /// </summary>
    public static Result<ContainerId, string> Parse(string value) => Parse(value, "Container ID", v => new ContainerId(v));
}
