using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Collection definition to disable parallel execution for process death tests.
/// Required because tests share the integration test database and the measured test process.
/// </summary>
[CollectionDefinition("ProcessDeathTests", DisableParallelization = true)]
public class ProcessDeathTestsCollection { }
