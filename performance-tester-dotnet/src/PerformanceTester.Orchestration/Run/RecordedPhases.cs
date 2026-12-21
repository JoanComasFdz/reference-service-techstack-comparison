namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// The phases the monitors record (EventTest → ApiTest → WriteApiTest), and what they recorded meanwhile.
/// </summary>
internal sealed record RecordedPhases(
    EventTestOutput EventTest,
    ApiTestOutput ApiTest,
    WriteApiTestOutput WriteApiTest,
    MonitorSamples Samples);
