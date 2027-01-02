using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Setup.IntegrationTests;

public sealed class DatabaseCreatorTests(ITestOutputHelper output) : IntegrationTest(output)
{
    [Fact]
    public async Task CreatingAMissingDatabase_LeavesAnEmptyDatabase()
    {
        var testDbName = $"test_create_db_{Guid.NewGuid():N}";
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();

        await Asserting.That(System.DatabaseCreator).Creates(databaseName);

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 0);
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task CreatingADatabaseThatExists_KeepsItsRows()
    {
        var testDbName = $"test_create_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestTableWithDataAsync(testDbName, "kept_table");
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();

        await Asserting.That(System.DatabaseCreator).Creates(databaseName);

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 3);
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }
}
