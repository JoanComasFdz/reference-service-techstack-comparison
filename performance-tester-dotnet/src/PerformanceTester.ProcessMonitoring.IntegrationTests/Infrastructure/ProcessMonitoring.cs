using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using PerformanceTester.ProcessMonitoring.ValueObjects;
using Xunit.Abstractions;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Facade class that wraps IHost and exposes ProcessMonitoring services for testing.
/// This class encapsulates all DI setup logic and provides easy access to production services.
/// Manages BackgroundService lifecycle (Start/Stop).
/// </summary>
public sealed class ProcessMonitoring : IAsyncDisposable
{
    private IHost? _host;

    /// <summary>
    /// The production <see cref="PerformanceTester.ProcessMonitoring.ProcessMonitor"/>, resolved from DI.
    /// </summary>
    public ProcessMonitor Monitor { get; }

    public ProcessMonitoring(
        TimeSpan? samplingInterval = null,
        ITestOutputHelper? output = null)
    {
        var builder = Host.CreateApplicationBuilder();

        // Clear default logging providers
        builder.Logging.ClearProviders();

        // Wire up xUnit test output logging if provided
        if (output != null)
        {
            builder.Logging.AddXunitOutput(output);
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
        }

        // Register ProcessMonitoring production services (includes BackgroundServices)
        var interval = samplingInterval is { } value
            ? SamplingInterval.Parse(value).OrThrow()
            : SamplingInterval.Default;
        builder.Services.AddProcessMonitoring(interval);

        // Configure HostOptions for graceful shutdown
        builder.Services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(60);
        });

        _host = builder.Build();

        Monitor = _host.Services.GetRequiredService<ProcessMonitor>();
    }

    /// <summary>
    /// Starts the host and with it the <see cref="ProcessMonitor"/>, which waits for
    /// <see cref="ProcessMonitor.StartMonitoringAsync"/> before sampling.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_host == null)
        {
            throw new InvalidOperationException("Host not initialized");
        }

        await _host.StartAsync(cancellationToken);
    }

    /// <summary>
    /// Stops all BackgroundServices gracefully.
    /// Call this after test completion to allow metrics collection to complete.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_host == null)
        {
            return;
        }

        await _host.StopAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_host != null)
        {
            await _host.StopAsync();
            _host.Dispose();
            _host = null;
        }
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
