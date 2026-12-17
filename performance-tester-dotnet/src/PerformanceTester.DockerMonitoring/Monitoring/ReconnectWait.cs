using Dunet;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// What waiting to reconnect gave, in <see cref="ConnectionState.Reconnecting"/>.
/// </summary>
[Union]
internal partial record ReconnectWait
{
    /// <summary>
    /// The backoff elapsed. <paramref name="ContainerId"/> is the container resolved again, if it was found;
    /// <paramref name="Jitter"/> is the random delay the shell drew for the next backoff.
    /// </summary>
    partial record Elapsed(Option<ContainerId> ContainerId, TimeSpan Jitter);

    /// <summary>The host is stopping.</summary>
    partial record Cancelled;
}
