using PerformanceTester.EventPublishing;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the event test produced: the publisher's metrics, when the measured publishing and consuming started and
/// ended (UTC), after the monitors had started, the CPU time the service used meanwhile, and how many rows the service
/// had stored when it ended.
/// </summary>
internal sealed record EventTestOutput(PublishMetrics PublishMetrics, DateTime Start, DateTime End, TimeSpan CpuTime, RowCount StoredRows);
