using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting.Logging;

/// <summary>
/// The host builder every integration test facade starts from: no default logging providers, and, when the test
/// gives its output, every service log from Debug up written to it.
/// </summary>
public static class TestHosts
{
    /// <summary>A new host builder that logs to <paramref name="output"/>, or nowhere without it.</summary>
    public static HostApplicationBuilder CreateBuilder(ITestOutputHelper? output)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        if (output != null)
        {
            builder.Logging.AddXunitOutput(output);
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
        }

        return builder;
    }
}
