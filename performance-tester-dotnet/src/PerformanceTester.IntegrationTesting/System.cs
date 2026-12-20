using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting;

/// <summary>
/// Represents the whole ecosystem where the service under test runs. It serves as a single entry point for integration tests to discover
/// and access each part of the whole system.
/// </summary>
/// <remarks>
/// This system needs no containers. A system that uses PostgreSQL or RabbitMQ derives from <see cref="ContainerSystem"/>.
/// </remarks>
public class System : IDisposable
{
    /// <summary>
    /// Represents the OS process and port management part of the system.
    /// </summary>
    public OS OS { get; private set; } = null!;

    /// <summary>
    /// Test output helper for logging (optional).
    /// </summary>
    protected ITestOutputHelper? Output { get; private set; }

    /// <summary>
    /// Initializes the system.
    /// </summary>
    /// <param name="output">Optional test output helper for logging</param>
    internal async Task InitializeAsync(ITestOutputHelper? output = null)
    {
        OS = new OS();
        Output = output;

        await InitializeSystemAsync();
    }

    protected virtual Task InitializeSystemAsync() => Task.CompletedTask;

    public virtual void Dispose()
    {
        OS?.Dispose();
    }
}
