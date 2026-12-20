using Microsoft.Extensions.DependencyInjection;
using PerformanceTester.Cli.Comparing;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Orchestration;
using PerformanceTester.Reporting;

namespace PerformanceTester.Cli.Hosting;

/// <summary>
/// The services each command's host registers: only what that command uses.
/// </summary>
internal static class ServiceCollectionExtensions
{
    /// <summary>
    /// The test run: every slice through Orchestration, and <see cref="TestRunner"/>. The containers the options chose
    /// are the ones monitored and the ones reported.
    /// </summary>
    public static IServiceCollection AddTestRunner(this IServiceCollection services, TestRequest request)
    {
        services.AddOrchestration(
            postgresConnectionString: request.Configuration.PostgresConnectionString,
            rabbitMqConnectionString: request.Configuration.RabbitMqConnectionString,
            rabbitMqManagementPort: request.Configuration.RabbitMqManagementPort,
            rabbitMqContainerName: request.Test.RabbitMqContainerName,
            postgresContainerName: request.Test.PostgresContainerName);
        services.AddSingleton<TestRunner>();
        return services;
    }

    /// <summary>
    /// The comparison: Reporting only, never RabbitMQ or PostgreSQL, and <see cref="ComparisonRunner"/>.
    /// </summary>
    public static IServiceCollection AddComparisonRunner(this IServiceCollection services)
    {
        services.AddReporting();
        services.AddSingleton<ComparisonRunner>();
        return services;
    }
}
