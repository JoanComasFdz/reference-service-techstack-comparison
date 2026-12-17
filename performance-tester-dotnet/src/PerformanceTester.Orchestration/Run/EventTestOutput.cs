using PerformanceTester.EventPublishing;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the event test produced: the publisher's metrics, and when the measured publishing and consuming started and
/// ended (UTC), after the monitors had started.
/// </summary>
internal sealed record EventTestOutput(PublishMetrics PublishMetrics, DateTime Start, DateTime End);
