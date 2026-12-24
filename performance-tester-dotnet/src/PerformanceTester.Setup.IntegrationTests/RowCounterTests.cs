using JoanComasFdz.AssertingThat;
using Microsoft.Extensions.DependencyInjection;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Setup.IntegrationTests;

public sealed class RowCounterTests(ITestOutputHelper output) : IntegrationTest(output)
{
    // Nothing listens on port 1, so connecting there is refused straight away.
    private const string UnreachableServer = "Host=localhost;Port=1;Username=admin;Password=admin;Timeout=2";

    [Fact]
    public async Task CountingRows_AddsUpTheRowsOfEveryTable()
    {
        var testDbName = $"test_row_count_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestTableWithDataAsync(testDbName, "first_table");
        await System.PostgreSQL.CreateTestTableWithDataAsync(testDbName, "second_table");
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 6);

        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task CountingRowsAfterTheDatabaseIsCleared_IsZero()
    {
        var testDbName = $"test_row_count_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestTableWithDataAsync(testDbName, "test_table");
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();
        await Asserting.That(System.DatabaseCleaner).Clears(databaseName);

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 0);

        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task CountingRowsInADatabaseWithNoTable_IsZero()
    {
        var testDbName = $"test_row_count_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 0);

        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task CountingRowsInADatabaseThatDoesNotExist_Fails()
    {
        var missing = DatabaseName.Parse("database_that_does_not_exist_12345").OrThrow();
        await Asserting.That(System.RowCounter).FailsToCountRows(missing);
    }

    [Fact]
    public async Task CountingRowsWhenTheServerIsUnreachable_Fails()
    {
        var services = System.BuildServices(UnreachableServer, managementPort: 15672);
        var counter = services.GetRequiredService<RowCounter>();
        var databaseName = DatabaseName.Parse("go_db").OrThrow();
        await Asserting.That(counter).FailsToCountRows(databaseName);
    }
}
