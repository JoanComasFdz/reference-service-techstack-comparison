using PerformanceTester.IntegrationTesting;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for ApiLoadTesting integration tests.
/// Extends base System class and adds ApiLoadTesting facade for accessing production services.
/// </summary>
public sealed class ApiLoadTestingSystem : IntegrationTesting.System
{
    /// <summary>
    /// The slice, as production registers it: <c>System.ApiLoadTesting.Tester</c>.
    /// </summary>
    public ApiLoadTestingFacade ApiLoadTesting { get; private set; } = null!;

    /// <summary>
    /// Initializes ApiLoadTesting facade.
    /// Called automatically by xUnit before each test.
    /// </summary>
    protected override async Task InitializeSystemAsync()
    {
        await base.InitializeSystemAsync();
        ApiLoadTesting = new ApiLoadTestingFacade(base.Output);
    }

    public override void Dispose()
    {
        ApiLoadTesting?.Dispose();
        base.Dispose();
    }
}
