using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the measured phases produced, for the report: when the run started, the service's process, each phase's
/// output and times, and what the monitors recorded. The run's measured part ends with the write API test.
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
    /// <summary>When the measured part of the run ended: the end of the write API test.</summary>
    public DateTime TestEndTime => WriteApiTest.Api.End;
}
