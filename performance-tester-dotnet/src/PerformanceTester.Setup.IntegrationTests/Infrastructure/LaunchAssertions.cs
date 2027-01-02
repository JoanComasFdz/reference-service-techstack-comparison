using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;
using Xunit;

namespace PerformanceTester.Setup.IntegrationTests.Infrastructure;

/// <summary>Assertions on launching a service, creating its database and seeding it.</summary>
public static class LaunchAssertions
{
    /// <summary>Asserts that <paramref name="launch"/> starts, and returns the running service.</summary>
    public static async Task<RunningService> Launches(
        this AssertingThat<ServiceLauncher> assertingThat,
        ServiceLaunch launch,
        ServiceLogFile logFile)
    {
        var launched = await assertingThat.InstanceToAssert.LaunchAsync(launch, logFile);
        return launched.Match(
            success => success.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected the service to start, but: {failure.Error}"));
    }

    /// <summary>Asserts that <paramref name="launch"/> fails with <paramref name="expected"/>.</summary>
    public static async Task FailsToLaunch(
        this AssertingThat<ServiceLauncher> assertingThat,
        ServiceLaunch launch,
        ServiceLogFile logFile,
        string expected)
    {
        var launched = await assertingThat.InstanceToAssert.LaunchAsync(launch, logFile);
        var error = launched.Match(
            success => throw new Xunit.Sdk.XunitException("Expected the launch to fail, but the service started"),
            failure => failure.Error);
        Assert.Equal(expected, error);
    }

    /// <summary>
    /// Asserts that <paramref name="work"/>, run while the service runs, is cancelled once the service exits, and
    /// fails with <paramref name="expected"/>.
    /// </summary>
    public static async Task CancelsWorkOnceItExits(
        this AssertingThat<RunningService> assertingThat,
        Func<CancellationToken, Task<Result<int, string>>> work,
        string expected)
    {
        var ran = await assertingThat.InstanceToAssert.RunUnlessExitedAsync(work, CancellationToken.None);
        var error = ran.Match(
            success => throw new Xunit.Sdk.XunitException($"Expected the work to fail once the service exited, but it returned {success.Value}"),
            failure => failure.Error);
        Assert.Equal(expected, error);
    }

    /// <summary>Asserts that <paramref name="work"/>, run while the service runs, returns <paramref name="expected"/>.</summary>
    public static async Task ReturnsWhatTheWorkReturned(
        this AssertingThat<RunningService> assertingThat,
        Func<CancellationToken, Task<Result<int, string>>> work,
        int expected)
    {
        var ran = await assertingThat.InstanceToAssert.RunUnlessExitedAsync(work, CancellationToken.None);
        var value = ran.Match(
            success => success.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected the work's result, but: {failure.Error}"));
        Assert.Equal(expected, value);
    }

    /// <summary>Asserts that creating <paramref name="databaseName"/> succeeds.</summary>
    public static async Task Creates(this AssertingThat<DatabaseCreator> assertingThat, DatabaseName databaseName)
    {
        var created = await assertingThat.InstanceToAssert.CreateIfMissingAsync(databaseName);
        created.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to create the database, but: {failure.Error}"));
    }

    /// <summary>Asserts that seeding <paramref name="databaseName"/> from <paramref name="seedFile"/> succeeds.</summary>
    public static async Task Seeds(this AssertingThat<DatabaseSeeder> assertingThat, DatabaseName databaseName, SeedFile seedFile)
    {
        var seeded = await assertingThat.InstanceToAssert.SeedAsync(databaseName, seedFile);
        seeded.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to seed the database, but: {failure.Error}"));
    }

    /// <summary>Asserts that seeding fails with an error that starts with <paramref name="expectedStart"/>.</summary>
    public static async Task FailsToSeed(
        this AssertingThat<DatabaseSeeder> assertingThat,
        DatabaseName databaseName,
        SeedFile seedFile,
        string expectedStart)
    {
        var seeded = await assertingThat.InstanceToAssert.SeedAsync(databaseName, seedFile);
        var error = seeded.Match(
            success => throw new Xunit.Sdk.XunitException("Expected seeding to fail, but it succeeded"),
            failure => failure.Error);
        Assert.StartsWith(expectedStart, error);
    }
}
