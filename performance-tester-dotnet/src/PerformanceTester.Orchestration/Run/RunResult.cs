using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the measured phases produced, for the report: when the run started, the service's process, each phase's
/// output and times, and what the monitors recorded. The run's measured part ends with the write API test; the run
/// ends when the monitors stopped, right after it.
/// </summary>
internal sealed record RunResult(
    Guid TestRunId,
    DateTime TestStartTime,
    ProcessId ServiceProcessId,
    WarmupOutput Warmup,
    EventTestOutput EventTest,
    ApiTestOutput ApiTest,
    WriteApiTestOutput WriteApiTest,
    MonitorSamples Samples)
{
    /// <summary>
    /// When the run ended: when the monitors stopped, after the write API test and the tester's own steps that follow it
    /// (reading the service's CPU time, counting the rows stored). Every sample is taken before it.
    /// </summary>
    public DateTime TestEndTime => Samples.StoppedAt;
}
