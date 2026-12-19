namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// The folder a test run writes its report files to, as the object its assertions extend.
/// </summary>
/// <param name="Path">The folder's path, as given to the run's configuration.</param>
public sealed record ResultsFolder(string Path);
