using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Docker.DotNet;
using Docker.DotNet.Models;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Stats;

/// <summary>
/// Talks to the Docker daemon: resolves container names, reads stats snapshots and streams.
/// Shared by every container monitor, so they share one connection.
/// </summary>
/// <remarks>
/// The failures Docker reports for a normal reason (the daemon or the container can't be reached) become values
/// here, once. Cancellation propagates as <see cref="OperationCanceledException"/>; callers turn it into a value.
/// </remarks>
internal sealed class DockerStatsClient : IDisposable
{
    private static readonly UnboundedChannelOptions StatsChannelOptions = new() { SingleWriter = true };
    private readonly DockerClient _client;

    /// <summary>
    /// Connects to the local daemon: the Unix socket on Linux and macOS, the named pipe on Windows.
    /// </summary>
    public DockerStatsClient()
    {
        var endpoint = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? new Uri("npipe://./pipe/docker_engine")
            : new Uri("unix:///var/run/docker.sock");
        _client = new DockerClientBuilder().WithEndpoint(endpoint).Build();
    }

    /// <summary>
    /// Resolves <paramref name="containerName"/> to the ID of the running container with exactly that name. Asks Docker
    /// every time, so a container restarted under a new ID is found.
    /// </summary>
    /// <remarks>
    /// Docker's <c>name</c> filter matches any part of a name (<c>perftest-pg</c> also lists
    /// <c>perftest-pg-exporter</c>, newest first), so the list is narrowed to the container whose name is exactly
    /// <paramref name="containerName"/>.
    /// </remarks>
    public async Task<Result<ContainerId, string>> GetContainerIdAsync(ContainerName containerName, CancellationToken ct)
    {
        var nameFilter = new Dictionary<string, bool> { [containerName.Value] = true };
        var parameters = new ContainersListParameters
        {
            All = false,
            Filters = new Dictionary<string, IDictionary<string, bool>> { ["name"] = nameFilter },
        };

        try
        {
            var containers = await _client.Containers.ListContainersAsync(parameters, ct);
            var named = containers.FirstOrDefault(container => HasName(container, containerName));
            if (named is null)
            {
                return new Result<ContainerId, string>.Failure($"Container '{containerName}' not found");
            }

            // Docker never lists a container without an ID.
            var containerId = ContainerId.Parse(named.ID).OrThrow();
            return new Result<ContainerId, string>.Success(containerId);
        }
        catch (Exception ex) when (IsDockerUnreachable(ex))
        {
            return new Result<ContainerId, string>.Failure($"Error resolving '{containerName}': {ex.Message}");
        }
    }

    /// <summary>
    /// Reads one stats snapshot. Only used to warm up the connection; the result is ignored.
    /// </summary>
    public async Task<Result<Unit, string>> GetSnapshotAsync(ContainerId containerId, CancellationToken ct)
    {
        var parameters = new ContainerStatsParameters { Stream = false };
        var ignore = new SynchronousProgress<ContainerStatsResponse>(_ => { });

        try
        {
            await _client.Containers.GetContainerStatsAsync(containerId.Value, parameters, ignore, ct);
            return new Result<Unit, string>.Success(Unit.Value);
        }
        catch (Exception ex) when (IsDockerUnreachable(ex))
        {
            return new Result<Unit, string>.Failure($"Snapshot failed for '{containerId}': {ex.Message}");
        }
    }

    /// <summary>
    /// Streams the metrics of <paramref name="containerId"/>, skipping incomplete pushes. The stream fails with
    /// the error Docker reported, or ends if Docker closed it.
    /// </summary>
    public async IAsyncEnumerable<DockerMetrics> StreamMetricsAsync(
        ContainerId containerId,
        ContainerName containerName,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var stats in StreamStatsAsync(containerId, ct))
        {
            var receivedAt = RunClock.UtcNow.UtcDateTime;
            var metrics = DockerStats.ToMetrics(stats, containerId, containerName, receivedAt);
            // Zero or one, to yield outside a lambda: C# doesn't allow yield return inside one.
            IReadOnlyList<DockerMetrics> complete = metrics.Match<IReadOnlyList<DockerMetrics>>(some => [some.Value], none => []);
            foreach (var metric in complete)
            {
                yield return metric;
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _client.Dispose();

    /// <summary>Whether <paramref name="container"/> is named <paramref name="containerName"/>: Docker lists each name with a leading <c>/</c>.</summary>
    private static bool HasName(ContainerListResponse container, ContainerName containerName)
    {
        var listed = $"/{containerName.Value}";
        var names = container.Names ?? [];
        return names.Contains(listed, StringComparer.Ordinal);
    }

    /// <summary>
    /// Whether <paramref name="ex"/> is one of the errors Docker.DotNet reports when the daemon or the container
    /// can't be reached. Anything else is a bug and propagates.
    /// </summary>
    public static bool IsDockerUnreachable(Exception ex)
    {
        return ex is DockerApiException or HttpRequestException or IOException or SocketException or TimeoutException;
    }

    /// <summary>
    /// Docker.DotNet reports stream pushes through an <see cref="IProgress{T}"/> callback; a channel turns them into
    /// an async stream. The channel completes with the error that ended the stream, so the reader sees it.
    /// </summary>
    /// <remarks>
    /// The callback writes to the channel on Docker.DotNet's reading loop (<see cref="SynchronousProgress{T}"/>),
    /// not through <see cref="Progress{T}"/>, which posts each push to the thread pool: those posts can run out of
    /// order, and the ones still queued when the stream ends would hit the completed channel and be dropped.
    /// Written synchronously, every push is in the channel, in order, before the stream task completes it.
    /// </remarks>
    private async IAsyncEnumerable<ContainerStatsResponse> StreamStatsAsync(
        ContainerId containerId,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var channel = Channel.CreateUnbounded<ContainerStatsResponse>(StatsChannelOptions);
        var progress = new SynchronousProgress<ContainerStatsResponse>(stats => channel.Writer.TryWrite(stats));
        var parameters = new ContainerStatsParameters { Stream = true };
        var streaming = _client.Containers.GetContainerStatsAsync(containerId.Value, parameters, progress, ct);
        _ = streaming.ContinueWith(
            finished => channel.Writer.TryComplete(finished.Exception?.InnerException),
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);

        await foreach (var stats in channel.Reader.ReadAllAsync(ct))
        {
            yield return stats;
        }
    }
}
