using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Launching;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Builds and starts the service under test, pointed at the tester's PostgreSQL and RabbitMQ, and waits until it is
/// ready. What it starts is a <see cref="RunningService"/>, which the caller stops.
/// </summary>
public sealed partial class ServiceLauncher
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Building the service: {Command}")]
    private partial void LogBuildStepStarting(string command);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting the service: {Command} (output in {LogFile})")]
    private partial void LogServiceStarting(string command, ServiceLogFile logFile);

    [LoggerMessage(Level = LogLevel.Information, Message = "The service printed its ready line after {DurationSeconds:F1}s")]
    private partial void LogServiceReady(double durationSeconds);

    private readonly PostgresConnectionString _postgres;
    private readonly RabbitMqConnectionString _rabbitMq;
    private readonly CommandRunner _commands;
    private readonly ILogger<ServiceLauncher> _logger;
    private readonly ILoggerFactory _loggerFactory;

    internal ServiceLauncher(
        PostgresConnectionString postgres,
        RabbitMqConnectionString rabbitMq,
        CommandRunner commands,
        ILogger<ServiceLauncher> logger,
        ILoggerFactory loggerFactory)
    {
        _postgres = postgres;
        _rabbitMq = rabbitMq;
        _commands = commands;
        _logger = logger;
        _loggerFactory = loggerFactory;
    }

    /// <summary>
    /// Runs <paramref name="launch"/>'s build steps in order, then starts the service, every one with the launch's
    /// environment variables (placeholders filled in with where the tester's PostgreSQL and RabbitMQ are), their output
    /// written to <paramref name="logFile"/>. Then waits up to the launch's start timeout for its ready line, when it
    /// has one.
    /// </summary>
    /// <returns>
    /// The running service; or a failure when the log file can't be created, a build step can't be started or exits
    /// with an error, the service can't be started, exits before it is ready, or doesn't print its ready line in time.
    /// A service that failed is stopped first.
    /// </returns>
    /// <exception cref="OperationCanceledException">
    /// When <paramref name="cancellationToken"/> is cancelled; what was started is stopped first.
    /// </exception>
    public async Task<Result<RunningService, string>> LaunchAsync(
        ServiceLaunch launch,
        ServiceLogFile logFile,
        CancellationToken cancellationToken = default)
    {
        ServiceOutput output;
        try
        {
            output = ServiceOutput.Create(logFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<RunningService, string>.Failure($"Couldn't create the service's log file {logFile}: {ex.Message}");
        }

        var values = ConnectionValues.From(_postgres, _rabbitMq, launch.Database, launch.Port);
        var environment = launch.Environment
            .Select(setting => KeyValuePair.Create(setting.Name.Value, setting.Value.Render(values)))
            .ToList();
        Result<RunningService, string> started = new Result<RunningService, string>.Failure("The launch was cancelled");
        try
        {
            started = await (
                from built in BuildAsync(launch.Build, environment, output, cancellationToken)
                from service in StartAsync(launch, environment, output, logFile, cancellationToken)
                select service);
            return started;
        }
        finally
        {
            // Not cancellable: the log file is closed, whatever stopped the launch. A running service owns it.
            await started.TapFailureAsync(_ => output.DisposeAsync().AsTask());
        }
    }

    /// <summary>The build steps, in order: the first that fails skips the rest.</summary>
    private Task<Result<Unit, string>> BuildAsync(
        IReadOnlyList<LaunchCommand> steps,
        IReadOnlyList<KeyValuePair<string, string>> environment,
        ServiceOutput output,
        CancellationToken cancellationToken)
    {
        Result<Unit, string> nothingBuilt = new Result<Unit, string>.Success(Unit.Value);
        var first = Task.FromResult(nothingBuilt);
        return steps.Aggregate(
            first,
            (built, step) => from before in built
                             from done in BuildStepAsync(step, environment, output, cancellationToken)
                             select done);
    }

    private async Task<Result<Unit, string>> BuildStepAsync(
        LaunchCommand step,
        IReadOnlyList<KeyValuePair<string, string>> environment,
        ServiceOutput output,
        CancellationToken cancellationToken)
    {
        var shown = LaunchedProcess.Describe(step);
        LogBuildStepStarting(shown);
        var started = LaunchedProcess.Start(step, environment, output);
        return await started.Match(
            success => WaitForBuildStepAsync(success.Value, shown, cancellationToken),
            failure => FailAsync<Unit>(failure.Error));
    }

    private static async Task<Result<Unit, string>> WaitForBuildStepAsync(Process process, string shown, CancellationToken cancellationToken)
    {
        using (process)
        {
            try
            {
                await ProcessExit.WaitAsync(process, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            var exitCode = process.ExitCode;
            return exitCode == 0
                ? new Result<Unit, string>.Success(Unit.Value)
                : new Result<Unit, string>.Failure($"The build step {shown} exited with {exitCode.ToString(CultureInfo.InvariantCulture)}");
        }
    }

    private async Task<Result<RunningService, string>> StartAsync(
        ServiceLaunch launch,
        IReadOnlyList<KeyValuePair<string, string>> environment,
        ServiceOutput output,
        ServiceLogFile logFile,
        CancellationToken cancellationToken)
    {
        var shown = LaunchedProcess.Describe(launch.Start);
        LogServiceStarting(shown, logFile);
        launch.ReadyLine.Tap(output.WatchFor);
        var started = LaunchedProcess.Start(launch.Start, environment, output);
        return await started.Match(
            success => WaitUntilReadyAsync(success.Value, launch, output, logFile, cancellationToken),
            failure => FailAsync<RunningService>(failure.Error));
    }

    private async Task<Result<RunningService, string>> WaitUntilReadyAsync(
        Process process,
        ServiceLaunch launch,
        ServiceOutput output,
        ServiceLogFile logFile,
        CancellationToken cancellationToken)
    {
        var runningLogger = _loggerFactory.CreateLogger<RunningService>();
        var service = new RunningService(process, output, logFile, _commands, runningLogger);
        var startedAt = RunClock.UtcNow;
        Result<Unit, string> ready;
        try
        {
            ready = await launch.ReadyLine.Match(
                some => WaitForReadyLineAsync(process, output, some.Value, launch.StartTimeout, logFile, cancellationToken),
                none => SucceedWithoutWaitingAsync());
        }
        catch (OperationCanceledException)
        {
            await service.StopAsync();
            throw;
        }

        var readyAt = RunClock.UtcNow;
        var elapsed = readyAt - startedAt;
        return await ready.Match(
            success => SucceedReady(service, launch, elapsed),
            failure => FailAndStopAsync(service, failure.Error));
    }

    private Task<Result<RunningService, string>> SucceedReady(RunningService service, ServiceLaunch launch, TimeSpan elapsed)
    {
        launch.ReadyLine.Tap(_ => LogServiceReady(elapsed.TotalSeconds));
        var running = new Result<RunningService, string>.Success(service);
        return Task.FromResult<Result<RunningService, string>>(running);
    }

    private static Task<Result<T, string>> FailAsync<T>(string reason)
    {
        var failed = new Result<T, string>.Failure(reason);
        return Task.FromResult<Result<T, string>>(failed);
    }

    private static Task<Result<Unit, string>> SucceedWithoutWaitingAsync()
    {
        var ready = new Result<Unit, string>.Success(Unit.Value);
        return Task.FromResult<Result<Unit, string>>(ready);
    }

    private static async Task<Result<RunningService, string>> FailAndStopAsync(RunningService service, string reason)
    {
        await service.StopAsync();
        return new Result<RunningService, string>.Failure(reason);
    }

    private static async Task<Result<Unit, string>> WaitForReadyLineAsync(
        Process process,
        ServiceOutput output,
        ReadyLine readyLine,
        StartTimeout timeout,
        ServiceLogFile logFile,
        CancellationToken cancellationToken)
    {
        var exited = ProcessExit.WaitAsync(process, cancellationToken);
        var expired = Task.Delay(timeout.Value, cancellationToken);
        var first = await Task.WhenAny(output.Ready, exited, expired);
        cancellationToken.ThrowIfCancellationRequested();
        if (first == output.Ready)
        {
            return new Result<Unit, string>.Success(Unit.Value);
        }

        return first == exited
            ? new Result<Unit, string>.Failure($"The service exited with {process.ExitCode.ToString(CultureInfo.InvariantCulture)} before printing '{readyLine}'; its output is in {logFile}")
            : new Result<Unit, string>.Failure($"The service didn't print '{readyLine}' within {timeout}; its output is in {logFile}");
    }
}
