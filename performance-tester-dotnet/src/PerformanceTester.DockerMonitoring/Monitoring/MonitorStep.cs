using Dunet;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// What <see cref="ConnectionDecisions"/> returns: whether to keep monitoring, and the actions to carry out now.
/// </summary>
[Union]
internal partial record MonitorStep
{
    /// <summary>Carry out <paramref name="Actions"/>, then continue in <paramref name="State"/>.</summary>
    partial record KeepMonitoring(ConnectionState State, IReadOnlyList<MonitorAction> Actions);

    /// <summary>Carry out <paramref name="Actions"/>, then stop monitoring this container.</summary>
    partial record StopMonitoring(IReadOnlyList<MonitorAction> Actions);
}
