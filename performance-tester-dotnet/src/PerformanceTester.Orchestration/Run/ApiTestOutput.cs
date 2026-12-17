using PerformanceTester.ApiLoadTesting;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the API test produced: k6's result, and when it started and ended (UTC).
/// </summary>
internal sealed record ApiTestOutput(ApiLoadTestResult Result, DateTime Start, DateTime End);
