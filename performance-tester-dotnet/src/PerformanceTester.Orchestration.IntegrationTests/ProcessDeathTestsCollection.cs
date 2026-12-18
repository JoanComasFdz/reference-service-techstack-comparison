using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Collection definition to disable parallel execution for process death tests.
/// Required because tests share the ConfigurableReferenceService and port bindings.
/// </summary>
[CollectionDefinition("ProcessDeathTests", DisableParallelization = true)]
public class ProcessDeathTestsCollection { }
