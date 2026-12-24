using Microsoft.Extensions.DependencyInjection;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Hosting;

/// <summary>
/// The services a command's host registers: only what that command uses. Only <c>test</c> needs a host; <c>compare</c>
/// calls Reporting's static classes.
/// </summary>
internal static class ServiceCollectionExtensions
{
    /// <summary>
    /// The test run: every slice through Orchestration, which registers the <see cref="Orchestrator"/> the
    /// <c>test</c> command runs. The containers the options chose are the ones monitored and the ones reported.
    /// </summary>
    public static IServiceCollection AddTestRun(this IServiceCollection services, TestRequest request)
    {
        services.AddOrchestration(
            postgres: request.Configuration.Postgres,
            rabbitMqConnectionString: request.Configuration.RabbitMqConnectionString,
            rabbitMqManagementPort: request.Configuration.RabbitMqManagementPort,
            containers: request.Test.Containers);
        return services;
    }
}
