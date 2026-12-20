using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting;

/// <summary>
/// Base class for integration tests that need no containers.
/// Creates a fresh system before each test and disposes it after.
/// Tests that use PostgreSQL or RabbitMQ derive from <see cref="ContainerIntegrationTestBase{TSystem}"/> instead.
/// </summary>
public abstract class IntegrationTestBase<TSystem> : IAsyncLifetime where TSystem : System
{
    /// <summary>
    /// xUnit test output helper for capturing logs and diagnostic messages.
    /// </summary>
    protected ITestOutputHelper Output { get; }

    protected TSystem System { get; private set; }

    protected IntegrationTestBase(ITestOutputHelper output)
    {
        Output = output;
        // Note: Logging configuration is handled by each test project's SystemUnderTest class
        // using LoggingTestExtensions.AddXunitOutput(output)

        System = Activator.CreateInstance<TSystem>();
    }

    /// <summary>
    /// Called before each test. Initializes the system.
    /// </summary>
    public virtual Task InitializeAsync() => System.InitializeAsync(Output);

    /// <summary>
    /// Called after each test. Disposes the system.
    /// </summary>
    public virtual Task DisposeAsync()
    {
        System.Dispose();
        return Task.CompletedTask;
    }
}
