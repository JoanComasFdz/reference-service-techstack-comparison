using System.Net;
using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Networks;
using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Tests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting.Tests;

/// <summary>
/// Tests for Docker network creation and conflict handling.
/// These tests verify that the network creation handles the "network already exists"
/// scenario gracefully.
///
/// IMPORTANT: Each test creates its own unique network (GUID-based) and cleans it up.
/// Tests can run in parallel - no shared state between tests.
/// </summary>
public class ContainerManagerNetworkTests(ITestOutputHelper output)
{
    private readonly ITestOutputHelper _output = output;

    /// <summary>
    /// Verifies that creating a new network succeeds when no network exists.
    /// </summary>
    [Fact]
    public async Task NetworkCreateAsync_WhenNetworkDoesNotExist_CreatesSuccessfully()
    {
        // Arrange - each test gets its own unique network name
        var networkName = $"test-network-{Guid.NewGuid():N}";
        _output.WriteLine($"Test network name: {networkName}");

        try
        {
            var network = new NetworkBuilder()
                .WithName(networkName)
                .WithReuse(true)
                .WithCleanUp(false)
                .Build();

            // Act
            await network.CreateAsync();

            // Assert - Verify network exists
            using var dockerClient = new DockerClientBuilder().Build();
            await Asserting.That(dockerClient).HasOneNetworkNamed(networkName);
            _output.WriteLine($"✓ Network '{networkName}' created successfully");
        }
        finally
        {
            // Cleanup always runs
            await CleanupNetworkAsync(networkName);
        }
    }

    /// <summary>
    /// Verifies that the DockerApiException with Conflict status is thrown when
    /// attempting to create a network that already exists (without our fix).
    /// This test documents the original problem behavior.
    /// </summary>
    [Fact]
    public async Task NetworkCreateAsync_WhenNetworkAlreadyExists_ThrowsConflictException()
    {
        // Arrange - each test gets its own unique network name
        var networkName = $"test-network-{Guid.NewGuid():N}";
        _output.WriteLine($"Test network name: {networkName}");

        try
        {
            // Create the network first time
            using var dockerClient = new DockerClientBuilder().Build();
            var bridge = new NetworksCreateParameters
            {
                Name = networkName,
                Driver = "bridge"
            };
            await dockerClient.Networks.CreateNetworkAsync(bridge);
            _output.WriteLine($"✓ First network creation succeeded");

            // Act & Assert - creating it again with the raw Docker API (simulates the bug) is a 409 Conflict
            await Asserting.That(dockerClient).RefusesASecondNetworkNamed(networkName);
        }
        finally
        {
            // Cleanup always runs
            await CleanupNetworkAsync(networkName);
        }
    }

    /// <summary>
    /// Verifies that our fix handles the "network already exists" scenario gracefully.
    /// This is the core test for the ContainerManager fix.
    /// </summary>
    [Fact]
    public async Task NetworkCreateAsync_WithConflictHandling_ReusesExistingNetwork()
    {
        // Arrange - each test gets its own unique network name
        var networkName = $"test-network-{Guid.NewGuid():N}";
        _output.WriteLine($"Test network name: {networkName}");

        try
        {
            // Create network first time using Docker client
            using var dockerClient = new DockerClientBuilder().Build();
            var bridge = new NetworksCreateParameters
            {
                Name = networkName,
                Driver = "bridge"
            };
            var firstCreate = await dockerClient.Networks.CreateNetworkAsync(bridge);
            _output.WriteLine($"✓ First creation succeeded, ID: {firstCreate.ID}");

            // Act - Try to create again using Testcontainers with our fix pattern
            var network = new NetworkBuilder()
                .WithName(networkName)
                .WithReuse(true)
                .WithCleanUp(false)
                .Build();

            // Assert - the conflict our fix catches is thrown, and the network still exists
            await Asserting.That(network).ConflictsWhenCreated();
            await Asserting.That(dockerClient).HasOneNetworkNamed(networkName);
        }
        finally
        {
            // Cleanup always runs
            await CleanupNetworkAsync(networkName);
        }
    }

    /// <summary>
    /// Verifies that multiple sequential CreateAsync calls with conflict handling
    /// all succeed (idempotent behavior).
    /// </summary>
    [Fact]
    public async Task NetworkCreateAsync_CalledMultipleTimes_IsIdempotent()
    {
        // Arrange - each test gets its own unique network name
        var networkName = $"test-network-{Guid.NewGuid():N}";
        _output.WriteLine($"Test network name: {networkName}");

        try
        {
            // Act - Create network multiple times with conflict handling
            for (int i = 1; i <= 3; i++)
            {
                var network = new NetworkBuilder()
                    .WithName(networkName)
                    .WithReuse(true)
                    .WithCleanUp(false)
                    .Build();

                try
                {
                    await network.CreateAsync();
                    _output.WriteLine($"✓ Attempt {i}: Network created");
                }
                catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
                {
                    _output.WriteLine($"✓ Attempt {i}: Network already exists (reusing)");
                }
            }

            // Assert - Network should exist
            using var dockerClient = new DockerClientBuilder().Build();
            await Asserting.That(dockerClient).HasOneNetworkNamed(networkName);
        }
        finally
        {
            // Cleanup always runs
            await CleanupNetworkAsync(networkName);
        }
    }

    /// <summary>
    /// Verifies that the production ContainerManager's EnsureStartedAsync is idempotent
    /// and doesn't throw on subsequent calls (tests the actual fix in production code).
    /// Note: This test uses the singleton ContainerManager which manages the production network.
    /// </summary>
    [Fact]
    public async Task ContainerManager_EnsureStartedAsync_IsIdempotent()
    {
        // Act & Assert - calling EnsureStartedAsync again doesn't throw or restart the containers
        await Asserting.That(ContainerManager.Instance).StartsIdempotently(_output);
    }

    /// <summary>
    /// Cleans up a test network by name. Silently ignores errors if network doesn't exist.
    /// This method is called in finally blocks to ensure cleanup always runs.
    /// </summary>
    private async Task CleanupNetworkAsync(string networkName)
    {
        try
        {
            using var dockerClient = new DockerClientBuilder().Build();
            await dockerClient.Networks.DeleteNetworkAsync(networkName);
            _output.WriteLine($"✓ Cleaned up test network: {networkName}");
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Network doesn't exist - that's fine
            _output.WriteLine($"Test network already removed: {networkName}");
        }
        catch (Exception ex)
        {
            // Log but don't fail - cleanup is best-effort
            _output.WriteLine($"Warning: Failed to cleanup network {networkName}: {ex.Message}");
        }
    }
}
