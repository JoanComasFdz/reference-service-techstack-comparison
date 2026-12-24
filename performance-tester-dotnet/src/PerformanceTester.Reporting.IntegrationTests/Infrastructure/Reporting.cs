using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.IntegrationTesting.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Facade class that wraps IHost and exposes Reporting services for testing.
/// This class encapsulates all DI setup logic. Reporting's other classes are static: tests call them directly, and assert on this facade.
/// </summary>
public sealed class Reporting : IDisposable
{
    private IHost? _host;

    /// <summary>
    /// Logger for chart generation and other reporting operations.
    /// </summary>
    public ILogger Logger { get; private set; } = null!;

    /// <summary>
    /// Draws charts.
    /// </summary>
    public ChartGenerator ChartGenerator { get; private set; } = null!;

    public Reporting(ITestOutputHelper? output = null)
    {
        var builder = TestHosts.CreateBuilder(output);

        // Register Reporting services
        builder.Services.AddReporting();

        _host = builder.Build();

        // Resolve services
        Logger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Reporting");
        ChartGenerator = _host.Services.GetRequiredService<ChartGenerator>();
    }

    public void Dispose()
    {
        _host?.Dispose();
        _host = null;
    }
}
