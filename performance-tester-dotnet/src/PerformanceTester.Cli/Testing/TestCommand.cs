using System.CommandLine;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Hosting;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The <c>test</c> command: runs a complete performance test against a service.
/// </summary>
/// <remarks>
/// Shell: gathers the options, parses them with the configuration (<see cref="TestOptions.Parse"/>, pure), then either
/// shows why they were rejected or runs the test in a host built for it. Everything is validated before a host starts,
/// so rejected input shows only the reasons, every one at once.
/// </remarks>
internal sealed class TestCommand : Command
{
    private readonly System.CommandLine.Option<int> _events = new("--events", "-e")
    {
        DefaultValueFactory = _ => 10000,
        Description = "Number of events to publish and consume (non-negative)"
    };

    private readonly System.CommandLine.Option<string> _apiDuration = new("--api-duration", "-d")
    {
        DefaultValueFactory = _ => "30s",
        Description = "API load test duration (e.g., 30s, 5m, 2h)"
    };

    private readonly System.CommandLine.Option<int> _apiWorkers = new("--api-workers", "-w")
    {
        DefaultValueFactory = _ => 1,
        Description = "Concurrent virtual users for k6 (1-1000)"
    };

    private readonly System.CommandLine.Option<int> _port = new("--port", "-p")
    {
        DefaultValueFactory = _ => 8080,
        Description = "Service port to test (1-65535)"
    };

    // Required, with no default: no database name fits every service. Checked with the other options, so a missing
    // one is rejected like an invalid one.
    private readonly System.CommandLine.Option<string> _database = new("--database", "-b")
    {
        Description = "PostgreSQL database name for the service (required, e.g. go_db)"
    };

    private readonly System.CommandLine.Option<string> _resultsFolder = new("--results-folder", "-r")
    {
        DefaultValueFactory = _ => "./test-results",
        Description = "Directory for test results"
    };

    private readonly System.CommandLine.Option<int> _warmupEvents = new("--warmup-events")
    {
        DefaultValueFactory = _ => 30000,
        Description = "Most events the warmup publishes; it stops sooner once the event rate is steady (0-100000)"
    };

    private readonly System.CommandLine.Option<int> _warmupApiCalls = new("--warmup-api-calls")
    {
        DefaultValueFactory = _ => 60000,
        Description = "Most calls the warmup makes to each API; it stops sooner once the rate is steady (0-200000)"
    };

    private readonly System.CommandLine.Option<bool> _warmupFixed = new("--warmup-fixed")
    {
        Description = "Always run the whole warmup (--warmup-events, --warmup-api-calls), without stopping once the rate is steady"
    };

    private readonly System.CommandLine.Option<string> _inactivityTimeout = new("--inactivity-timeout")
    {
        DefaultValueFactory = _ => "120s",
        Description = "Consumer inactivity timeout (e.g., 120s, 2m)"
    };

    private readonly System.CommandLine.Option<string> _warmupInactivityTimeout = new("--warmup-inactivity-timeout")
    {
        DefaultValueFactory = _ => "30s",
        Description = "Warmup consumer inactivity timeout (e.g., 30s, 1m)"
    };

    // No default of their own: without them, the configuration's containers (PERFTEST_RABBITMQ_CONTAINER, ...).
    private readonly System.CommandLine.Option<string> _rabbitMqContainer = new("--rabbitmq-container")
    {
        Description = "RabbitMQ Docker container name [default: $PERFTEST_RABBITMQ_CONTAINER, else performancetest-rabbitmq]"
    };

    private readonly System.CommandLine.Option<string> _postgresContainer = new("--postgres-container")
    {
        Description = "PostgreSQL Docker container name [default: $PERFTEST_POSTGRES_CONTAINER, else performancetest-postgres]"
    };

    private readonly System.CommandLine.Option<int> _maxApiFailures = new("--max-api-failures")
    {
        DefaultValueFactory = _ => 3,
        Description = "Maximum consecutive API failures before aborting (0 = disabled)"
    };

    private readonly CommandHost _host;
    private readonly ConsoleScreen _screen;
    private readonly Result<AppConfiguration, IReadOnlyList<string>> _configuration;

    /// <param name="configuration">The configuration, parsed once when the CLI starts: it is fixed for the process.</param>
    public TestCommand(CommandHost host, ConsoleScreen screen, Result<AppConfiguration, IReadOnlyList<string>> configuration)
        : base("test", "Run performance test against a service")
    {
        _host = host;
        _screen = screen;
        _configuration = configuration;
        Options.Add(_events);
        Options.Add(_apiDuration);
        Options.Add(_apiWorkers);
        Options.Add(_port);
        Options.Add(_database);
        Options.Add(_resultsFolder);
        Options.Add(_warmupEvents);
        Options.Add(_warmupApiCalls);
        Options.Add(_warmupFixed);
        Options.Add(_inactivityTimeout);
        Options.Add(_warmupInactivityTimeout);
        Options.Add(_rabbitMqContainer);
        Options.Add(_postgresContainer);
        Options.Add(_maxApiFailures);
        SetAction(RunAsync);
    }

    private async Task<int> RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        var typed = Gather(parseResult);
        var request = TestOptions.Parse(_configuration, typed);
        var exitCode = await request.Match(
            success => RunTestAsync(success.Value, cancellationToken),
            failure => RejectedAsync(failure.Error));
        return (int)exitCode;
    }

    /// <summary>The options' values; text comes from outside, so it is cleaned here, where it enters.</summary>
    private TestOptionValues Gather(ParseResult parseResult)
    {
        var events = parseResult.GetValue(_events);
        var apiDuration = Text(parseResult, _apiDuration);
        var apiWorkers = parseResult.GetValue(_apiWorkers);
        var port = parseResult.GetValue(_port);
        var database = OptionalText(parseResult, _database);
        var resultsFolder = Text(parseResult, _resultsFolder);
        var warmupEvents = parseResult.GetValue(_warmupEvents);
        var warmupApiCalls = parseResult.GetValue(_warmupApiCalls);
        var warmupFixed = parseResult.GetValue(_warmupFixed);
        var inactivityTimeout = Text(parseResult, _inactivityTimeout);
        var warmupInactivityTimeout = Text(parseResult, _warmupInactivityTimeout);
        var rabbitMqContainer = OptionalText(parseResult, _rabbitMqContainer);
        var postgresContainer = OptionalText(parseResult, _postgresContainer);
        var maxApiFailures = parseResult.GetValue(_maxApiFailures);
        return new TestOptionValues(
            events,
            apiDuration,
            apiWorkers,
            port,
            database,
            resultsFolder,
            warmupEvents,
            warmupApiCalls,
            warmupFixed,
            inactivityTimeout,
            warmupInactivityTimeout,
            rabbitMqContainer,
            postgresContainer,
            maxApiFailures);
    }

    // An option with a default always has a value.
    private static string Text(ParseResult parseResult, System.CommandLine.Option<string> option)
    {
        var value = parseResult.GetValue(option)!;
        return ControlCharacters.Clean(value);
    }

    // System.CommandLine gives null for an option without a default that wasn't typed.
    private static Functional.Option<string> OptionalText(ParseResult parseResult, System.CommandLine.Option<string> option)
    {
        var value = parseResult.GetValue(option);
        if (value is null)
        {
            return new Functional.Option<string>.None();
        }

        var cleaned = ControlCharacters.Clean(value);
        return new Functional.Option<string>.Some(cleaned);
    }

    private Task<ExitCode> RunTestAsync(TestRequest request, CancellationToken cancellationToken) =>
        _host.RunAsync<TestRunner>(
            services => services.AddTestRunner(request),
            runner => runner.RunAsync(request.Test, cancellationToken));

    private Task<ExitCode> RejectedAsync(IReadOnlyList<string> reasons)
    {
        var ending = TestOutput.Rejected(reasons);
        _screen.Print(ending.Lines);
        return Task.FromResult(ending.ExitCode);
    }
}
