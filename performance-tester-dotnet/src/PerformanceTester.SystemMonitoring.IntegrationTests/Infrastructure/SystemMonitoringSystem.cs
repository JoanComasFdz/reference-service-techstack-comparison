using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.IntegrationTesting.Logging;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for SystemMonitoring integration tests.
/// </summary>
public sealed class SystemMonitoringSystem : IntegrationTesting.System
{
    /// <summary>
    /// SystemMonitoring facade providing access to all SystemMonitoring services.
    /// </summary>
    public SystemMonitoringFacade SystemMonitoring { get; private set; } = null!;

    /// <summary>
    /// Creates SystemMonitoring facade.
    /// </summary>
    public void CreateSystemMonitoring(TimeSpan? samplingInterval = null)
    {
        SystemMonitoring = new SystemMonitoringFacade(samplingInterval, base.Output);
    }

    /// <summary>
    /// A PowerShell session running <paramref name="script"/>, logging to the test's output. The test disposes it.
    /// </summary>
    internal PowerShellSession CreatePowerShellSession(string script)
    {
        var logger = base.Output is { } output
            ? new XunitLoggerProvider(output).CreateLogger(nameof(PowerShellSession))
            : NullLogger.Instance;
        return new PowerShellSession(script, logger);
    }

    public override void Dispose()
    {
        SystemMonitoring?.Dispose();
        base.Dispose();
    }
}
