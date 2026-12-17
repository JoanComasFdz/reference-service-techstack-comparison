using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the measured phases produced, for the report: when the run started, the service's process, and each phase's
/// output and times. The run's measured part ends with the API test.
/// </summary>
internal sealed record RunResult(
    Guid TestRunId,
    DateTime TestStartTime,
    ProcessId ServiceProcessId,
    PhaseWindow Warmup,
    EventTestOutput EventTest,
    ApiTestOutput ApiTest)
{
    /// <summary>When the measured part of the run ended: the end of the API test.</summary>
    public DateTime TestEndTime => ApiTest.End;
}
