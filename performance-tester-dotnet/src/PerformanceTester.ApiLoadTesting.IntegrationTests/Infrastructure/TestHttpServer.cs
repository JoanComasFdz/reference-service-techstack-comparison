using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Simple HTTP server for testing API load testing functionality.
/// Returns "Hello World" for every GET, and 201 with a new <c>{"id": n}</c> for every POST, by default.
/// Can be configured to return error responses for testing abort scenarios.
/// Each test should use a different port to enable parallel execution.
/// Uses Kestrel (ASP.NET Core) for reliable cross-platform HTTP serving.
/// </summary>
public sealed class TestHttpServer : IDisposable
{
    private readonly IHost _host;
    private int _requestsReceived;

    public string BaseUrl { get; }

    /// <summary>How many requests the server has received.</summary>
    public int RequestsReceived => Volatile.Read(ref _requestsReceived);

    /// <summary>
    /// Creates a test HTTP server that returns 200 OK for all requests.
    /// </summary>
    /// <param name="port">Port to listen on.</param>
    public TestHttpServer(int port) : this(port, alwaysFail: false, postsWithoutId: false)
    {
    }

    /// <summary>
    /// Creates a test HTTP server with configurable behavior.
    /// </summary>
    /// <param name="port">Port to listen on.</param>
    /// <param name="alwaysFail">If true, returns 500 Internal Server Error for all requests.</param>
    /// <param name="postsWithoutId">If true, answers a POST like a GET: 200 "Hello World", without an id.</param>
    public TestHttpServer(int port, bool alwaysFail, bool postsWithoutId = false)
    {
        BaseUrl = $"http://localhost:{port}/";

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls(BaseUrl);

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

        // Start server and wait for it to be fully ready
        _host.StartAsync().Wait();

        // Give Kestrel an extra moment to fully bind and be ready for connections
        Thread.Sleep(500);
    }

    /// <summary>201 with the next id, as a reference service answers a stored event.</summary>
    private static IResult Stored(ref int lastId)
    {
        var id = Interlocked.Increment(ref lastId);
        var body = new { id };
        return Results.Json(body, statusCode: StatusCodes.Status201Created);
    }

    public void Dispose()
    {
        try
        {
            _host?.StopAsync(TimeSpan.FromSeconds(2)).Wait();
            _host?.Dispose();
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}
