using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Screen;
using Serilog;

namespace PerformanceTester.Cli.Hosting;

/// <summary>
/// The generic host a command runs in: built with only the services that command uses. Shell.
/// </summary>
/// <remarks>
/// The CLI's composition root: the one place outside a <c>ServiceCollectionExtensions</c> that resolves a service,
/// the command's runner. The configuration and the console are the process's, so they are constructor parameters;
/// the services and the runner are each command's, so they are parameters of <see cref="RunAsync{TRunner}"/>.
/// </remarks>
internal sealed class CommandHost
{
    private readonly IConfiguration _configuration;
    private readonly ConsoleScreen _screen;

    public CommandHost(IConfiguration configuration, ConsoleScreen screen)
    {
        _configuration = configuration;
        _screen = screen;
    }

    /// <summary>
    /// Builds a host with <paramref name="addServices"/> (which registers <typeparamref name="TRunner"/>) and runs
    /// <paramref name="run"/> on the runner. The host is never started: no command has a hosted service (the
    /// Orchestrator connects the event consumer in Setup and disconnects it in Teardown). It gives the command its
    /// configuration, log and services, and disposing it disposes them.
    /// </summary>
    public async Task<ExitCode> RunAsync<TRunner>(
        Action<IServiceCollection> addServices,
        Func<TRunner, Task<ExitCode>> run)
        where TRunner : notnull
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(config => config.AddConfiguration(_configuration))
            .UseSerilog((context, services, loggerConfig) => ConfigureLog(context.Configuration, loggerConfig))
            .ConfigureServices(services =>
            {
                services.AddSingleton(_screen);
                addServices(services);
            })
            .Build();

        var runner = host.Services.GetRequiredService<TRunner>();
        return await run(runner);
    }

    /// <summary>
    /// The file sink comes from appsettings.json; the console goes through the <see cref="ConsoleScreen"/>, above the
    /// progress line.
    /// </summary>
    private void ConfigureLog(IConfiguration configuration, LoggerConfiguration loggerConfig)
    {
        var sink = new ProgressAwareConsoleSink(_screen);
        loggerConfig
            .ReadFrom.Configuration(configuration)
            .WriteTo.Sink(sink)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithThreadId();
    }
}
