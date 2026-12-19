using System.Net;
using System.Net.Sockets;
using CloudNative.CloudEvents;
using CloudNative.CloudEvents.SystemTextJson;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Xunit.Abstractions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Fakes;

/// <summary>
/// A fake reference service, the system the CLI measures, run inside the test process: it answers each
/// "instrument.status.changed" event with an "instrumentstatus.kpi.updated" event, as the real services do, and
/// serves <c>GET /kpi</c> and <c>POST /instrument-status</c> on <see cref="Port"/>. Each scenario gets its own, on a free port and in its own vhost;
/// its Given says how it behaves.
/// </summary>
public sealed class ReferenceService : IAsyncDisposable
{
    private const string Exchange = "referenceservice.comparison";
    private const string InputRoutingKey = "instrument.status.changed";
    private const string OutputRoutingKey = "instrumentstatus.kpi.updated";
    private const string InputQueue = "fake-reference-service-input";

    private readonly string _rabbitMqConnectionString;
    private readonly ITestOutputHelper _output;
    private readonly CloudEventFormatter _formatter = new JsonEventFormatter();
    private readonly CancellationTokenSource _stopping = new();

    private IConnection? _connection;
    private IChannel? _channel;
    private HttpListener? _http;
    private Task? _serving;

    private bool _failsEveryApiCall;
    private int _eventsToAnswer = int.MaxValue;
    private int _eventsAnswered;
    private int _eventsStored;

    internal ReferenceService(string rabbitMqConnectionString, ITestOutputHelper output)
    {
        _rabbitMqConnectionString = rabbitMqConnectionString;
        _output = output;
        Port = FreePort();
    }

    /// <summary>The port it listens on (or, when it isn't running, a port nothing listens on).</summary>
    public int Port { get; }

    /// <summary>Its PostgreSQL database, which the CLI clears before it measures.</summary>
    public string Database => BaseE2E.ReferenceServiceDatabase;

    /// <summary>Starts it: it consumes its events and listens on <see cref="Port"/>.</summary>
    public async Task IsRunningAsync()
    {
        var factory = new ConnectionFactory { Uri = new Uri(_rabbitMqConnectionString) };
        _connection = await factory.CreateConnectionAsync();
        _channel = await _connection.CreateChannelAsync();
        await _channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true);
        await _channel.QueueDeclareAsync(InputQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueBindAsync(InputQueue, Exchange, InputRoutingKey);
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += AnswerAsync;
        await _channel.BasicConsumeAsync(InputQueue, autoAck: false, consumer);

        _http = new HttpListener();
        _http.Prefixes.Add($"http://+:{Port}/");
        _http.Start();
        _serving = ServeAsync(_http, _stopping.Token);
        _output.WriteLine($"[reference service] running on port {Port}");
    }

    /// <summary>Nothing listens on <see cref="Port"/>: the user points the CLI at a service that isn't there.</summary>
    public void IsNotRunning()
    {
    }

    /// <summary>Every <c>GET /kpi</c> answers 500.</summary>
    public void FailsEveryApiCall() => _failsEveryApiCall = true;

    /// <summary>It answers the first <paramref name="count"/> events, then no more: it hangs.</summary>
    public void AnswersOnlyTheFirstEvents(int count) => _eventsToAnswer = count;

    private async Task AnswerAsync(object sender, BasicDeliverEventArgs delivery)
    {
        var channel = ((AsyncEventingBasicConsumer)sender).Channel;
        if (Interlocked.Increment(ref _eventsAnswered) <= _eventsToAnswer)
        {
            var kpi = new CloudEvent
            {
                Id = Guid.NewGuid().ToString(),
                Source = new Uri("urn:fake-reference-service"),
                Type = OutputRoutingKey,
                Time = DateTimeOffset.UtcNow,
                DataContentType = "application/json",
                Data = new Dictionary<string, object> { ["deviceId"] = "E2E-DEVICE", ["currentStatus"] = "RUNNING" }
            };
            var body = _formatter.EncodeStructuredModeMessage(kpi, out var contentType);
            var properties = new BasicProperties { ContentType = contentType.ToString(), DeliveryMode = DeliveryModes.Persistent };
            await channel.BasicPublishAsync(
                Exchange,
                OutputRoutingKey,
                mandatory: false,
                properties,
                body);
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
    }

    private async Task ServeAsync(HttpListener http, CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await http.GetContextAsync().WaitAsync(stopping);
            }
            catch (Exception) when (stopping.IsCancellationRequested || !http.IsListening)
            {
                return;
            }

            var isKpi = context.Request.Url?.AbsolutePath == "/kpi";
            var isWrite = context.Request.HttpMethod == "POST" && context.Request.Url?.AbsolutePath == "/instrument-status";
            context.Response.StatusCode = isWrite ? 201 : isKpi && _failsEveryApiCall ? 500 : 200;
            context.Response.ContentType = "application/json";
            await using (var writer = new StreamWriter(context.Response.OutputStream))
            {
                var body = context.Response.StatusCode switch
                {
                    201 => StoredEvent(),
                    200 => """{"deviceId":"E2E-DEVICE","currentStatus":"RUNNING"}""",
                    _ => """{"error":"fake failure"}""",
                };
                await writer.WriteAsync(body);
            }

            context.Response.Close();
        }
    }

    /// <summary>The answer to <c>POST /instrument-status</c>: the next id, as if the event were stored.</summary>
    private string StoredEvent()
    {
        var id = Interlocked.Increment(ref _eventsStored);
        return $$"""{"id":{{id}}}""";
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        if (_http is not null)
        {
            _http.Stop();
            _http.Close();
        }

        if (_serving is not null)
        {
            await _serving;
        }

        if (_channel is not null)
        {
            await _channel.CloseAsync();
            _channel.Dispose();
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync();
            _connection.Dispose();
        }

        _stopping.Dispose();
    }
}
