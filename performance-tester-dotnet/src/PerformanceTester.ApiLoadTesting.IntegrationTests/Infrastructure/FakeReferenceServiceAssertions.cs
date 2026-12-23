using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Fakes;
using Xunit;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on what the <see cref="FakeReferenceService"/> under load received.
/// </summary>
public static class FakeReferenceServiceAssertions
{
    /// <summary>
    /// Asserts that the service received exactly <paramref name="expected"/> HTTP requests.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<FakeReferenceService> ReceivedRequests(
        this AssertingThat<FakeReferenceService> assertingThat,
        int expected)
    {
        var received = assertingThat.InstanceToAssert.RequestsReceived;
        Assert.True(received == expected, $"The service received {received} requests, but {expected} were expected.");
        return assertingThat;
    }
}
