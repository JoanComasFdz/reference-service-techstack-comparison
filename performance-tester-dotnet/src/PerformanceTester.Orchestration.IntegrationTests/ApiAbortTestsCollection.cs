using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Collection definition to disable parallel execution for API abort tests.
/// Required because tests share the integration test database and the measured test process.
/// </summary>
[CollectionDefinition("ApiAbortTests", DisableParallelization = true)]
public class ApiAbortTestsCollection { }
