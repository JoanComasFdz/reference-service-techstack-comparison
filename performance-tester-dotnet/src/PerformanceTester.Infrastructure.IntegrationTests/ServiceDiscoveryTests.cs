using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.IntegrationTests.Infrastructure;
using PerformanceTester.Infrastructure.ValueObjects;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Infrastructure.IntegrationTests;

public sealed class ServiceDiscoveryTests(ITestOutputHelper output) : IntegrationTest(output)
{
    [Fact]
    public async Task FindProcessIdAsync_WhenServiceIsRunning_ShouldReturnProcessId()
    {
        // Arrange - Start a TCP listener on an available port
        var testPortNumber = System.OS.StartProcessOnPort(); // OS assigns available port
        var testPort = Port.Create(testPortNumber).OrThrow();

        try
        {
            // Act - Should find the current process (listener runs in this test process)
            await Asserting.That(System.ServiceDiscovery)
                .FindsCurrentProcessOnPort(testPort, TimeSpan.FromSeconds(5));
        }
        finally
        {
            // Cleanup
            System.OS.StopProcessOnPort(testPortNumber);
        }
    }

    [Fact]
    public async Task FindProcessIdAsync_WhenNoServiceOnPort_ShouldReturnFailure()
    {
        // Arrange - port 54321 should be unused
        var unusedPort = Port.Create(54321).OrThrow();

        // Act & Assert
        await Asserting.That(System.ServiceDiscovery)
            .FindsNoProcessOnPort(unusedPort, TimeSpan.FromSeconds(2));
    }
}
