using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Cli.Output;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Commands;

/// <summary>
/// The 'test' command runs a complete performance test against a service.
/// </summary>
public static class TestCommand
{
    internal static Command Create(LoadAppConfigurationDelegate loadConfiguration, RunWithHostDelegate runWithHost)
    {
        var eventsOption = new System.CommandLine.Option<int>("--events", "-e")
        {
            DefaultValueFactory = _ => 10000,
            Description = "Number of events to publish and consume (non-negative)"
        };

        var apiDurationOption = new System.CommandLine.Option<string>("--api-duration", "-d")
        {
            DefaultValueFactory = _ => "30s",
            Description = "API load test duration (e.g., 30s, 5m, 2h)"
        };

        var apiWorkersOption = new System.CommandLine.Option<int>("--api-workers", "-w")
        {
            DefaultValueFactory = _ => 1,
            Description = "Concurrent virtual users for k6 (1-1000)"
        };

        var portOption = new System.CommandLine.Option<int>("--port", "-p")
        {
            DefaultValueFactory = _ => 8080,
            Description = "Service port to test (1-65535)"
        };

        var databaseOption = new System.CommandLine.Option<string>("--database", "-b")
        {
            DefaultValueFactory = _ => "defaultdb",
            Description = "PostgreSQL database name for the service"
        };

        var resultsFolderOption = new System.CommandLine.Option<string>("--results-folder", "-r")
        {
            DefaultValueFactory = _ => "./test-results",
            Description = "Directory for test results"
        };

        var warmupEventsOption = new System.CommandLine.Option<int>("--warmup-events")
        {
            DefaultValueFactory = _ => 200,
            Description = "Events for warmup phase (0-10000)"
        };

        var warmupApiCallsOption = new System.CommandLine.Option<int>("--warmup-api-calls")
        {
            DefaultValueFactory = _ => 10,
            Description = "API calls during warmup (0-1000)"
        };

        var inactivityTimeoutOption = new System.CommandLine.Option<string>("--inactivity-timeout")
        {
            DefaultValueFactory = _ => "120s",
            Description = "Consumer inactivity timeout (e.g., 120s, 2m)"
        };

        var warmupInactivityTimeoutOption = new System.CommandLine.Option<string>("--warmup-inactivity-timeout")
        {
            DefaultValueFactory = _ => "30s",
            Description = "Warmup consumer inactivity timeout (e.g., 30s, 1m)"
        };

        // No default of their own: without them, the environment's containers (PERFTEST_RABBITMQ_CONTAINER, ...).
        var rabbitMqContainerOption = new System.CommandLine.Option<string>("--rabbitmq-container")
        {
            Description = "RabbitMQ Docker container name [default: $PERFTEST_RABBITMQ_CONTAINER, else performancetest-rabbitmq]"
        };

        var postgresContainerOption = new System.CommandLine.Option<string>("--postgres-container")
        {
            Description = "PostgreSQL Docker container name [default: $PERFTEST_POSTGRES_CONTAINER, else performancetest-postgres]"
        };

        var maxConsecutiveApiFailuresOption = new System.CommandLine.Option<int>("--max-api-failures")
        {
            DefaultValueFactory = _ => 3,
            Description = "Maximum consecutive API failures before aborting (0 = disabled)"
        };

        var command = new Command("test", "Run performance test against a service")
        {
            eventsOption,
            apiDurationOption,
            apiWorkersOption,
            portOption,
            databaseOption,
            resultsFolderOption,
            warmupEventsOption,
            warmupApiCallsOption,
            inactivityTimeoutOption,
            warmupInactivityTimeoutOption,
            rabbitMqContainerOption,
            postgresContainerOption,
            maxConsecutiveApiFailuresOption
        };

        command.SetAction((parseResult, cancellationToken) =>
        {
            var consoleWriter = new ConsoleWriter();

            // Everything is validated before a host starts: a rejected input shows only its reason.
            var appConfigResult = loadConfiguration();
            if (appConfigResult.IsFailure)
            {
                consoleWriter.WriteError($"Configuration error: {appConfigResult.FailureError}");
                return Task.FromResult(1);
            }

            var appConfig = appConfigResult.SuccessValue;

            // Parse and validate all CLI options into value objects (first failure short-circuits)
            var configResult =
                from EventCount in EventCount.Create(parseResult.GetValue(eventsOption))
                from ApiWorkers in WorkerCount.Create(parseResult.GetValue(apiWorkersOption))
                from ApiDuration in ApiDuration.Create(parseResult.GetValue(apiDurationOption)!)
                from ServicePort in Port.Create(parseResult.GetValue(portOption))
                from WarmupEvents in WarmupEventsCount.Create(parseResult.GetValue(warmupEventsOption))
                from WarmupApiCalls in WarmupApiCallsCount.Create(parseResult.GetValue(warmupApiCallsOption))
                from DatabaseName in DatabaseName.Create(parseResult.GetValue(databaseOption)!)
                from InactivityTimeout in InactivityTimeout.Create(parseResult.GetValue(inactivityTimeoutOption)!)
                from WarmupInactivityTimeout in InactivityTimeout.Create(parseResult.GetValue(warmupInactivityTimeoutOption)!)
                from ResultsFolder in ResultsOutputFolder.Create(parseResult.GetValue(resultsFolderOption)!)
                from RabbitMqContainer in parseResult.GetValue(rabbitMqContainerOption) is { } rabbitMqContainer
                    ? RabbitMqContainerName.Create(rabbitMqContainer)
                    : new Result<RabbitMqContainerName, string>.Success(appConfig.RabbitMqContainerName)
                from PostgresContainer in parseResult.GetValue(postgresContainerOption) is { } postgresContainer
                    ? PostgresContainerName.Create(postgresContainer)
                    : new Result<PostgresContainerName, string>.Success(appConfig.PostgresContainerName)
                from MaxConsecutiveApiFailures in MaxConsecutiveFailures.Create(parseResult.GetValue(maxConsecutiveApiFailuresOption))
                select new TestConfiguration(
                    EventCount,
                    ApiDuration,
                    ApiWorkers,
                    ServicePort,
                    WarmupEvents,
                    WarmupApiCalls,
                    DatabaseName,
                    ResultsFolder,
                    RabbitMqContainer,
                    PostgresContainer,
                    InactivityTimeout,
                    WarmupInactivityTimeout,
                    MaxConsecutiveApiFailures);

            if (configResult.IsFailure)
            {
                consoleWriter.WriteError(configResult.FailureError);
                return Task.FromResult(1);
            }

            var config = configResult.SuccessValue;

            return runWithHost(
                services =>
                {
                    // The containers the options chose are the ones monitored AND the ones reported.
                    services.AddOrchestration(
                        postgresConnectionString: appConfig.PostgresConnectionString,
                        rabbitMqConnectionString: appConfig.RabbitMqConnectionString,
                        rabbitMqContainerName: config.RabbitMqContainerName,
                        postgresContainerName: config.PostgresContainerName);
                    services.AddSingleton<ProgressReporter>();
                },
                (services, ct) => ExecuteAsync(
                    config,
                    services.GetRequiredService<ILogger<Program>>(),
                    consoleWriter,
                    services.GetRequiredService<ProgressReporter>(),
                    services,
                    ct),
                cancellationToken);
        });

        return command;
    }

    private static async Task<int> ExecuteAsync(
        TestConfiguration config,
        ILogger<Program> logger,
        ConsoleWriter consoleWriter,
        ProgressReporter progressReporter,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        try
        {
            // Display configuration
            consoleWriter.WriteHeader("Performance Test Configuration");
            consoleWriter.WriteConfigTable(config);
            consoleWriter.WriteLine();
            consoleWriter.WriteHeader("Running Performance Test");
            progressReporter.Initialize();

            var progressAdapter = new OrchestratorProgressAdapter(
                progressReporter,
                config.EventCount,
                config.ApiDuration);
            var runTest = services.GetRequiredService<RunPerformanceTestDelegate>();

            var result = await runTest(services, config, progressAdapter.Report, logger, cancellationToken);
            return result.Match(
                success: s =>
                {
                    progressReporter.Complete();
                    consoleWriter.WriteLine();
                    consoleWriter.WriteHeader("Test Results");
                    consoleWriter.WriteResultsTable(s.Value);
                    consoleWriter.WriteLine();
                    if (s.Value.Results.Phase3Api.WasAborted)
                    {
                        // The run still completes (its reports record the abort), but its API numbers are partial.
                        consoleWriter.WriteWarning(
                            $"API load test aborted after {config.MaxConsecutiveApiFailures.Value} consecutive failed requests");
                    }

                    consoleWriter.WriteSuccess($"Reports saved to: {config.ResultsFolder.Value}");
                    return 0;
                },
                failure: f =>
                {
                    progressReporter.SetPhaseStatus(PhaseStatus.Failed, message: f.Error.Message);
                    progressReporter.Complete();
                    consoleWriter.WriteError($"{f.Error.Phase} failed: {f.Error.Message}");
                    logger.LogError("Test failed in {Phase}: {Message}", f.Error.Phase, f.Error.Message);
                    return 3;
                });
        }
        catch (OperationCanceledException)
        {
            progressReporter.SetPhaseStatus(PhaseStatus.Cancelled);
            progressReporter.Complete();
            consoleWriter.WriteWarning("Test cancelled by user");
            return 130; // Standard exit code for SIGINT
        }
        catch (Exception ex)
        {
            progressReporter.SetPhaseStatus(PhaseStatus.Failed, message: ex.Message);
            progressReporter.Complete();
            consoleWriter.WriteError($"Unexpected error: {ex.Message}");
            logger.LogError(ex, "Unexpected error: {Message}", ex.Message);
            return 1;
        }
    }

}

