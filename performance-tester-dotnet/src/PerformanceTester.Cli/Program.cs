using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Cli.Commands;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Output;
using PerformanceTester.Functional;
using Serilog;

namespace PerformanceTester.Cli;

/// <summary>
/// Loads the CLI's configuration (appsettings.json and environment variables), validated.
/// </summary>
internal delegate Result<AppConfiguration, string> LoadAppConfigurationDelegate();

/// <summary>
/// Builds and starts a generic host with only the services a command needs, runs the command's action against
/// them, and stops the host. Returns the action's exit code.
/// </summary>
internal delegate Task<int> RunWithHostDelegate(
    Action<IServiceCollection> addServices,
    Func<IServiceProvider, CancellationToken, Task<int>> action,
    CancellationToken cancellationToken);

/// <summary>
/// CLI entry point for performance testing tool.
/// </summary>
/// <remarks>
/// A command validates its options and the configuration before any host starts, so a rejected input shows only
/// its reason, and it registers only the services it uses: <c>compare</c> never touches RabbitMQ or PostgreSQL.
/// </remarks>
public partial class Program
{
    private const string ConsoleTemplate = "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";

    public static async Task<int> Main(string[] args)
    {
        // Configure Serilog early for startup logging
        // Use progress-aware sink to coordinate with progress bar display
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Sink(new ProgressAwareConsoleSink(ConsoleTemplate))
            .CreateBootstrapLogger();

        try
        {
            Log.Information("Performance Tester starting...");

            var configuration = BuildConfiguration();
            var rootCommand = BuildRootCommand(configuration);

            // Parse and invoke (help, version and parse errors never build the host)
            return await rootCommand.Parse(args).InvokeAsync();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application terminated unexpectedly");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    private static RootCommand BuildRootCommand(IConfiguration configuration)
    {
        var rootCommand = new RootCommand("Performance testing tool for microservice comparison");

        RunWithHostDelegate runWithHost = (addServices, action, ct) => RunWithHostAsync(configuration, addServices, action, ct);

        // Add test command
        rootCommand.Subcommands.Add(TestCommand.Create(() => AppConfiguration.Load(configuration), runWithHost));

        // Add compare command
        rootCommand.Subcommands.Add(CompareCommand.Create(runWithHost));

        return rootCommand;
    }

    /// <summary>
    /// The CLI's configuration, by increasing precedence: environment variables without prefix (e.g.
    /// <c>RABBITMQ_HOST</c>, shared with the reference services), appsettings.json next to the executable (logging,
    /// connection string defaults), and <c>PERFTEST_</c> environment variables (e.g. <c>PERFTEST_RABBITMQ_HOST</c>).
    /// </summary>
    private static IConfiguration BuildConfiguration() =>
        new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables("PERFTEST_")
            .Build();

    /// <summary>
    /// Builds and starts the generic host, runs a command action against its services,
    /// then stops the host. Replaces the retired System.CommandLine.Hosting <c>UseHost</c>.
    /// </summary>
    private static async Task<int> RunWithHostAsync(
        IConfiguration configuration,
        Action<IServiceCollection> addServices,
        Func<IServiceProvider, CancellationToken, Task<int>> action,
        CancellationToken cancellationToken)
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(config => config.AddConfiguration(configuration))
            .UseSerilog((context, services, loggerConfig) =>
            {
                // File sink is configured in appsettings.json
                // Console uses our progress-aware sink to coordinate with progress bar
                loggerConfig
                    .ReadFrom.Configuration(context.Configuration)
                    .WriteTo.Sink(new ProgressAwareConsoleSink(ConsoleTemplate))
                    .Enrich.FromLogContext()
                    .Enrich.WithMachineName()
                    .Enrich.WithThreadId();
            })
            .ConfigureServices(addServices)
            .Build();

        await host.StartAsync(cancellationToken);
        try
        {
            return await action(host.Services, cancellationToken);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }
}
