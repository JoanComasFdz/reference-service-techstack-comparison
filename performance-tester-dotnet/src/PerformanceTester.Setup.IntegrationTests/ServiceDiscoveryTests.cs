using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Setup.IntegrationTests;

public sealed class ServiceDiscoveryTests(ITestOutputHelper output) : IntegrationTest(output)
{
    [Fact]
    public async Task FindProcessIdAsync_WhenServiceIsRunning_ShouldReturnProcessId()
    {
        // Arrange - Start a TCP listener on an available port
        var testPortNumber = System.OS.StartProcessOnPort(); // OS assigns available port
        var testPort = Port.Parse(testPortNumber).OrThrow();

        try
        {
            // Act - Should find the current process (listener runs in this test process)
            await Asserting.That(System.ServiceDiscovery)
                .FindsCurrentProcessOnPort(testPort, TimeSpan.FromSeconds(5));
        }
        finally
        {
            // Cleanup
            System.OS.StopProcessOnPort(testPortNumber);
        }
    }

    [Fact]
    public async Task FindProcessIdAsync_WhenAClientIsConnected_ShouldReturnTheListeningProcess()
    {
        // Another process listens, and this one connects to it as a client: both use the port, and this one has the
        // lower process ID, so a query that lists clients too would name this process first.
        using var listener = StartListenerProcess();
        var portLine = await listener.StandardOutput.ReadLineAsync();
        var portNumber = int.Parse(portLine!, CultureInfo.InvariantCulture);
        var port = Port.Parse(portNumber).OrThrow();
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, portNumber);

        try
        {
            await Asserting.That(System.ServiceDiscovery)
                .FindsProcessOnPort(port, listener.Id, TimeSpan.FromSeconds(5));
        }
        finally
        {
            listener.Kill();
            await listener.WaitForExitAsync();
        }
    }

    /// <summary>A Python process that listens on a free port, prints it, and waits.</summary>
    private static Process StartListenerProcess()
    {
        const string script = "import socket, time\n"
            + "s = socket.socket()\n"
            + "s.bind(('127.0.0.1', 0))\n"
            + "s.listen()\n"
            + "print(s.getsockname()[1], flush=True)\n"
            + "time.sleep(60)\n";
        var startInfo = new ProcessStartInfo("python3") { RedirectStandardOutput = true, UseShellExecute = false };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(script);
        return Process.Start(startInfo) ?? throw new InvalidOperationException("python3 didn't start");
    }

    [Fact]
    public async Task FindProcessIdAsync_WhenNoServiceOnPort_ShouldReturnFailure()
    {
        // Arrange - port 54321 should be unused
        var unusedPort = Port.Parse(54321).OrThrow();

        // Act & Assert
        await Asserting.That(System.ServiceDiscovery)
            .FindsNoProcessOnPort(unusedPort, TimeSpan.FromSeconds(2));
    }
}
