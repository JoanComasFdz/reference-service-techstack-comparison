using PerformanceTester.IntegrationTesting;
using Xunit.Abstractions;

namespace PerformanceTester.Infrastructure.IntegrationTests.Infrastructure;

public abstract class IntegrationTest(ITestOutputHelper output) : ContainerIntegrationTestBase<InfrastructureSystem>(output)
{
}
