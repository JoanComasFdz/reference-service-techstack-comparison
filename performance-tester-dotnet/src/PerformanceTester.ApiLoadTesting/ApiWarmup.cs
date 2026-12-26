using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Warms an API up before it is measured: calls it a number of times, one call at a time, without k6. Unmeasured.
/// </summary>
/// <remarks>
/// A call that fails (a status other than success, a connection error, no answer within <see cref="CallTimeout"/>) is
/// logged and counted, never thrown: the load test measures failures, the warmup only has to run the code paths. But a
/// service that stops answering at all can't be warmed up or measured: after <see cref="MaxUnansweredInARow"/> calls in
/// a row got no answer, the batch stops and fails. One <see cref="HttpClient"/> serves every call, so connections are
/// reused like k6's.
/// </remarks>
public sealed partial class ApiWarmup : IDisposable
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Warmup: {Failed} {Api} calls of the batch failed")]
    private partial void LogBatchCallsFailed(int failed, string api);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Warmup {Api} call {Call} failed with status {StatusCode}")]
    private partial void LogCallRefused(string api, int call, HttpStatusCode statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Warmup {Api} call {Call} failed")]
    private partial void LogCallFailed(Exception exception, string api, int call);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Warmup {Api} call {Call} timed out")]
    private partial void LogCallTimedOut(Exception exception, string api, int call);

    // One instrument.status.changed event, in the shape the tester publishes, for the write API's warmup calls. k6's
    // script builds its own per call (K6Script), with a random device and status.
    private const string WriteBody = """
        {"specversion":"1.0","id":"warmup","source":"urn:uuid:dotnet-performance-tester","type":"instrument.status.changed","time":"2025-01-01T00:00:00.000Z","datacontenttype":"application/json","dataschema":"https://github.com/jcomasfz/performance-tester/schemas/instrument-status-changed-v1.json","data":{"deviceId":"DEVICE-001","previousStatus":"IDLE","currentStatus":"RUNNING","timestamp":"2025-01-01T00:00:00.000Z"}}
        """;

    /// <summary>How long one warmup call waits for its answer.</summary>
    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(2);

    /// <summary>After this many calls in a row without an answer, a batch stops and fails.</summary>
    public const int MaxUnansweredInARow = 10;

    private readonly HttpClient _client = new() { Timeout = CallTimeout };
    private readonly ILogger<ApiWarmup> _logger;

    internal ApiWarmup(ILogger<ApiWarmup> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Sends <paramref name="request"/> <paramref name="count"/> times, one call at a time: <c>GET</c> for a read,
    /// <c>POST</c> of one fixed event for a write.
    /// </summary>
    /// <returns>
    /// How many of the calls failed; or a failure, once <see cref="MaxUnansweredInARow"/> calls in a row got no answer
    /// (the rest of the batch isn't sent).
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<int, string>> CallAsync(LoadRequest request, int count, CancellationToken cancellationToken)
    {
        var name = request.Match(read => "API", write => "write API");
        var failed = 0;
        var unansweredInARow = 0;
        for (var call = 1; call <= count && unansweredInARow < MaxUnansweredInARow; call++)
        {
            var answer = await CallOnceAsync(request, name, call, cancellationToken);
            failed += answer is Answer.Succeeded ? 0 : 1;
            unansweredInARow = answer is Answer.None ? unansweredInARow + 1 : 0;
        }

        if (failed > 0)
        {
            LogBatchCallsFailed(failed, name);
        }

        if (unansweredInARow < MaxUnansweredInARow)
        {
            return new Result<int, string>.Success(failed);
        }

        var failure = string.Create(
            CultureInfo.InvariantCulture,
            $"{unansweredInARow} {name} calls in a row got no answer within {CallTimeout.TotalSeconds:F0} s");
        return new Result<int, string>.Failure(failure);
    }

    /// <inheritdoc/>
    public void Dispose() => _client.Dispose();

    private async Task<Answer> CallOnceAsync(LoadRequest request, string name, int call, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogCallRefused(name, call, response.StatusCode);
            }

            return response.IsSuccessStatusCode ? Answer.Succeeded : Answer.Failed;
        }
        catch (HttpRequestException ex)
        {
            LogCallFailed(ex, name, call);
            return Answer.None;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation; the caller's cancellation still propagates.
            LogCallTimedOut(ex, name, call);
            return Answer.None;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(LoadRequest request, CancellationToken cancellationToken)
    {
        var url = request.Target.Value;
        return await request.Match(
            read => _client.GetAsync(url, cancellationToken),
            write => PostWriteAsync(url, cancellationToken));
    }

    private async Task<HttpResponseMessage> PostWriteAsync(string url, CancellationToken cancellationToken)
    {
        using var content = new StringContent(WriteBody, Encoding.UTF8, "application/json");
        return await _client.PostAsync(url, content, cancellationToken);
    }

    /// <summary>How the service answered one call.</summary>
    private enum Answer
    {
        /// <summary>A success status.</summary>
        Succeeded,

        /// <summary>Another status: the service answered, with an error.</summary>
        Failed,

        /// <summary>No answer: the connection failed or the call timed out.</summary>
        None,
    }
}
