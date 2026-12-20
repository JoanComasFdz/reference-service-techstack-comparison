using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.IntegrationTesting.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// The ApiLoadTesting slice as production registers it, with its logs in the test output.
/// </summary>
public sealed class ApiLoadTestingFacade : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    public ApiLoadTestingFacade(ITestOutputHelper? output)
    {
        var services = new ServiceCollection();
        services.AddApiLoadTesting();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Information);
            if (output is not null)
            {
                builder.AddXunitOutput(output);
            }
        });
        _serviceProvider = services.BuildServiceProvider();
        Tester = _serviceProvider.GetRequiredService<ApiLoadTester>();
        Warmup = _serviceProvider.GetRequiredService<ApiWarmup>();
    }

    /// <summary>The slice's load tester.</summary>
    public ApiLoadTester Tester { get; }

    /// <summary>The slice's warmup caller.</summary>
    public ApiWarmup Warmup { get; }

    public void Dispose() => _serviceProvider.Dispose();
}
