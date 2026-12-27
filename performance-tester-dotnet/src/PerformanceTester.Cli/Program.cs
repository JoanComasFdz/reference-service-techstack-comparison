using System.CommandLine;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using PerformanceTester.Cli.Comparing;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Hosting;
using PerformanceTester.Cli.Logging;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Functional;
using Serilog;
using Serilog.Debugging;

namespace PerformanceTester.Cli;

/// <summary>
/// The CLI's entry point: <c>performance-tester test</c> and <c>performance-tester compare</c>.
/// </summary>
/// <remarks>
/// Shell. Reads the configuration once, parses it (pure), builds the commands and lets System.CommandLine run the one
/// typed. A command validates its options and the configuration before any host is built, so a rejected input shows
/// only its reason, and it registers only the services it uses: <c>compare</c> never touches RabbitMQ or PostgreSQL.
/// Help, version and parse errors never build a host.
/// </remarks>
public static class Program
{
    /// <summary>
    /// How long a command may take to finish after Ctrl+C (or SIGTERM) before the process ends anyway. Long enough for
    /// a test run's Teardown (disconnecting RabbitMQ) and its "cancelled" lines; System.CommandLine's default of 2 s
    /// cut them off.
    /// </summary>
    private static readonly TimeSpan CancellationGrace = TimeSpan.FromSeconds(30);

    public static async Task<int> Main(string[] args)
    {
        // English on every machine: System.CommandLine would otherwise translate its own help headings and messages
        // into the machine's language ("Optionen:" on a German one), around the CLI's English texts.
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        // One console for the whole process: the commands' lines go through it, so a test run's progress line stays at
        // the bottom. The log goes to its file only (appsettings.json), never to the console.
        var screen = new ConsoleScreen();
        // A reloadable logger, which the command's host configures: the host then leaves closing it to
        // CloseLogAsync, which catches a last write that fails, instead of closing it when it is disposed.
        Log.Logger = new LoggerConfiguration().CreateBootstrapLogger();

        // A log that can't be written never ends the command: Serilog drops the line and reports it here, and the
        // user is told once, at the end, on standard error.
        var logFailures = new LogWriteFailures();
        SelfLog.Enable(logFailures.Record);
        int exitCode;
        try
        {
            var configuration = ReadConfiguration();
            exitCode = await configuration.Match(
                success => RunAsync(args, success.Value, screen),
                failure => ShowUnreadableAsync(failure.Error, screen));
        }
        finally
        {
            await CloseLogAsync(logFailures);
        }

        var failure = logFailures.First;
        var warning = failure.Select(IncompleteLog.Describe);
        warning.Tap(screen.PrintToStandardError);
        return exitCode;
    }

    /// <summary>
    /// Writes what the log still holds and closes its file. Serilog catches a sink's failure while the command logs, but
    /// not while it closes: a full disk fails the last write here (an <see cref="IOException"/>), after the command has
    /// done its work. That failure is recorded like the others, and the command's exit code stands.
    /// </summary>
    private static async Task CloseLogAsync(LogWriteFailures logFailures)
    {
        try
        {
            await Log.CloseAndFlushAsync();
        }
        catch (IOException ex)
        {
            logFailures.Record(ex.Message);
        }
    }

    private static Task<int> RunAsync(string[] args, IConfiguration configuration, ConsoleScreen screen)
    {
        var values = ReadValues(configuration);
        var appConfiguration = AppConfiguration.Parse(values);
        var host = new CommandHost(configuration, screen);
        var test = new TestCommand(host, screen, appConfiguration);
        var compare = new CompareCommand(screen);
        var rootCommand = new RootCommand("Performance testing tool for microservice comparison");
        rootCommand.Subcommands.Add(test);
        rootCommand.Subcommands.Add(compare);
        var parsed = rootCommand.Parse(args);
        var invocation = new InvocationConfiguration { ProcessTerminationTimeout = CancellationGrace };
        return parsed.InvokeAsync(invocation);
    }

    /// <summary>
    /// The CLI's configuration, by increasing precedence: environment variables without prefix (e.g.
    /// <c>RABBITMQ_HOST</c>, shared with the reference services), appsettings.json next to the executable (logging),
    /// and <c>PERFTEST_</c> environment variables (e.g. <c>PERFTEST_RABBITMQ_HOST</c>). An appsettings.json that isn't
    /// valid JSON is a failure, with the reason.
    /// </summary>
    private static Result<IConfiguration, string> ReadConfiguration()
    {
        try
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true)
                .AddEnvironmentVariables("PERFTEST_")
                .Build();
            return new Result<IConfiguration, string>.Success(configuration);
        }
        catch (InvalidDataException ex)
        {
            return new Result<IConfiguration, string>.Failure(ex.Message);
        }
    }

    /// <summary>Every value the configuration has, by key, ignoring case as configuration keys do.</summary>
    private static IReadOnlyDictionary<string, string> ReadValues(IConfiguration configuration) =>
        configuration.AsEnumerable()
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value!, StringComparer.OrdinalIgnoreCase);

    private static Task<int> ShowUnreadableAsync(string reason, ConsoleScreen screen)
    {
        IReadOnlyList<string> reasons = [$"Configuration error: {reason}"];
        var ending = TestOutput.DescribeRejected(reasons);
        screen.Print(ending.Lines);
        var exitCode = (int)ending.ExitCode;
        return Task.FromResult(exitCode);
    }
}
