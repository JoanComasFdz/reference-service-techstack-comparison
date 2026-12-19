using System.Net;
using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Networks;
using JoanComasFdz.AssertingThat;

namespace PerformanceTester.IntegrationTesting.Tests.Infrastructure;

/// <summary>
/// Assertions on Docker networks, the ones <see cref="ContainerManager"/> creates and reuses.
/// </summary>
public static class DockerNetworkAssertions
{
    /// <summary>
    /// Asserts that Docker has exactly one network named <paramref name="networkName"/>.
    /// </summary>
    public static async Task HasOneNetworkNamed(
        this AssertingThat<DockerClient> assertingThat,
        string networkName)
    {
        var byName = new NetworksListParameters
        {
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                ["name"] = new Dictionary<string, bool> { [networkName] = true },
            },
        };

        var networks = await assertingThat.InstanceToAssert.Networks.ListNetworksAsync(byName);
        var network = Assert.Single(networks);
        Assert.Equal(networkName, network.Name);
    }

    /// <summary>
    /// Asserts that creating a second bridge network named <paramref name="networkName"/> through the Docker API is
    /// refused with a 409 Conflict that says it already exists.
    /// </summary>
    public static async Task RefusesASecondNetworkNamed(
        this AssertingThat<DockerClient> assertingThat,
        string networkName)
    {
        var sameBridge = new NetworksCreateParameters
        {
            Name = networkName,
            Driver = "bridge",
        };

        var networks = assertingThat.InstanceToAssert.Networks;
        var exception = await Assert.ThrowsAsync<DockerApiException>(() => networks.CreateNetworkAsync(sameBridge));
        Assert.Equal(HttpStatusCode.Conflict, exception.StatusCode);
        Assert.Contains("already exists", exception.Message);
    }

    /// <summary>
    /// Asserts that creating the Testcontainers network throws a 409 Conflict, the error
    /// <see cref="ContainerManager"/> catches to reuse a network that already exists.
    /// </summary>
    public static async Task ConflictsWhenCreated(
        this AssertingThat<INetwork> assertingThat)
    {
        var network = assertingThat.InstanceToAssert;
        var exception = await Assert.ThrowsAsync<DockerApiException>(() => network.CreateAsync());
        Assert.Equal(HttpStatusCode.Conflict, exception.StatusCode);
    }
}
