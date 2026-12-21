using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// The production <see cref="EventConsumer"/>, resolved from a host built through <c>AddEventConsuming</c> (never
/// started: nothing in it is hosted). The tests connect and disconnect it.
/// </summary>
public sealed class EventConsuming : IDisposable
{
    private readonly IHost _host;

    /// <summary>
    /// The consumer under test.
    /// </summary>
    public EventConsumer Consumer { get; }

    /// <summary>
    /// What the last <see cref="ConnectAsync"/> returned; none before the first.
    /// </summary>
    public Option<Result<Unit, string>> Connected { get; private set; } = new Option<Result<Unit, string>>.None();

    public EventConsuming(
        string rabbitMQConnectionString,
        string queueName,
        ITestOutputHelper? output = null)
    {
        var builder = TestHosts.CreateBuilder(output);
        var connectionString = RabbitMqConnectionString.Parse(rabbitMQConnectionString).OrThrow();
        builder.Services.AddEventConsuming(connectionString, queueName);
        _host = builder.Build();
        Consumer = _host.Services.GetRequiredService<EventConsumer>();
    }

    /// <summary>
    /// Connects the consumer and keeps what it returned in <see cref="Connected"/>.
    /// </summary>
    public async Task<Result<Unit, string>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        var connected = await Consumer.ConnectAsync(cancellationToken);
        Connected = new Option<Result<Unit, string>>.Some(connected);
        return connected;
    }

    /// <summary>
    /// Connects the consumer, which binds its queue before this returns; fails the test if it can't.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var connected = await ConnectAsync(cancellationToken);
        connected.Match(
            success => Unit.Value,
            failure => throw new InvalidOperationException($"Test setup: {failure.Error}"));
    }

    /// <summary>
    /// Disconnects the consumer.
    /// </summary>
    public Task StopAsync() => Consumer.DisconnectAsync();

    public void Dispose()
    {
        // Safe when not connected, or already disconnected.
        Consumer.DisconnectAsync().GetAwaiter().GetResult();
        _host.Dispose();
    }
}
