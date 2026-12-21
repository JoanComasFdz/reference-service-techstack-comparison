using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using PerformanceTester.SystemMonitoring.ValueObjects;
using Xunit.Abstractions;

namespace PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// The SystemMonitoring slice as production registers it. The host is only built, for DI and logging, and never
/// started: a recording runs from <see cref="StartAsync"/> to <see cref="StopAsync"/>, which keep what they returned
/// for the assertions.
/// </summary>
public sealed class SystemMonitoringFacade : IDisposable
{
    private readonly IHost _host;
    private readonly List<IReadOnlyList<SystemMetrics>> _stops = [];

    /// <summary>
    /// The production system monitor.
    /// </summary>
    public SystemMonitor Monitor { get; }

    /// <summary>
    /// Detects the machine the tests run on, as Orchestration does for a run's report.
    /// </summary>
    public IMachineDetector MachineDetector { get; }

    /// <summary>What the last <see cref="StartAsync"/> returned.</summary>
    public Result<Recording<IReadOnlyList<SystemMetrics>>, string> Started { get; private set; } =
        new Result<Recording<IReadOnlyList<SystemMetrics>>, string>.Failure("Not started");

    /// <summary>What each <see cref="StopAsync"/> returned, oldest first.</summary>
    public IReadOnlyList<IReadOnlyList<SystemMetrics>> Stops => _stops;

    /// <summary>What the last <see cref="StopAsync"/> returned.</summary>
    public IReadOnlyList<SystemMetrics> Samples => _stops[^1];

    public SystemMonitoringFacade(
        TimeSpan? samplingInterval = null,
        ITestOutputHelper? output = null)
    {
        var builder = TestHosts.CreateBuilder(output);

        var interval = samplingInterval is { } value
            ? SamplingInterval.Parse(value).OrThrow()
            : SamplingInterval.Default;
        builder.Services.AddSystemMonitoring(interval);

        _host = builder.Build();
        Monitor = _host.Services.GetRequiredService<SystemMonitor>();
        MachineDetector = _host.Services.GetRequiredService<IMachineDetector>();
    }

    /// <summary>Starts a recording with the production monitor.</summary>
    public async Task StartAsync(Action<SystemMonitorProgress> reportProgress)
    {
        Started = await Monitor.StartAsync(reportProgress);
    }

    /// <summary>Stops the recording the last <see cref="StartAsync"/> started; it must have started.</summary>
    public async Task StopAsync()
    {
        var recording = Started.OrThrow();
        var samples = await recording.StopAsync();
        _stops.Add(samples);
    }

    public void Dispose()
    {
        _host.Dispose();
    }
}
