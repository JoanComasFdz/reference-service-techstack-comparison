using System.CommandLine;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Hosting;
using PerformanceTester.Cli.Progress;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Orchestration;
using FlagOption = System.CommandLine.Option<bool>;
using NumberOption = System.CommandLine.Option<int>;
using OptionalText = PerformanceTester.Functional.Option<string>;
using TextOption = System.CommandLine.Option<string>;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The <c>test</c> command: runs a complete performance test against a service.
/// </summary>
/// <remarks>
/// Shell: gathers the options, parses them with the configuration (<see cref="TestOptions.Parse"/>, pure), then either
/// shows why they were rejected or runs the <see cref="Orchestrator"/> in a host built for it and shows the run. Everything is validated before a host is built,
/// so rejected input shows only the reasons, every one at once.
/// </remarks>
internal sealed class TestCommand : Command
{
    private readonly NumberOption _events = new("--events", "-e")
    {
        DefaultValueFactory = _ => 10000,
        Description = "Number of events to publish and consume (non-negative)"
    };

    private readonly TextOption _apiDuration = new("--api-duration", "-d")
    {
        DefaultValueFactory = _ => "30s",
        Description = "API test duration (e.g., 30s, 5m, 2h)"
    };

    private readonly NumberOption _apiWorkers = new("--api-workers", "-w")
    {
        DefaultValueFactory = _ => 1,
        Description = "Concurrent virtual users for k6 (1-1000)"
    };

    private readonly NumberOption _port = new("--port", "-p")
    {
        DefaultValueFactory = _ => 8080,
        Description = "Service port to test (1-65535)"
    };

    // Required, with no default: no database name fits every service. Checked with the other options, so a missing
    // one is rejected like an invalid one.
    private readonly TextOption _database = new("--database", "-b")
    {
        Description = "PostgreSQL database name for the service (required, e.g. go_db)"
    };

    private readonly TextOption _resultsFolder = new("--results-folder", "-r")
    {
        DefaultValueFactory = _ => "./test-results",
        Description = "Directory for test results"
    };

    private readonly NumberOption _warmupEvents = new("--warmup-events")
    {
        DefaultValueFactory = _ => 30000,
        Description = "Most events the warmup publishes; it stops sooner once the event rate is steady (0-100000)"
    };

    private readonly NumberOption _warmupApiCalls = new("--warmup-api-calls")
    {
        DefaultValueFactory = _ => 60000,
        Description = "Most calls the warmup makes to each API; it stops sooner once the rate is steady (0-200000)"
    };

    private readonly FlagOption _warmupFixed = new("--warmup-fixed")
    {
        Description = "Always run the whole warmup (--warmup-events, --warmup-api-calls), without stopping once the rate is steady"
    };

    private readonly TextOption _inactivityTimeout = new("--inactivity-timeout")
    {
        DefaultValueFactory = _ => "120s",
        Description = "Consumer inactivity timeout (e.g., 120s, 2m)"
    };

    private readonly TextOption _warmupInactivityTimeout = new("--warmup-inactivity-timeout")
    {
        DefaultValueFactory = _ => "30s",
        Description = "Warmup consumer inactivity timeout (e.g., 30s, 1m)"
    };

    // No default of their own: without them, the configuration's containers (PERFTEST_RABBITMQ_CONTAINER, ...).
    private readonly TextOption _rabbitMqContainer = new("--rabbitmq-container")
    {
        Description = "RabbitMQ Docker container name [default: $PERFTEST_RABBITMQ_CONTAINER, else performancetest-rabbitmq]"
    };

    private readonly TextOption _postgresContainer = new("--postgres-container")
    {
        Description = "PostgreSQL Docker container name [default: $PERFTEST_POSTGRES_CONTAINER, else performancetest-postgres]"
    };

    private readonly NumberOption _maxApiFailures = new("--max-api-failures")
    {
        DefaultValueFactory = _ => 3,
        Description = "Maximum consecutive API failures before aborting (0 = disabled)"
    };

    // No default: without it, the reference service's profile, built into the tester.
    private readonly TextOption _profile = new("--profile")
    {
        Description = "Service profile file (YAML): the events to publish and wait for, the APIs to call, and optionally how to build, start and seed the service [default: the reference service's]"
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
        Options.Add(_profile);
        SetAction(RunAsync);
    }

    private async Task<int> RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        var typed = Gather(parseResult);
        var request = TestOptions.Parse(_configuration, typed);
        var exitCode = await request.Match(
            success => RunTestAsync(success.Value, cancellationToken),
            failure => ShowRejectedAsync(failure.Error));
        return (int)exitCode;
    }

    /// <summary>
    /// The options' values, and the text of the profile file <c>--profile</c> names; text comes from outside, so it is
    /// cleaned here, where it enters.
    /// </summary>
    private TestOptionValues Gather(ParseResult parseResult)
    {
        var events = parseResult.GetValue(_events);
        var apiDuration = ReadText(parseResult, _apiDuration);
        var apiWorkers = parseResult.GetValue(_apiWorkers);
        var port = parseResult.GetValue(_port);
        var database = ReadOptionalText(parseResult, _database);
        var resultsFolder = ReadText(parseResult, _resultsFolder);
        var warmupEvents = parseResult.GetValue(_warmupEvents);
        var warmupApiCalls = parseResult.GetValue(_warmupApiCalls);
        var warmupFixed = parseResult.GetValue(_warmupFixed);
        var inactivityTimeout = ReadText(parseResult, _inactivityTimeout);
        var warmupInactivityTimeout = ReadText(parseResult, _warmupInactivityTimeout);
        var rabbitMqContainer = ReadOptionalText(parseResult, _rabbitMqContainer);
        var postgresContainer = ReadOptionalText(parseResult, _postgresContainer);
        var maxApiFailures = parseResult.GetValue(_maxApiFailures);
        var profilePath = ReadOptionalText(parseResult, _profile);
        var profile = profilePath.Select(ReadProfile);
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
            maxApiFailures,
            profile);
    }

    /// <summary>
    /// The profile file's text and its folder, or why it couldn't be read. The text isn't cleaned of control characters:
    /// YAML's line breaks and indentation are its structure, and YAML rejects the other control characters. The mistakes
    /// found in it are cleaned before they are shown (<see cref="TestOptions"/>). Read once, before the run: it is a few
    /// kilobytes.
    /// </summary>
    private static Result<ProfileFile, string> ReadProfile(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            var fullPath = Path.GetFullPath(path);
            var folder = Path.GetDirectoryName(fullPath) ?? fullPath;
            var file = new ProfileFile(text, folder);
            return new Result<ProfileFile, string>.Success(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var reason = ControlCharacters.Clean(exception.Message);
            return new Result<ProfileFile, string>.Failure($"Could not read the profile {path}: {reason}");
        }
    }

    // An option with a default always has a value.
    private static string ReadText(ParseResult parseResult, TextOption option)
    {
        var value = parseResult.GetValue(option)!;
        return ControlCharacters.Clean(value);
    }

    // System.CommandLine gives null for an option without a default that wasn't typed.
    private static OptionalText ReadOptionalText(ParseResult parseResult, TextOption option)
    {
        var value = parseResult.GetValue(option);
        if (value is null)
        {
            return new OptionalText.None();
        }

        var cleaned = ControlCharacters.Clean(value);
        return new OptionalText.Some(cleaned);
    }

    private Task<ExitCode> RunTestAsync(TestRequest request, CancellationToken cancellationToken) =>
        _host.RunAsync<Orchestrator>(
            services => services.AddTestRun(request),
            orchestrator => ShowTestAsync(orchestrator, request.Test, cancellationToken));

    /// <summary>
    /// Runs the test <paramref name="config"/> describes and shows it: the settings, the progress line while it runs,
    /// then the results or why it stopped (the pure <see cref="TestOutput"/> and <see cref="ProgressBar"/> decide what
    /// to write). The Orchestrator logs a failure itself.
    /// </summary>
    private async Task<ExitCode> ShowTestAsync(Orchestrator orchestrator, TestConfiguration config, CancellationToken cancellationToken)
    {
        var configuration = TestOutput.DescribeConfiguration(config);
        _screen.Print(configuration);
        var start = new ScreenCommand.StartProgress();
        _screen.Apply(start);
        TestOutcome outcome;
        try
        {
            outcome = await MeasureAsync(orchestrator, config, cancellationToken);
        }
        finally
        {
            // Whatever ended the run, the progress line goes before anything else is written.
            var stop = new ScreenCommand.StopProgress();
            _screen.Apply(stop);
        }

        var ending = TestOutput.DescribeEnding(outcome, config);
        _screen.Print(ending.Lines);
        return ending.ExitCode;
    }

    /// <summary>
    /// The run, as an outcome. Cancelling throws out of the orchestrator (after its teardown): caught here, once, as
    /// <see cref="TestOutcome.Cancelled"/>.
    /// </summary>
    private async Task<TestOutcome> MeasureAsync(Orchestrator orchestrator, TestConfiguration config, CancellationToken cancellationToken)
    {
        try
        {
            var run = await orchestrator.RunAsync(config, ShowProgress, cancellationToken);
            return run.Match<TestOutcome>(
                measured => new TestOutcome.Measured(measured.Value.Report, measured.Value.Warnings),
                failure => new TestOutcome.Failed(failure.Error));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new TestOutcome.Cancelled();
        }
    }

    private void ShowProgress(TestRunProgress progress)
    {
        var command = ProgressBar.Render(progress);
        command.Tap(_screen.Apply);
    }

    private Task<ExitCode> ShowRejectedAsync(IReadOnlyList<string> reasons)
    {
        var ending = TestOutput.DescribeRejected(reasons);
        _screen.Print(ending.Lines);
        return Task.FromResult(ending.ExitCode);
    }
}
