using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CloudNative.CloudEvents;
using CloudNative.CloudEvents.SystemTextJson;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using PerformanceTester.IntegrationTesting.Progress;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting.Fakes;

/// <summary>
/// A fake reference service, the system the tester measures, run inside the test process. It answers each
/// "instrument.status.changed" event with one "instrumentstatus.kpi.updated" event, as the real services do (when it
/// is given a RabbitMQ connection string), and serves HTTP on <see cref="Port"/>: <c>GET /health</c> answers 200
/// while it runs, any other <c>GET</c> is a read (<c>/kpi</c>), any <c>POST</c> a write that answers 201 with the next
/// <c>{"id": n}</c>. Given a PostgreSQL server, it stores one row per event it answers and per write it confirms in
/// <see cref="Table"/> of <see cref="Database"/>, as the real services do, so the tester's row count can be checked.
/// Like a real service, a read answers 404 until it has stored something: given PostgreSQL, each read selects the
/// latest row, so a read after the database is cleared answers 404 again (<see cref="HasStoredAnEvent"/> starts it
/// with one row). Its Given methods say how it misbehaves; call them before or while it runs.
/// </summary>
/// <remarks>
/// It still differs from a real service in ways the tester can't see, and that no test relies on: it runs in the
/// tester's process (sharing its CPU and garbage collector), and it answers in the order the events arrive, which is
/// all the tester counts.
/// </remarks>
public sealed class FakeReferenceService : IAsyncDisposable
{
    /// <summary>The queue it consumes its input events from, in the vhost of its connection string.</summary>
    public const string InputQueue = "fake-reference-service-input";

    private const string Exchange = "referenceservice.comparison";
    private const string InputRoutingKey = "instrument.status.changed";
    private const string OutputRoutingKey = "instrumentstatus.kpi.updated";
    /// <summary>The table it stores its rows in, in <see cref="Database"/>, created when it starts.</summary>
    public const string Table = "fake_instrument_status";

    private const string ReadBody = """{"deviceId":"FAKE-DEVICE","currentStatus":"RUNNING"}""";

    private readonly string? _rabbitMqConnectionString;
    private readonly NpgsqlDataSource? _postgres;
    private readonly ITestOutputHelper? _output;
    private readonly CloudEventFormatter _formatter = new JsonEventFormatter();
    private readonly CancellationTokenSource _stopping = new();
    private readonly SemaphoreSlim _dying = new(1, 1);

    private WebApplication? _http;
    private IConnection? _connection;
    private IChannel? _channel;
    private Task _death = Task.CompletedTask;
    private bool _dead;

    private int _eventsToAnswer = int.MaxValue;
    private int _eventsToLive = int.MaxValue;
    private TimeSpan _answerDelay = TimeSpan.Zero;
    private TimeSpan _readDelay = TimeSpan.Zero;
    private int _slowEveryNthRead;
    private TimeSpan _slowReadExtra = TimeSpan.Zero;
    private TimeSpan _cpuPerEvent = TimeSpan.Zero;
    private bool _failsEveryRead;
    private int _failsEveryNthRead;
    private bool _hangsOnReads;
    private bool _failsEveryWrite;
    private bool _writesWithoutId;
    private bool _answersWithoutStoring;
    private bool _storesAnEventAtStart;
    private int _publishesTwiceEveryNth;
    private TimeSpan _slowestAnswer = TimeSpan.Zero;
    private int _slowEvents;

    private int _eventsReceived;
    private int _readsReceived;
    private int _readsStarted;
    private int _writesStored;
    private int _rowsStored;
    private int _requestsReceived;
    private int _readsFailed;
    private int _answersPublished;
    private readonly Lock _answering = new();
    private readonly List<AnsweredEvent> _answered = [];

    /// <param name="output">Where it logs what it does, if anywhere.</param>
    /// <param name="rabbitMqConnectionString">Its broker, with the vhost; none: it serves HTTP only.</param>
    /// <param name="port">The port it listens on; none: a free one.</param>
    /// <param name="database">Its PostgreSQL database, which the tester clears before it measures.</param>
    /// <param name="postgresConnectionString">The PostgreSQL server holding <paramref name="database"/>; none: it stores nothing.</param>
    public FakeReferenceService(
        ITestOutputHelper? output = null,
        string? rabbitMqConnectionString = null,
        int? port = null,
        string database = "fake_reference_service_db",
        string? postgresConnectionString = null)
    {
        _output = output;
        _rabbitMqConnectionString = rabbitMqConnectionString;
        Port = port ?? FindFreePort();
        Database = database;
        if (postgresConnectionString is not null)
        {
            var builder = new NpgsqlConnectionStringBuilder(postgresConnectionString) { Database = database };
            _postgres = NpgsqlDataSource.Create(builder.ConnectionString);
        }
    }

    /// <summary>The port it listens on (or, when it isn't running, a port nothing listens on).</summary>
    public int Port { get; }

    /// <summary>Its root URL, <c>http://localhost:{Port}/</c>.</summary>
    public string BaseUrl => $"http://localhost:{Port}/";

    /// <summary>Its PostgreSQL database, which the tester clears before it measures.</summary>
    public string Database { get; }

    /// <summary>How many HTTP requests it has received, health checks left out.</summary>
    public int RequestsReceived => Volatile.Read(ref _requestsReceived);

    /// <summary>How many reads it has received, failed ones included.</summary>
    public int ReadsReceived => Volatile.Read(ref _readsReceived);

    /// <summary>How many reads it has answered 500 (<see cref="FailsEveryApiCall"/>, <see cref="FailsEveryNthApiCall"/>).</summary>
    public int ReadsFailed => Volatile.Read(ref _readsFailed);

    /// <summary>How many writes it has confirmed with 201 and an id.</summary>
    public int WritesConfirmed => Volatile.Read(ref _writesStored);

    /// <summary>How many input events it has received, warmup events included.</summary>
    public int EventsReceived => Volatile.Read(ref _eventsReceived);

    /// <summary>How many answers it has published (twice for some events, given <see cref="PublishesEveryNthAnswerTwice"/>).</summary>
    public int AnswersPublished => Volatile.Read(ref _answersPublished);

    /// <summary>Every event it answered, in the order it answered them: when it received it and when it had published its answer.</summary>
    public IReadOnlyList<AnsweredEvent> Answered
    {
        get
        {
            lock (_answering)
            {
                return [.. _answered];
            }
        }
    }

    /// <summary>Every HTTP connection a client opened or closed, in order.</summary>
    public ProgressRecorder<ConnectionEvent> Connections { get; } = new();

    /// <summary>Every read answers 500.</summary>
    public void FailsEveryApiCall() => _failsEveryRead = true;

    /// <summary>No read is ever answered: each waits until the client gives up or the service dies.</summary>
    public void HangsOnReads() => _hangsOnReads = true;

    /// <summary>Every <paramref name="n"/>th read answers 500; the others 200.</summary>
    public void FailsEveryNthApiCall(int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        _failsEveryNthRead = n;
    }

    /// <summary>Every write answers 500.</summary>
    public void FailsEveryWrite() => _failsEveryWrite = true;

    /// <summary>A write answers 200 without an id, like a read.</summary>
    public void AnswersWritesWithoutAnId() => _writesWithoutId = true;

    /// <summary>It answers events and confirms writes without storing them: its database stays empty.</summary>
    public void AnswersWithoutStoring() => _answersWithoutStoring = true;

    /// <summary>
    /// It starts with one event stored, as a service is after the event test: its reads answer 200 from the first one
    /// (until the database is cleared).
    /// </summary>
    public void HasStoredAnEvent() => _storesAnEventAtStart = true;

    /// <summary>
    /// It publishes its answer to every <paramref name="n"/>th event it answers twice, and stores it once: the tester
    /// receives more answers than the work the service did.
    /// </summary>
    public void PublishesEveryNthAnswerTwice(int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        _publishesTwiceEveryNth = n;
    }

    /// <summary>
    /// It starts slowly, as a JIT runtime does: it waits <paramref name="firstAnswer"/> before it answers its first
    /// event, a little less before each next one, and nothing more from its <paramref name="events"/>th event on. The
    /// time it loses is about <paramref name="events"/> × <paramref name="firstAnswer"/> / 2 (more: a wait is never
    /// shorter than the timer's resolution).
    /// </summary>
    public void StartsSlowly(TimeSpan firstAnswer, int events)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(firstAnswer, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(events, 1);
        _slowestAnswer = firstAnswer;
        _slowEvents = events;
    }

    /// <summary>It answers the first <paramref name="count"/> events, then no more: it hangs (0: it never answers).</summary>
    public void AnswersOnlyTheFirstEvents(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        _eventsToAnswer = count;
    }

    /// <summary>It waits <paramref name="delay"/> before it answers each event, one event at a time.</summary>
    public void TakesToAnswer(TimeSpan delay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
        _answerDelay = delay;
    }

    /// <summary>It waits <paramref name="delay"/> before it answers each read; reads wait side by side, so N clients get N times the reads.</summary>
    public void TakesToAnswerReads(TimeSpan delay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
        _readDelay = delay;
    }

    /// <summary>
    /// Every <paramref name="n"/>th read waits <paramref name="extra"/> longer before it answers: a known tail. With one
    /// client, the share of slow reads is 1 / <paramref name="n"/>, so a percentile above 1 − 1 / <paramref name="n"/>
    /// is a slow read and one below it a fast one.
    /// </summary>
    public void TakesLongerEveryNthRead(int n, TimeSpan extra)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(extra, TimeSpan.Zero);
        _slowEveryNthRead = n;
        _slowReadExtra = extra;
    }

    /// <summary>
    /// It keeps a core busy for <paramref name="cpu"/> before it answers each event: a known CPU cost per event, on top
    /// of the little its answer costs. Only while nothing else competes for the cores: it spins for that long on the
    /// clock, so a core shared with other work gets less.
    /// </summary>
    public void BurnsCpuPerEvent(TimeSpan cpu)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cpu, TimeSpan.Zero);
        _cpuPerEvent = cpu;
    }

    /// <summary>On its <paramref name="count"/>th event it dies: it stops consuming and listening, as a crashed process.</summary>
    public void DiesAfterEvents(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        _eventsToLive = count;
    }

    /// <summary>Nothing listens on <see cref="Port"/>: the tester is pointed at a service that isn't there.</summary>
    public void IsNotRunning()
    {
    }

    /// <summary>Starts it: it listens on <see cref="Port"/> and, with a broker, consumes its events. Ready when this completes.</summary>
    public async Task IsRunningAsync()
    {
        if (_postgres is not null)
        {
            await using var create = _postgres.CreateCommand($"CREATE TABLE IF NOT EXISTS {Table} (id SERIAL PRIMARY KEY, device_id TEXT NOT NULL)");
            await create.ExecuteNonQueryAsync();
        }

        if (_storesAnEventAtStart)
        {
            await StoreAsync();
        }

        if (_rabbitMqConnectionString is not null)
        {
            await ConsumeAsync(_rabbitMqConnectionString);
        }

        _http = BuildHttp();
        await _http.StartAsync();
        _output?.WriteLine($"[fake reference service] running on port {Port}");
    }

    /// <summary>Stops it, as a crashed process: no more events consumed, nothing listens. Does nothing when it isn't running.</summary>
    public async Task DiesAsync()
    {
        await _dying.WaitAsync();
        try
        {
            if (_dead)
            {
                return;
            }

            _dead = true;
            await _stopping.CancelAsync();
            if (_http is not null)
            {
                await _http.StopAsync(TimeSpan.FromSeconds(2));
                await _http.DisposeAsync();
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

            _output?.WriteLine("[fake reference service] stopped");
        }
        finally
        {
            _dying.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _death;
        await DiesAsync();
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }

        _stopping.Dispose();
        _dying.Dispose();
    }

    private async Task ConsumeAsync(string connectionString)
    {
        var uri = new Uri(connectionString);
        var factory = new ConnectionFactory { Uri = uri };
        _connection = await factory.CreateConnectionAsync();
        _channel = await _connection.CreateChannelAsync();
        await _channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true);
        await _channel.QueueDeclareAsync(InputQueue, durable: true, exclusive: false, autoDelete: false);
        await _channel.QueueBindAsync(InputQueue, Exchange, InputRoutingKey);
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += AnswerAsync;
        await _channel.BasicConsumeAsync(InputQueue, autoAck: false, consumer);
    }

    private async Task AnswerAsync(object sender, BasicDeliverEventArgs delivery)
    {
        var channel = ((AsyncEventingBasicConsumer)sender).Channel;
        var received = Interlocked.Increment(ref _eventsReceived);
        if (received >= _eventsToLive)
        {
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
            _output?.WriteLine($"[fake reference service] dies after {received} events");
            // Not awaited here: closing the channel waits for this callback to return.
            _death = Task.Run(DiesAsync);
            return;
        }

        if (received <= _eventsToAnswer)
        {
            var receivedAt = DateTimeOffset.UtcNow;
            try
            {
                var delay = _answerDelay + CalculateSlowStart(received);
                await Task.Delay(delay, _stopping.Token);
                Burn(_cpuPerEvent);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await StoreAsync();
            var publishes = _publishesTwiceEveryNth > 0 && received % _publishesTwiceEveryNth == 0 ? 2 : 1;
            for (var publish = 0; publish < publishes; publish++)
            {
                await PublishKpiAsync(channel);
                Interlocked.Increment(ref _answersPublished);
            }

            var answered = new AnsweredEvent(receivedAt, DateTimeOffset.UtcNow);
            lock (_answering)
            {
                _answered.Add(answered);
            }
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
    }

    /// <summary>Keeps this thread busy for <paramref name="cpu"/> by the clock (<see cref="BurnsCpuPerEvent"/>).</summary>
    private static void Burn(TimeSpan cpu)
    {
        if (cpu <= TimeSpan.Zero)
        {
            return;
        }

        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < cpu)
        {
            Thread.SpinWait(100);
        }
    }

    /// <summary>How much longer than at full speed it takes to answer its <paramref name="received"/>th event (<see cref="StartsSlowly"/>).</summary>
    private TimeSpan CalculateSlowStart(int received)
    {
        if (received >= _slowEvents)
        {
            return TimeSpan.Zero;
        }

        var left = (double)(_slowEvents - received) / _slowEvents;
        return _slowestAnswer * left;
    }

    private async Task PublishKpiAsync(IChannel channel)
    {
        var kpi = BuildKpiEvent();
        var body = _formatter.EncodeStructuredModeMessage(kpi, out var contentType);
        var properties = new BasicProperties { ContentType = contentType.ToString(), DeliveryMode = DeliveryModes.Persistent };
        await channel.BasicPublishAsync(Exchange, OutputRoutingKey, mandatory: false, properties, body);
    }

    private static CloudEvent BuildKpiEvent()
    {
        var id = Guid.NewGuid();
        var time = DateTimeOffset.UtcNow;
        var data = new Dictionary<string, object> { ["deviceId"] = "FAKE-DEVICE", ["currentStatus"] = "RUNNING" };
        return new CloudEvent
        {
            Id = id.ToString(),
            Source = new Uri("urn:fake-reference-service"),
            Type = OutputRoutingKey,
            Time = time,
            DataContentType = "application/json",
            Data = data,
        };
    }

    private WebApplication BuildHttp()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenLocalhost(Port, listen => listen.Use(next => async connection =>
        {
            Connections.Report(ConnectionEvent.Opened);
            try
            {
                await next(connection);
            }
            finally
            {
                Connections.Report(ConnectionEvent.Closed);
            }
        })));
        var app = builder.Build();
        app.MapGet("/health", () => Results.Text("""{"status":"ready"}""", "application/json"));
        app.MapGet("/{**path}", Read);
        app.MapPost("/{**path}", Write);
        return app;
    }

    private async Task<IResult> Read(CancellationToken requestAborted)
    {
        Interlocked.Increment(ref _requestsReceived);
        if (_hangsOnReads)
        {
            return await HangAsync(requestAborted);
        }

        var started = Interlocked.Increment(ref _readsStarted);
        var slow = _slowEveryNthRead > 0 && started % _slowEveryNthRead == 0;
        var delay = slow ? _readDelay + _slowReadExtra : _readDelay;
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, requestAborted);
        }

        var read = Interlocked.Increment(ref _readsReceived);
        var fails = _failsEveryRead || (_failsEveryNthRead > 0 && read % _failsEveryNthRead == 0);
        if (fails)
        {
            Interlocked.Increment(ref _readsFailed);
            return Fail();
        }

        var stored = await HasStoredAnyAsync(requestAborted);
        return stored ? Results.Text(ReadBody, "application/json") : Results.NotFound();
    }

    /// <summary>
    /// Whether a read finds something to answer, as a real service's latest-status query: given PostgreSQL, whether its
    /// table has a row now (the tester clears it between phases); otherwise, whether it stored anything since it started.
    /// </summary>
    private async Task<bool> HasStoredAnyAsync(CancellationToken requestAborted)
    {
        if (_postgres is null)
        {
            return Volatile.Read(ref _rowsStored) > 0;
        }

        await using var latest = _postgres.CreateCommand($"SELECT id, device_id FROM {Table} ORDER BY id DESC LIMIT 1");
        await using var row = await latest.ExecuteReaderAsync(requestAborted);
        return await row.ReadAsync(requestAborted);
    }

    /// <summary>Waits until the client gives up (<paramref name="requestAborted"/>) or the service dies; then answers 503, which nobody reads.</summary>
    private async Task<IResult> HangAsync(CancellationToken requestAborted)
    {
        using var hanging = CancellationTokenSource.CreateLinkedTokenSource(requestAborted, _stopping.Token);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, hanging.Token);
        }
        catch (OperationCanceledException)
        {
            // The client gave up, or the service is dying: nothing is left to answer.
        }

        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    private async Task<IResult> Write()
    {
        Interlocked.Increment(ref _requestsReceived);
        if (_failsEveryWrite)
        {
            return Fail();
        }

        if (_writesWithoutId)
        {
            return Results.Text(ReadBody, "application/json");
        }

        await StoreAsync();
        var id = Interlocked.Increment(ref _writesStored);
        return Results.Text($$"""{"id":{{id}}}""", "application/json", statusCode: StatusCodes.Status201Created);
    }

    /// <summary>Stores one row, as a real service stores each event it answers and each write it confirms.</summary>
    private async Task StoreAsync()
    {
        if (_answersWithoutStoring)
        {
            return;
        }

        Interlocked.Increment(ref _rowsStored);
        if (_postgres is null)
        {
            return;
        }

        await using var insert = _postgres.CreateCommand($"INSERT INTO {Table} (device_id) VALUES ('FAKE-DEVICE')");
        await insert.ExecuteNonQueryAsync();
    }

    private static IResult Fail() =>
        Results.Text("""{"error":"fake failure"}""", "application/json", statusCode: StatusCodes.Status500InternalServerError);

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
