using PerformanceTester.IntegrationTesting;
using Xunit.Abstractions;

namespace PerformanceTester.Setup.IntegrationTests.Infrastructure;

public abstract class IntegrationTest(ITestOutputHelper output) : ContainerIntegrationTestBase<SetupSystem>(output)
{
}
