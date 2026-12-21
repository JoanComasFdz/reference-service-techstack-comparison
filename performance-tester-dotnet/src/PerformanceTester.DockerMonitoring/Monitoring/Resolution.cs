using Dunet;
using PerformanceTester.DockerMonitoring.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// What resolving the container name gave, in <see cref="ConnectionState.Starting"/> and, after the backoff, in
/// <see cref="ConnectionState.Reconnecting"/>.
/// </summary>
[Union]
internal partial record Resolution
{
    /// <summary>The container exists.</summary>
    partial record Resolved(ContainerId ContainerId);

    /// <summary>The container doesn't exist, or Docker couldn't be asked.</summary>
    partial record NotFound(string Error);

    /// <summary>The recording is stopping.</summary>
    partial record Cancelled;
}
