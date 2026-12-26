using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What Setup found and opened: the service's process, the connection that consumes its events, and the one that
/// publishes to it.
/// </summary>
internal sealed record ServiceUnderTest(ProcessId ProcessId, ConsumerConnection Consumer, PublisherConnection Publisher);
