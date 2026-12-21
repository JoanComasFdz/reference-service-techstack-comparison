using PerformanceTester.IntegrationTesting;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for ProcessMonitoring integration tests.
/// Extends the base System class (from PerformanceTester.IntegrationTesting) and adds ProcessMonitoring facade for accessing production services.
/// </summary>
/// <remarks>
/// NOTE: ProcessMonitoring facade is created per-test via CreateProcessMonitoring() because:
/// - Each test needs different sampling intervals (100ms, 50ms, 500ms)
/// - This follows the same pattern as EventConsuming which needs unique queue names per test
/// </remarks>
public sealed class ProcessMonitoringSystem : IntegrationTesting.System
{
    /// <summary>
    /// ProcessMonitoring facade providing access to all ProcessMonitoring services via DI.
    /// Accessed as: System.ProcessMonitoring.Monitor
    /// Created per-test via CreateProcessMonitoring() with test-specific parameters.
    /// </summary>
    public ProcessMonitoring ProcessMonitoring { get; private set; } = null!;

    /// <summary>
    /// Creates ProcessMonitoring facade with specified sampling interval.
    /// Call this in test Arrange phase with test-specific parameters.
    /// The process ID is given to <see cref="ProcessMonitor.StartAsync"/>, which returns the recording to stop.
    /// </summary>
    /// <param name="samplingInterval">Sampling interval for metrics collection (default: 500ms).</param>
    public void CreateProcessMonitoring(TimeSpan? samplingInterval = null)
    {
        ProcessMonitoring = new ProcessMonitoring(samplingInterval, base.Output);
    }

    public override void Dispose()
    {
        ProcessMonitoring?.Dispose();
        base.Dispose();
    }
}
