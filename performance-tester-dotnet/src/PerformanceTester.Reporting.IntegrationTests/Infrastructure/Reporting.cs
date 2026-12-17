using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.IntegrationTesting.Logging;
using PerformanceTester.Reporting.Commands;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Facade class that wraps IHost and exposes Reporting services for testing.
/// This class encapsulates all DI setup logic and provides easy access to production services.
/// </summary>
public sealed class Reporting : IDisposable
{
    private IHost? _host;

    /// <summary>
    /// Logger for chart generation and other reporting operations.
    /// </summary>
    public ILogger Logger { get; private set; } = null!;

    /// <summary>
    /// Detects the machine the tests run on, as Orchestration does for a run's report.
    /// </summary>
    public ISystemInfoDetector SystemInfoDetector { get; private set; } = null!;

    /// <summary>
    /// Runs the detectors' commands (<c>lsblk</c>, PowerShell).
    /// </summary>
    internal CommandRunner CommandRunner { get; private set; } = null!;

    /// <summary>
    /// Report generator for creating JSON test reports.
    /// </summary>
    public ReportGenerator ReportGenerator { get; private set; } = null!;

    /// <summary>
    /// Comparison report generator for creating comparison reports from multiple test results.
    /// </summary>
    public ComparisonReportGenerator ComparisonReportGenerator { get; private set; } = null!;

    /// <summary>
    /// Reads reports back from a results folder.
    /// </summary>
    public TestReportLoader TestReportLoader { get; private set; } = null!;

    /// <summary>
    /// Draws charts.
    /// </summary>
    public ChartGenerator ChartGenerator { get; private set; } = null!;

    public Reporting(ITestOutputHelper? output = null)
    {
        var builder = Host.CreateApplicationBuilder();

        // Clear default logging providers
        builder.Logging.ClearProviders();

        // Add logging with xUnit output if available
        if (output != null)
        {
            builder.Logging.AddXunitOutput(output);
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
        }

        // Register Reporting services (uses OSPlatformDetector internally)
        builder.Services.AddReporting();

        _host = builder.Build();

        // Resolve services
        Logger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Reporting");
        SystemInfoDetector = _host.Services.GetRequiredService<ISystemInfoDetector>();
        CommandRunner = _host.Services.GetRequiredService<CommandRunner>();
        ReportGenerator = _host.Services.GetRequiredService<ReportGenerator>();
        ComparisonReportGenerator = _host.Services.GetRequiredService<ComparisonReportGenerator>();
        TestReportLoader = _host.Services.GetRequiredService<TestReportLoader>();
        ChartGenerator = _host.Services.GetRequiredService<ChartGenerator>();
    }

    public void Dispose()
    {
        _host?.Dispose();
        _host = null;
    }
}
