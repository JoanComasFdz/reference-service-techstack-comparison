using System.CommandLine;
using PerformanceTester.Functional;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Cli.Output;
using PerformanceTester.Orchestration;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Commands;

/// <summary>
/// The 'test' command runs a complete performance test against a service.
/// </summary>
public static class TestCommand
{
    internal static Command Create(RunWithHostDelegate runWithHost)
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

        var rabbitMqContainerOption = new System.CommandLine.Option<string>("--rabbitmq-container")
        {
            DefaultValueFactory = _ => "performancetest-rabbitmq",
            Description = "RabbitMQ Docker container name"
        };

        var postgresContainerOption = new System.CommandLine.Option<string>("--postgres-container")
        {
            DefaultValueFactory = _ => "performancetest-postgres",
            Description = "PostgreSQL Docker container name"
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

        command.SetAction((parseResult, cancellationToken) => runWithHost(async (services, ct) =>
        {
            var consoleWriter = services.GetRequiredService<ConsoleWriter>();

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
                from RabbitMqContainer in RabbitMqContainerName.Create(parseResult.GetValue(rabbitMqContainerOption)!)
                from PostgresContainer in PostgresContainerName.Create(parseResult.GetValue(postgresContainerOption)!)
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
                return 1;
            }

            return await ExecuteAsync(
                configResult.SuccessValue,
                services.GetRequiredService<ILogger<Program>>(),
                consoleWriter,
                services.GetRequiredService<ProgressReporter>(),
                services,
                ct);
        }, cancellationToken));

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
                    consoleWriter.WriteSuccess($"Reports saved to: {config.ResultsFolder}");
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

