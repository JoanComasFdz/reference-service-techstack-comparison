using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Collection definition to disable parallel execution for warmup failure tests.
/// Required because tests share the integration test database and the measured test process.
/// </summary>
[CollectionDefinition("WarmupFailureTests", DisableParallelization = true)]
public class WarmupFailureTestsCollection { }
