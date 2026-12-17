using JoanComasFdz.AssertingThat;
using Microsoft.Extensions.DependencyInjection;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.IntegrationTests.Infrastructure;
using PerformanceTester.Infrastructure.ValueObjects;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Infrastructure.IntegrationTests;

public sealed class DatabaseCleanerTests(ITestOutputHelper output) : IntegrationTest(output)
{
    // Nothing listens on port 1, so connecting there is refused straight away.
    private const string UnreachableServer = "Host=localhost;Port=1;Username=admin;Password=admin;Timeout=2";

    [Fact]
    public async Task ClearAsync_WhenDatabaseHasData_ShouldTruncateAllTables()
    {
        // Arrange - a database with a table holding data
        var testDbName = $"test_infrastructure_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestTableWithDataAsync(testDbName, "test_table");
        await Asserting.That(System.PostgreSQL).DatabaseTableHasRows(testDbName, "test_table");

        // Act
        var databaseName = DatabaseName.Create(testDbName).OrThrow();
        await Asserting.That(System.DatabaseCleaner).Clears(databaseName);

        // Assert
        await Asserting.That(System.PostgreSQL).DatabaseTableHasNoRows(testDbName, "test_table");

        // Cleanup
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task ClearAsync_WhenDatabaseIsEmpty_ShouldSucceed()
    {
        var testDbName = $"test_empty_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);

        var databaseName = DatabaseName.Create(testDbName).OrThrow();
        await Asserting.That(System.DatabaseCleaner).Clears(databaseName);

        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task ClearAsync_WhenDatabaseDoesNotExist_ShouldReturnDatabaseNotFound()
    {
        var nonExistentDb = DatabaseName.Create("database_that_does_not_exist_12345").OrThrow();
        await Asserting.That(System.DatabaseCleaner).FailsWithDatabaseNotFound(nonExistentDb);
    }

    [Fact]
    public async Task ClearAsync_WhenServerIsUnreachable_ShouldReturnServerUnreachable()
    {
        var services = System.BuildServices(UnreachableServer, managementPort: 15672);
        var cleaner = services.GetRequiredService<DatabaseCleaner>();
        await Asserting.That(cleaner).FailsWithServerUnreachable();
    }
}
