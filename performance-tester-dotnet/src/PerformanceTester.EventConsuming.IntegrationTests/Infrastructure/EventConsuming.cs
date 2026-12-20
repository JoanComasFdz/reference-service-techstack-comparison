using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// Wraps the IHost that runs the production <see cref="EventConsumer"/>: built through <c>AddEventConsuming</c>,
/// started and stopped by the tests (it connects on start and disconnects on stop).
/// </summary>
public sealed class EventConsuming : IDisposable
{
    private IHost? _host;

    /// <summary>
    /// The consumer under test.
    /// </summary>
    public EventConsumer Consumer { get; private set; } = null!;

    public EventConsuming(
        string rabbitMQConnectionString,
        string queueName,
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

        // Register EventConsuming production services (includes BackgroundServices)
        var connectionString = RabbitMqConnectionString.Parse(rabbitMQConnectionString).OrThrow();
        builder.Services.AddEventConsuming(connectionString, queueName);

        // Configure HostOptions for graceful shutdown
        builder.Services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(60);
        });

        _host = builder.Build();

        // Resolve services from DI container
        Consumer = _host.Services.GetRequiredService<EventConsumer>();
    }

    /// <summary>
    /// Starts the host: the consumer connects and binds its queue before this returns.
    /// Must be called before using Consumer.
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

    public void Dispose()
    {
        if (_host != null)
        {
            // Proper async disposal with timeout to ensure clean shutdown
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                // Wait for graceful shutdown with timeout
                _host.StopAsync(cts.Token).Wait(cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Timeout waiting for graceful shutdown - continue with disposal
            }
            catch (AggregateException ex) when (ex.InnerException is OperationCanceledException)
            {
                // Timeout waiting for graceful shutdown - continue with disposal
            }

            _host.Dispose();
            _host = null;
        }
    }
}
