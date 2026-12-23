using Dunet;

namespace PerformanceTester.SystemMonitoring.Sampling;

/// <summary>
/// An effect <see cref="Sampler.Decide"/> asks the shell to carry out. Describes the effect; does not perform it.
/// </summary>
[Union]
internal partial record SamplerAction
{
    /// <summary>Store <paramref name="Metrics"/> with the collected samples.</summary>
    partial record RecordSample(SystemMetrics Metrics);

    /// <summary>Send <paramref name="Progress"/> to the caller's progress callback.</summary>
    partial record Report(SystemMonitorProgress Progress);

    /// <summary>Release the caller waiting in <see cref="SystemMonitor.StartAsync"/>: monitoring works.</summary>
    partial record SignalFirstSample;

    /// <summary>Fail the caller waiting in <see cref="SystemMonitor.StartAsync"/>, if it still waits, with <paramref name="Reason"/>.</summary>
    partial record FailFirstSample(string Reason);

    /// <summary>Log that monitoring stopped because the system couldn't be read.</summary>
    partial record LogReadFailed(string Reason);

    /// <summary>Log that one read failed and monitoring goes on: the next read covers the longer interval.</summary>
    partial record LogReadSkipped(string Reason, FailedReads FailedInARow);
}
