using System.Text;
using Microsoft.Extensions.Logging;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Warms an API up before it is measured: calls it a number of times, one call at a time, without k6. Unmeasured.
/// </summary>
/// <remarks>
/// A call that fails (a status other than success, a connection error, a timeout) is logged and counted, never thrown:
/// the load test measures failures, the warmup only has to run the code paths. One <see cref="HttpClient"/> serves
/// every call, so connections are reused like k6's.
/// </remarks>
public sealed class ApiWarmup : IDisposable
{
    // One instrument.status.changed event, in the shape the tester publishes, for the write API's warmup calls. k6's
    // script builds its own per call (K6Script), with a random device and status.
    private const string WriteBody = """
        {"specversion":"1.0","id":"warmup","source":"urn:uuid:dotnet-performance-tester","type":"instrument.status.changed","time":"2025-01-01T00:00:00.000Z","datacontenttype":"application/json","dataschema":"https://github.com/jcomasfz/performance-tester/schemas/instrument-status-changed-v1.json","data":{"deviceId":"DEVICE-001","previousStatus":"IDLE","currentStatus":"RUNNING","timestamp":"2025-01-01T00:00:00.000Z"}}
        """;

    private readonly HttpClient _client = new();
    private readonly ILogger<ApiWarmup> _logger;

    internal ApiWarmup(ILogger<ApiWarmup> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Sends <paramref name="request"/> <paramref name="count"/> times, one call at a time: <c>GET</c> for a read,
    /// <c>POST</c> of one fixed event for a write.
    /// </summary>
    /// <returns>How many of the calls failed.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<int> CallAsync(LoadRequest request, int count, CancellationToken cancellationToken)
    {
        var name = request.Match(read => "API", write => "write API");
        var failed = 0;
        for (var call = 1; call <= count; call++)
        {
            var answered = await CallOnceAsync(request, name, call, cancellationToken);
            failed += answered ? 0 : 1;
        }

        if (failed > 0)
        {
            _logger.LogWarning("Warmup: {Failed} {Api} calls of the batch failed", failed, name);
        }

        return failed;
    }

    /// <inheritdoc/>
    public void Dispose() => _client.Dispose();

    private async Task<bool> CallOnceAsync(LoadRequest request, string name, int call, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Warmup {Api} call {Index} failed with status {StatusCode}", name, call, response.StatusCode);
            }

            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Warmup {Api} call {Index} failed", name, call);
            return false;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation; the caller's cancellation still propagates.
            _logger.LogWarning(ex, "Warmup {Api} call {Index} timed out", name, call);
            return false;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(LoadRequest request, CancellationToken cancellationToken)
    {
        var url = request.Target.Value;
        if (request is LoadRequest.Read)
        {
            return await _client.GetAsync(url, cancellationToken);
        }

        using var content = new StringContent(WriteBody, Encoding.UTF8, "application/json");
        return await _client.PostAsync(url, content, cancellationToken);
    }
}
