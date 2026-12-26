using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Events;

/// <summary>
/// The RabbitMQ connections of one run, as Setup opens them: closed together in Teardown, whatever ended the run.
/// </summary>
/// <remarks>The run's working memory for its connections, owned by the Orchestrator and passed explicitly.</remarks>
internal sealed class EventConnections : IAsyncDisposable
{
    private Option<ConsumerConnection> _consumer = new Option<ConsumerConnection>.None();
    private Option<PublisherConnection> _publisher = new Option<PublisherConnection>.None();

    /// <summary>Keeps the consumer's connection, to close it in Teardown.</summary>
    public void Add(ConsumerConnection consumer)
    {
        _consumer = new Option<ConsumerConnection>.Some(consumer);
    }

    /// <summary>Keeps the publisher's connection, to close it in Teardown.</summary>
    public void Add(PublisherConnection publisher)
    {
        _publisher = new Option<PublisherConnection>.Some(publisher);
    }

    /// <summary>Closes the publisher's connection, then the consumer's; one that never opened is skipped.</summary>
    public async ValueTask DisposeAsync()
    {
        await DisposeAsync(_publisher);
        await DisposeAsync(_consumer);
    }

    private static Task DisposeAsync<T>(Option<T> connection)
        where T : IAsyncDisposable =>
        connection.Match(
            some => some.Value.DisposeAsync().AsTask(),
            none => Task.CompletedTask);
}
