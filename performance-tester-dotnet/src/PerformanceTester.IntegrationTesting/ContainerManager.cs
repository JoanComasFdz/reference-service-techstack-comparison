using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting;

/// <summary>
/// Manages container lifecycle as a singleton.
/// Ensures containers are started once and reused across all tests.
/// Thread-safe using double-check locking pattern.
/// Containers are NEVER stopped or disposed - they remain running for debugging.
/// On subsequent test runs, existing containers are detected and reused (no duplicates created).
/// All containers are grouped in a shared Docker network for better organization and inter-container communication.
///
/// Container access:
///   - PostgreSQL: localhost:20000 (testuser/testpass, db: testdb)
///   - RabbitMQ: localhost:20001 (testuser/testpass)
///   - RabbitMQ Management UI: http://localhost:20002 (testuser/testpass)
///
/// Manual cleanup commands:
///   docker rm -f performance-tester-postgres performance-tester-rabbitmq
///   docker network rm performance-tester-testcontainers-network
///   docker volume rm performance-tester-postgres18plus-testcontainers-data performance-tester-rabbitmq4-testcontainers-data
/// </summary>
internal sealed class ContainerManager
{
    private static readonly Lazy<ContainerManager> s_instance = new(() => new ContainerManager());

    public static ContainerManager Instance => s_instance.Value;

    private const string NetworkName = "performance-tester-testcontainers-network";
    private const string PostgresContainerName = "performance-tester-postgres";
    private const string RabbitMqContainerName = "performance-tester-rabbitmq";

    // The same versions as scripts/infrastructure/docker-compose.yml, in their Alpine variant.
    private const string PostgresImage = "postgres:19.0-alpine";
    private const string RabbitMqImage = "rabbitmq:4.4.2-management-alpine";

    // Named after the data layout they hold: PostgreSQL 18+ mounts /var/lib/postgresql (not .../data), and
    // RabbitMQ 4 doesn't start on RabbitMQ 3 data. Volumes of older versions are left behind, unused.
    private const string PostgresVolume = "performance-tester-postgres18plus-testcontainers-data";
    private const string RabbitMqVolume = "performance-tester-rabbitmq4-testcontainers-data";
    private PostgreSqlContainer? _postgresContainer;
    private RabbitMqContainer? _rabbitMqContainer;
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private bool _started = false;

    // Connection strings and ports populated after startup
    public string PostgresConnectionString { get; private set; } = string.Empty;
    public string RabbitMqConnectionString { get; private set; } = string.Empty;
    public int RabbitMqManagementPort { get; private set; }

    private ContainerManager() { } // Private constructor for singleton

    /// <summary>
    /// Ensures containers are started (idempotent).
    /// Thread-safe, only starts containers once.
    /// Includes health checks to verify containers are ready to accept connections.
    /// </summary>
    public async Task EnsureStartedAsync(ITestOutputHelper? output = null, CancellationToken ct = default)
    {
        if (_started)
        {
            output?.WriteLine("Containers already started (reusing existing containers)");
            return;
        }

        await _startLock.WaitAsync(ct);
        try
        {
            if (_started)
            {
                output?.WriteLine("Containers already started (reusing existing containers)");
                return;
            }

            await StartContainersAsync(output, ct);
            _started = true;
        }
        finally
        {
            _startLock.Release();
        }
    }

    private async Task StartContainersAsync(ITestOutputHelper? output, CancellationToken ct)
    {
        try
        {
            // Create/ensure the Docker network exists using Docker API directly
            // This avoids the Testcontainers network conflict issue where INetwork.CreateAsync
            // throws even when WithReuse(true) is set and the network already exists
            output?.WriteLine($"Ensuring Docker network '{NetworkName}' exists...");
            await EnsureNetworkExistsAsync(output, ct);

            output?.WriteLine($"Configuring PostgreSQL container ({PostgresImage})...");
            // Build PostgreSQL container with reuse enabled
            // WithReuse(true) keeps the container running after tests complete
            // Container will be reused on subsequent test runs
            // Using fixed ports for consistency across test runs
            // NOTE: We don't use .WithNetwork(INetwork) because Testcontainers' INetwork
            // has a bug where CreateAsync throws even on reuse. Instead, we connect
            // containers to the network after startup using Docker API.
            _postgresContainer = new PostgreSqlBuilder(PostgresImage)
                .WithDatabase("testdb")
                .WithUsername("testuser")
                .WithPassword("testpass")
                .WithName(PostgresContainerName) // Consistent name for reuse
                .WithLabel("com.docker.compose.project", "performance-tester-testcontainers") // Group in Docker Desktop
                .WithLabel("com.docker.compose.service", "postgres") // Service name for grouping
                .WithPortBinding(20000, 5432) // Fixed host port for reuse
                .WithVolumeMount(PostgresVolume, "/var/lib/postgresql") // Named volume for data persistence
                .WithReuse(true) // Keep container running and reuse it
                .WithCleanUp(false) // Never remove the container
                .Build();

            output?.WriteLine($"Configuring RabbitMQ container ({RabbitMqImage})...");
            // Build RabbitMQ container with reuse enabled
            // Using fixed ports for consistency across test runs
            _rabbitMqContainer = new RabbitMqBuilder(RabbitMqImage)
                .WithUsername("testuser")
                .WithPassword("testpass")
                .WithName(RabbitMqContainerName) // Consistent name for reuse
                .WithLabel("com.docker.compose.project", "performance-tester-testcontainers") // Group in Docker Desktop
                .WithLabel("com.docker.compose.service", "rabbitmq") // Service name for grouping
                .WithPortBinding(20001, 5672)  // Fixed host port for AMQP
                .WithPortBinding(20002, 15672) // Fixed host port for Management UI
                .WithVolumeMount(RabbitMqVolume, "/var/lib/rabbitmq") // Named volume for data persistence
                .WithReuse(true) // Keep container running and reuse it
                .WithCleanUp(false) // Never remove the container
                .Build();

            output?.WriteLine("Starting containers in parallel...");
            // Start both containers in parallel for faster initialization
            // If containers already exist and are running, this will reuse them
            // Test projects run as parallel processes sharing these named containers:
            // serialize startup so the first process creates them and the others reuse them.
            using (await AcquireStartupLockAsync(output, ct))
            {
                var startingPostgres = StartReplacingStaleContainerAsync(_postgresContainer, PostgresContainerName, output, ct);
                var startingRabbitMq = StartReplacingStaleContainerAsync(_rabbitMqContainer, RabbitMqContainerName, output, ct);
                await Task.WhenAll(startingPostgres, startingRabbitMq);
            }

            output?.WriteLine("✓ Containers started");

            // Connect containers to the shared network using Docker API
            // This is done after container startup to avoid the Testcontainers network conflict
            output?.WriteLine("Connecting containers to network...");
            await ConnectContainerToNetworkAsync(_postgresContainer.Id, "PostgreSQL", output, ct);
            await ConnectContainerToNetworkAsync(_rabbitMqContainer.Id, "RabbitMQ", output, ct);
            output?.WriteLine("✓ Containers connected to network");

            // Store connection strings and ports
            // In devcontainer environments, use container IPs and internal ports instead of host-mapped ports
            // The devcontainer is connected to the same Docker network as the test containers
            PostgresConnectionString = GetConnectionString(_postgresContainer);
            RabbitMqConnectionString = GetConnectionString(_rabbitMqContainer);

            // Set Management API port based on environment
            var isDevContainer = Environment.GetEnvironmentVariable("DEVCONTAINER") == "true";
            RabbitMqManagementPort = isDevContainer
                ? 15672  // Internal Management API port (for devcontainer)
                : 20002; // Host-mapped port (for non-devcontainer, see line 129)

            output?.WriteLine($"PostgreSQL: {PostgresConnectionString}");
            output?.WriteLine($"RabbitMQ: {RabbitMqConnectionString}");
            output?.WriteLine($"RabbitMQ Management: http://localhost:{RabbitMqManagementPort}");

            output?.WriteLine("Waiting for containers to be ready...");
            // Wait for containers to be ready to accept connections
            var healthCheckStopwatch = Stopwatch.StartNew();
            var postgresReady = WaitForPostgresReadyAsync(output, ct);
            var rabbitMqReady = WaitForRabbitMQReadyAsync(output, ct);
            await Task.WhenAll(postgresReady, rabbitMqReady);
            healthCheckStopwatch.Stop();
            output?.WriteLine($"✓ All containers ready ({healthCheckStopwatch.ElapsedMilliseconds}ms)");
        }
        catch
        {
            output?.WriteLine("✗ Container startup failed");
            // On failure, reset state but don't dispose containers
            // (they may be partially working and useful for debugging)
            _postgresContainer = null;
            _rabbitMqContainer = null;
            PostgresConnectionString = string.Empty;
            RabbitMqConnectionString = string.Empty;

            throw; // Re-throw to caller
        }
    }

    /// <summary>
    /// Starts a reusable container. If a container with the same fixed name exists but was
    /// created with a different configuration (Testcontainers reuse hash mismatch, e.g. after a
    /// Testcontainers upgrade), Docker rejects the create with 409 Conflict: the stale container
    /// is removed and the start retried once. Data survives in the named volumes.
    /// Must be called while holding <see cref="AcquireStartupLockAsync"/>.
    /// </summary>
    private static async Task StartReplacingStaleContainerAsync(
        IContainer container,
        string containerName,
        ITestOutputHelper? output,
        CancellationToken ct)
    {
        try
        {
            await container.StartAsync(ct);
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            output?.WriteLine($"  ⚠ Stale '{containerName}' container (reuse hash mismatch), replacing it");
            await RemoveContainerIfPresentAsync(containerName, ct);
            await container.StartAsync(ct);
        }
    }

    /// <summary>
    /// Acquires a machine-wide lock (exclusive handle on a file in the temp directory) that
    /// serializes container startup across concurrently running test processes.
    /// The lock is released when the returned handle is disposed or the process exits.
    /// </summary>
    private static async Task<IDisposable> AcquireStartupLockAsync(ITestOutputHelper? output, CancellationToken ct)
    {
        var tempPath = Path.GetTempPath();
        var lockPath = Path.Combine(tempPath, "performance-tester-testcontainers.lock");
        var waitedForLock = false;

        while (true)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                if (!waitedForLock)
                {
                    output?.WriteLine("Waiting for another test process to finish starting containers...");
                    waitedForLock = true;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(200), ct);
            }
        }
    }

    private static bool IsAlreadyRemovedOrBeingRemoved(Exception ex)
    {
        return ex is DockerContainerNotFoundException
        || (ex is DockerApiException apiException && apiException.StatusCode == HttpStatusCode.Conflict);
    }

    private static async Task RemoveContainerIfPresentAsync(string containerName, CancellationToken ct)
    {
        using var dockerClient = new DockerClientBuilder().Build();

        try
        {
            var forced = new ContainerRemoveParameters { Force = true };
            await dockerClient.Containers.RemoveContainerAsync(containerName, forced, ct);
        }
        catch (Exception ex) when (IsAlreadyRemovedOrBeingRemoved(ex))
        {
            // Already removed, or removal already in progress in a sibling test process
        }
    }

    /// <summary>
    /// Waits for PostgreSQL to be ready to accept connections.
    /// Polls connection until successful or timeout (30 seconds).
    /// </summary>
    private async Task WaitForPostgresReadyAsync(ITestOutputHelper? output, CancellationToken ct)
    {
        var timeout = TimeSpan.FromSeconds(30);
        var stopwatch = Stopwatch.StartNew();
        var attempts = 0;

        while (stopwatch.Elapsed < timeout)
        {
            try
            {
                attempts++;
                using var connection = new NpgsqlConnection(PostgresConnectionString);
                await connection.OpenAsync(ct);
                output?.WriteLine($"✓ PostgreSQL ready (attempts: {attempts}, elapsed: {stopwatch.ElapsedMilliseconds}ms)");
                return; // Success!
            }
            catch (Exception ex) when (ex is NpgsqlException or SocketException or IOException)
            {
                await Task.Delay(100, ct); // Not accepting connections yet
            }
        }

        throw new TimeoutException(
            "PostgreSQL container did not become ready within 30 seconds");
    }

    /// <summary>
    /// Waits for RabbitMQ to be ready to accept connections.
    /// Polls connection until successful or timeout (30 seconds).
    /// </summary>
    private async Task WaitForRabbitMQReadyAsync(ITestOutputHelper? output, CancellationToken ct)
    {
        var timeout = TimeSpan.FromSeconds(30);
        var stopwatch = Stopwatch.StartNew();
        var attempts = 0;

        while (stopwatch.Elapsed < timeout)
        {
            try
            {
                attempts++;
                var factory = new ConnectionFactory
                {
                    Uri = new Uri(RabbitMqConnectionString)
                };
                using var connection = await factory.CreateConnectionAsync(ct);
                output?.WriteLine($"✓ RabbitMQ ready (attempts: {attempts}, elapsed: {stopwatch.ElapsedMilliseconds}ms)");
                return; // Success!
            }
            catch (Exception ex) when (ex is BrokerUnreachableException or SocketException or IOException)
            {
                await Task.Delay(100, ct); // Not accepting connections yet
            }
        }

        throw new TimeoutException(
            "RabbitMQ container did not become ready within 30 seconds");
    }

    /// <summary>
    /// Ensures the Docker network exists using Docker API directly.
    /// This bypasses Testcontainers' INetwork which has issues with reuse when
    /// the network already exists (throws Conflict even with WithReuse(true)).
    /// </summary>
    private static async Task EnsureNetworkExistsAsync(ITestOutputHelper? output, CancellationToken ct)
    {
        using var dockerClient = new DockerClientBuilder().Build();

        // Check if network already exists
        var byName = new NetworksListParameters
        {
            Filters = new Dictionary<string, IDictionary<string, bool>>
            {
                ["name"] = new Dictionary<string, bool> { [NetworkName] = true }
            }
        };
        var networks = await dockerClient.Networks.ListNetworksAsync(byName, ct);

        if (networks.Any(n => n.Name == NetworkName))
        {
            output?.WriteLine($"✓ Docker network '{NetworkName}' already exists (reusing)");
            return;
        }

        // Network doesn't exist, create it
        try
        {
            var bridge = new NetworksCreateParameters
            {
                Name = NetworkName,
                Driver = "bridge"
            };
            await dockerClient.Networks.CreateNetworkAsync(bridge, ct);
            output?.WriteLine($"✓ Docker network '{NetworkName}' created");
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // Race condition: network was created by another process between our check and create
            output?.WriteLine($"✓ Docker network '{NetworkName}' already exists (race condition, reusing)");
        }
    }

    /// <summary>
    /// Connects a container to the shared network using Docker API.
    /// Handles the case where the container is already connected (idempotent).
    /// </summary>
    private static async Task ConnectContainerToNetworkAsync(
        string containerId,
        string containerName,
        ITestOutputHelper? output,
        CancellationToken ct)
    {
        using var dockerClient = new DockerClientBuilder().Build();

        try
        {
            var container = new NetworkConnectParameters
            {
                Container = containerId
            };
            await dockerClient.Networks.ConnectNetworkAsync(NetworkName, container, ct);
            output?.WriteLine($"  ✓ {containerName} connected to network");
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden && ex.Message.Contains("already"))
        {
            // Container is already connected to the network (from a previous run with reuse)
            output?.WriteLine($"  ✓ {containerName} already connected to network (reusing)");
        }
    }

    /// <summary>
    /// Gets the connection string for a PostgreSQL container.
    /// In devcontainer environments, uses container IP and internal port instead of host-mapped ports.
    /// </summary>
    private static string GetConnectionString(PostgreSqlContainer container)
    {
        var isDevContainer = Environment.GetEnvironmentVariable("DEVCONTAINER") == "true";

        if (!isDevContainer)
        {
            // Not in devcontainer: use default connection string (localhost with mapped ports)
            return container.GetConnectionString();
        }

        // In devcontainer: Use container IP and internal port (5432)
        // The devcontainer is connected to the same Docker network as the test containers
        var containerIp = container.IpAddress;
        var internalPort = 5432;

        return $"Host={containerIp};Port={internalPort};Database=testdb;Username=testuser;Password=testpass";
    }

    /// <summary>
    /// Gets the connection string for a RabbitMQ container.
    /// In devcontainer environments, uses container IP and internal port instead of host-mapped ports.
    /// </summary>
    private static string GetConnectionString(RabbitMqContainer container)
    {
        var isDevContainer = Environment.GetEnvironmentVariable("DEVCONTAINER") == "true";

        if (!isDevContainer)
        {
            // Not in devcontainer: use default connection string (localhost with mapped ports)
            return container.GetConnectionString();
        }

        // In devcontainer: Use container IP and internal port (5672)
        // The devcontainer is connected to the same Docker network as the test containers
        var containerIp = container.IpAddress;
        var internalPort = 5672;

        return $"amqp://testuser:testpass@{containerIp}:{internalPort}/";
    }
}
