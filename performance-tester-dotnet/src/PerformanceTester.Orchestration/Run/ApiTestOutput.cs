using PerformanceTester.ApiLoadTesting;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What an API test (read or write) produced: k6's result, when it started and ended (UTC), and the CPU time the service
/// used meanwhile.
/// </summary>
internal sealed record ApiTestOutput(ApiLoadTestResult Result, DateTime Start, DateTime End, TimeSpan CpuTime);
