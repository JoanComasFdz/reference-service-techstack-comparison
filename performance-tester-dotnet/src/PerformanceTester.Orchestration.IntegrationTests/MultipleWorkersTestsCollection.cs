using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Collection definition to disable parallel execution for multiple workers tests.
/// Required because tests share the integration test database and the measured test process
/// and each test uses different ports that need cleanup.
/// </summary>
[CollectionDefinition("MultipleWorkersTests", DisableParallelization = true)]
public class MultipleWorkersTestsCollection { }
