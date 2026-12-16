using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Cli.Commands;
using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Output;
using PerformanceTester.Orchestration;
using Serilog;

namespace PerformanceTester.Cli;

/// <summary>
/// Runs a command action inside a started generic host and returns its exit code.
/// </summary>
internal delegate Task<int> RunWithHostDelegate(
    Func<IServiceProvider, CancellationToken, Task<int>> action,
    CancellationToken cancellationToken);

/// <summary>
/// CLI entry point for performance testing tool.
/// </summary>
public partial class Program
{
    public static async Task<int> Main(string[] args)
    {
        // Configure Serilog early for startup logging
        // Use progress-aware sink to coordinate with progress bar display
        const string outputTemplate = "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Sink(new ProgressAwareConsoleSink(outputTemplate))
            .CreateBootstrapLogger();

        try
        {
            Log.Information("Performance Tester starting...");

            // Build command tree
            var rootCommand = BuildRootCommand();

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

    private static RootCommand BuildRootCommand()
    {
        var rootCommand = new RootCommand("Performance testing tool for microservice comparison");

        // Add test command
        rootCommand.Subcommands.Add(TestCommand.Create(RunWithHostAsync));

        // Add compare command
        rootCommand.Subcommands.Add(CompareCommand.Create(RunWithHostAsync));

        return rootCommand;
    }

    /// <summary>
    /// Builds and starts the generic host, runs a command action against its services,
    /// then stops the host. Replaces the retired System.CommandLine.Hosting <c>UseHost</c>.
    /// </summary>
    private static async Task<int> RunWithHostAsync(
        Func<IServiceProvider, CancellationToken, Task<int>> action,
        CancellationToken cancellationToken)
    {
        var hostBuilder = Host.CreateDefaultBuilder();
        ConfigureHost(hostBuilder);
        using var host = hostBuilder.Build();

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

    private static void ConfigureHost(IHostBuilder hostBuilder)
    {
        hostBuilder
            .ConfigureAppConfiguration((context, config) =>
            {
                config.SetBasePath(AppContext.BaseDirectory);
                config.AddJsonFile("appsettings.json", optional: true);
                config.AddEnvironmentVariables("PERFTEST_");
            })
            .UseSerilog((context, services, loggerConfig) =>
            {
                // File sink is configured in appsettings.json
                // Console uses our progress-aware sink to coordinate with progress bar
                const string consoleTemplate = "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";
                loggerConfig
                    .ReadFrom.Configuration(context.Configuration)
                    .WriteTo.Sink(new ProgressAwareConsoleSink(consoleTemplate))
                    .Enrich.FromLogContext()
                    .Enrich.WithMachineName()
                    .Enrich.WithThreadId();
            })
            .ConfigureServices((context, services) =>
            {
                // Load configuration (fail fast on invalid env vars)
                var loadResult = AppConfiguration.Load(context.Configuration);
                if (loadResult.IsFailure)
                {
                    throw new InvalidOperationException($"Configuration error: {loadResult.FailureError}");
                }

                var appConfig = loadResult.SuccessValue;
                services.AddSingleton(appConfig);

                // Register orchestration services (unwrap value objects at boundary)
                services.AddOrchestration(
                    postgresConnectionString: appConfig.PostgresConnectionString,
                    rabbitMqConnectionString: appConfig.RabbitMqConnectionString,
                    rabbitMqContainerName: appConfig.RabbitMqContainerName,
                    postgresContainerName: appConfig.PostgresContainerName);

                // Register CLI-specific services
                services.AddSingleton<ConsoleWriter>();
                services.AddSingleton<ProgressReporter>();
            });
    }
}
