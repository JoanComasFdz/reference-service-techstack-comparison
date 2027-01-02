using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// The production <see cref="EventConsumer"/>, resolved from a host built through <c>AddEventConsuming</c> (never
/// started: nothing in it is hosted), and the connection a test opened with it.
/// </summary>
public sealed class EventConsuming : IDisposable
{
    // The reference service's replies: the tests publish to the queue directly, so any routing key would do.
    private static readonly ServiceEvents Replies = new(ReferenceEvents.Exchange, ReferenceEvents.KpiUpdated);

    private readonly IHost _host;
    private Option<ConsumerConnection> _connection = new Option<ConsumerConnection>.None();

    /// <summary>
    /// The consumer under test.
    /// </summary>
    public EventConsumer Consumer { get; }

    /// <summary>
    /// The connection <see cref="StartAsync"/> opened; throws when none is open.
    /// </summary>
    public ConsumerConnection Connection =>
        _connection.Match(
            some => some.Value,
            none => throw new InvalidOperationException("Test setup: the consumer isn't connected"));

    /// <summary>
    /// What the last <see cref="ConnectAsync"/> returned; none before the first.
    /// </summary>
    public Option<Result<ConsumerConnection, string>> Connected { get; private set; } =
        new Option<Result<ConsumerConnection, string>>.None();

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
    /// Connects the consumer, keeps what it returned in <see cref="Connected"/> and the connection in
    /// <see cref="Connection"/>.
    /// </summary>
    public async Task<Result<ConsumerConnection, string>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        var connected = await Consumer.ConnectAsync(Replies, cancellationToken);
        Connected = new Option<Result<ConsumerConnection, string>>.Some(connected);
        connected.Tap(connection => _connection = new Option<ConsumerConnection>.Some(connection));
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
    /// Closes the open connection, if there is one.
    /// </summary>
    public async Task StopAsync()
    {
        var open = _connection;
        _connection = new Option<ConsumerConnection>.None();
        await open.Match(
            some => some.Value.DisposeAsync().AsTask(),
            none => Task.CompletedTask);
    }

    public void Dispose()
    {
        StopAsync().GetAwaiter().GetResult();
        _host.Dispose();
    }
}
