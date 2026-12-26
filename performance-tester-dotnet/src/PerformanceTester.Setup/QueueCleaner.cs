using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Setup.Queues;

namespace PerformanceTester.Setup;

/// <summary>
/// Empties every RabbitMQ queue in the vhost between test runs, through the Management HTTP API, so messages left
/// over from one run can't reach the next. The queues themselves are kept.
/// </summary>
public sealed partial class QueueCleaner : IDisposable
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Clearing RabbitMQ queues through {Api}")]
    private partial void LogClearing(ManagementApi api);

    [LoggerMessage(Level = LogLevel.Information, Message = "Found {QueueCount} queues: {QueueNames}")]
    private partial void LogQueuesFound(int queueCount, string queueNames);

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged all {QueueCount} queues")]
    private partial void LogQueuesPurged(int queueCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Purged queue {QueueName}")]
    private partial void LogQueuePurged(string queueName);

    private readonly ManagementApi _api;
    private readonly ILogger<QueueCleaner> _logger;
    private readonly HttpClient _http = new();

    internal QueueCleaner(ManagementApi api, ILogger<QueueCleaner> logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>
    /// Lists the vhost's queues and purges them all, in parallel.
    /// </summary>
    /// <returns>
    /// A failure when the queues can't be listed (the Management API is unreachable or refuses the credentials),
    /// or when any queue can't be purged.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, string>> ClearAllAsync(CancellationToken cancellationToken = default)
    {
        LogClearing(_api);
        var listed = await ListQueuesAsync(cancellationToken);
        return await listed.Match(
            success => PurgeAllAsync(success.Value, cancellationToken),
            failure => FailListing(failure.Error));
    }

    /// <inheritdoc/>
    public void Dispose() => _http.Dispose();

    private async Task<Result<IReadOnlyList<string>, string>> ListQueuesAsync(CancellationToken cancellationToken)
    {
        var url = _api.BuildQueuesUrl();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = _api.BuildAuthorization();
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var queues = await response.Content.ReadFromJsonAsync<List<QueueInfo>>(cancellationToken) ?? [];
            IReadOnlyList<string> names = queues.Select(queue => queue.Name).ToList();
            return new Result<IReadOnlyList<string>, string>.Success(names);
        }
        catch (Exception ex) when (IsExpected(ex, cancellationToken))
        {
            return new Result<IReadOnlyList<string>, string>.Failure($"Failed to list RabbitMQ queues at {url}: {ex.Message}");
        }
    }

    private async Task<Result<Unit, string>> PurgeAllAsync(IReadOnlyList<string> queues, CancellationToken cancellationToken)
    {
        var queueNames = string.Join(", ", queues);
        LogQueuesFound(queues.Count, queueNames);
        var purging = queues.Select(queue => PurgeAsync(queue, cancellationToken));
        var purges = await Task.WhenAll(purging);
        var summary = PurgeSummary.Summarize(purges);
        summary.Tap(_ => LogQueuesPurged(purges.Length));
        return summary;
    }

    private async Task<QueuePurge> PurgeAsync(string queue, CancellationToken cancellationToken)
    {
        var url = _api.BuildPurgeUrl(queue);
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.Authorization = _api.BuildAuthorization();
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            LogQueuePurged(queue);
            var purged = new Option<string>.None();
            return new QueuePurge(queue, purged);
        }
        catch (Exception ex) when (IsExpected(ex, cancellationToken))
        {
            var error = new Option<string>.Some(ex.Message);
            return new QueuePurge(queue, error);
        }
    }

    /// <summary>
    /// Whether <paramref name="exception"/> is how HttpClient reports an expected failure: the API answered with an
    /// error or couldn't be reached (<see cref="HttpRequestException"/>), the request timed out (a
    /// <see cref="TaskCanceledException"/> while <paramref name="cancellationToken"/> isn't cancelled), or the answer
    /// isn't the JSON the API documents (<see cref="JsonException"/>).
    /// </summary>
    private static bool IsExpected(Exception exception, CancellationToken cancellationToken)
    {
        return exception is HttpRequestException or JsonException
        || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested);
    }

    private Task<Result<Unit, string>> FailListing(string error)
    {
        var failure = new Result<Unit, string>.Failure(error);
        return Task.FromResult<Result<Unit, string>>(failure);
    }
}
