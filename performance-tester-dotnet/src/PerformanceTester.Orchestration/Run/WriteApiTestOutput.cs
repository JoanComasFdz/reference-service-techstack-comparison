using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the write API test produced: the API test's output, and how many rows the service had stored when it ended.
/// </summary>
internal sealed record WriteApiTestOutput(ApiTestOutput Api, RowCount StoredRows);
