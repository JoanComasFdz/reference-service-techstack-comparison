using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.Internal;

/// <summary>
/// Shared named delegates used across multiple test phases.
/// </summary>
internal static class SharedPhaseDelegates
{
    /// <summary>
    /// Clears all data from the target database.
    /// Returns Unit on success, or a ClearDatabaseError on failure.
    /// </summary>
    public delegate Task<Result<Unit, ClearDatabaseError>> ClearDatabaseDelegate();

    /// <summary>
    /// Purges all RabbitMQ queues and waits for consumer recovery.
    /// Returns Unit on success, or an error message on failure.
    /// </summary>
    public delegate Task<Result<Unit, string>> ClearAllQueuesDelegate();

    /// <summary>
    /// Publishes the specified number of events and returns publish metrics, or an error message on failure.
    /// </summary>
    public delegate Task<Result<PublishMetrics, string>> PublishEventsDelegate(EventCount eventCount);

    /// <summary>
    /// Tracks consumed events until expected count is reached or inactivity timeout expires.
    /// </summary>
    public delegate Task<Result<Unit, string>> TrackEventsDelegate(EventCount expectedCount, TimeSpan inactivityTimeout, Action<EventConsumerProgress> reportProgress);
}
