using PerformanceTester.IntegrationTesting;
using Xunit.Abstractions;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// Base class for EventConsuming integration tests.
/// Inherits from ContainerIntegrationTestBase and provides access to EventConsuming services.
/// Uses primary constructor syntax (C# 12).
/// </summary>
public abstract class IntegrationTest(ITestOutputHelper output)
    : ContainerIntegrationTestBase<EventConsumingSystem>(output)
{
}
