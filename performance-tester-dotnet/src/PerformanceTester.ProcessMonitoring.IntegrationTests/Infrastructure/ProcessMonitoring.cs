using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// The ProcessMonitoring slice as production registers it: <see cref="Monitor"/> is resolved from DI. The host is only
/// built, for DI and logging, and never started: a recording runs from <see cref="StartAsync"/> to
/// <see cref="StopAsync"/>, which keep what they returned for the assertions.
/// </summary>
public sealed class ProcessMonitoring : IDisposable
{
    private readonly IHost _host;

    /// <summary>
    /// The production <see cref="PerformanceTester.ProcessMonitoring.ProcessMonitor"/>, resolved from DI.
    /// </summary>
    public ProcessMonitor Monitor { get; }

    /// <summary>What the last <see cref="StartAsync"/> returned.</summary>
    public Result<Recording<IReadOnlyList<ProcessMetrics>>, string> Started { get; private set; } =
        new Result<Recording<IReadOnlyList<ProcessMetrics>>, string>.Failure("Not started");

    /// <summary>What each <see cref="StopAsync"/> returned, oldest first.</summary>
    public IReadOnlyList<IReadOnlyList<ProcessMetrics>> Stops => _stops;

    /// <summary>What the last <see cref="StopAsync"/> returned.</summary>
    public IReadOnlyList<ProcessMetrics> Samples => _stops[^1];

    private readonly List<IReadOnlyList<ProcessMetrics>> _stops = [];

    /// <summary>What each <see cref="ReadCpuTime"/> returned, oldest first.</summary>
    public IReadOnlyList<Result<TimeSpan, string>> CpuTimes => _cpuTimes;

    private readonly List<Result<TimeSpan, string>> _cpuTimes = [];

    public ProcessMonitoring(
        TimeSpan? samplingInterval = null,
        ITestOutputHelper? output = null)
    {
        var builder = TestHosts.CreateBuilder(output);
        var interval = samplingInterval is { } value
            ? SamplingInterval.Parse(value).OrThrow()
            : SamplingInterval.Default;
        builder.Services.AddProcessMonitoring(interval);
        _host = builder.Build();
        Monitor = _host.Services.GetRequiredService<ProcessMonitor>();
    }

    /// <summary>Starts a recording of <paramref name="processId"/> with the production monitor.</summary>
    public async Task StartAsync(
        ProcessId processId,
        Action<ProcessMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        Started = await Monitor.StartAsync(processId, reportProgress, cancellationToken);
    }

    /// <summary>Stops the recording the last <see cref="StartAsync"/> started; it must have started.</summary>
    public async Task StopAsync()
    {
        var recording = Started.OrThrow();
        var samples = await recording.StopAsync();
        _stops.Add(samples);
    }

    /// <summary>Reads the CPU time of <paramref name="processId"/> with the production monitor.</summary>
    public void ReadCpuTime(ProcessId processId)
    {
        var read = Monitor.ReadCpuTime(processId);
        _cpuTimes.Add(read);
    }

    public void Dispose()
    {
        _host.Dispose();
    }
}
