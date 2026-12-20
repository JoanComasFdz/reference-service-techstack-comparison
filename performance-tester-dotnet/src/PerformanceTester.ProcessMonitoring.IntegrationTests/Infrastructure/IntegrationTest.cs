using PerformanceTester.IntegrationTesting;
using Xunit.Abstractions;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Base class for ProcessMonitoring integration tests.
/// Inherits from IntegrationTestBase (no containers) and provides access to ProcessMonitoring services.
/// Uses primary constructor syntax (C# 12).
/// </summary>
public abstract class IntegrationTest(ITestOutputHelper output)
    : IntegrationTestBase<ProcessMonitoringSystem>(output)
{
}
