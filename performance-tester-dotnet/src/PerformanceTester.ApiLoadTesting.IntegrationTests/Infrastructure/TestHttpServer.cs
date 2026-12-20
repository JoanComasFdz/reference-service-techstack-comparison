using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.IntegrationTesting.Progress;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Simple HTTP server for testing API load testing functionality.
/// Returns "Hello World" for every GET, and 201 with a new <c>{"id": n}</c> for every POST, by default.
/// Can be configured to return error responses for testing abort scenarios.
/// Each test should use a different port to enable parallel execution.
/// Uses Kestrel (ASP.NET Core) for reliable cross-platform HTTP serving.
/// </summary>
public sealed class TestHttpServer : IAsyncDisposable
{
    private readonly WebApplication _host;
    private int _requestsReceived;

    public string BaseUrl { get; }

    /// <summary>How many requests the server has received.</summary>
    public int RequestsReceived => Volatile.Read(ref _requestsReceived);

    /// <summary>Every connection a client opened or closed, in order.</summary>
    public ProgressRecorder<ConnectionEvent> Connections { get; } = new();

    /// <summary>
    /// Starts a test HTTP server with configurable behavior. It accepts connections once this completes.
    /// </summary>
    /// <param name="port">Port to listen on.</param>
    /// <param name="alwaysFail">If true, returns 500 Internal Server Error for all requests.</param>
    /// <param name="postsWithoutId">If true, answers a POST like a GET: 200 "Hello World", without an id.</param>
    public static async Task<TestHttpServer> StartAsync(int port, bool alwaysFail = false, bool postsWithoutId = false)
    {
        var server = new TestHttpServer(port, alwaysFail, postsWithoutId);
        await server._host.StartAsync();
        return server;
    }

    private TestHttpServer(int port, bool alwaysFail, bool postsWithoutId)
    {
        BaseUrl = $"http://localhost:{port}/";

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenLocalhost(port, listen => listen.Use(next => async connection =>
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

        // Disable all logging to keep test output clean
        builder.Logging.ClearProviders();

        var app = builder.Build();
        app.Use((context, next) =>
        {
            Interlocked.Increment(ref _requestsReceived);
            return next(context);
        });

        if (alwaysFail)
        {
            // Return 500 Internal Server Error for all requests
            string[] methods = ["GET", "POST"];
            app.MapMethods("/{**catch-all}", methods, (HttpContext context) =>
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Results.Text("Internal Server Error");
            });
        }
        else
        {
            // Handle all requests with "Hello World"
            app.MapGet("/{**catch-all}", () => "Hello World");
            var lastId = 0;
            app.MapPost("/{**catch-all}", () => postsWithoutId ? Results.Text("Hello World") : Stored(ref lastId));
        }

        _host = app;
    }

    /// <summary>201 with the next id, as a reference service answers a stored event.</summary>
    private static IResult Stored(ref int lastId)
    {
        var id = Interlocked.Increment(ref lastId);
        var body = new { id };
        return Results.Json(body, statusCode: StatusCodes.Status201Created);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(TimeSpan.FromSeconds(2));
        await _host.DisposeAsync();
    }
}
