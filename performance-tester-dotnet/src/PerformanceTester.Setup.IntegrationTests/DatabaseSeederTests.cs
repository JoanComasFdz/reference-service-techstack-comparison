using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.IntegrationTests.Infrastructure;
using PerformanceTester.Setup.ValueObjects;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Setup.IntegrationTests;

public sealed class DatabaseSeederTests(ITestOutputHelper output) : IntegrationTest(output), IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("seed-test-").FullName;

    [Fact]
    public async Task SeedingFromAFile_StoresItsRows()
    {
        var testDbName = $"test_seed_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();
        var seedFile = WriteSeedFile("CREATE TABLE devices (id int); INSERT INTO devices VALUES (1), (2);");

        await Asserting.That(System.DatabaseSeeder).Seeds(databaseName, seedFile);

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 2);
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task ASeedFileWithAFailingStatement_FailsAndStoresNothing()
    {
        var testDbName = $"test_seed_db_{Guid.NewGuid():N}";
        await System.PostgreSQL.CreateTestDatabaseAsync(testDbName);
        await System.PostgreSQL.CreateTestTableWithDataAsync(testDbName, "kept_table");
        var databaseName = DatabaseName.Parse(testDbName).OrThrow();
        var seedFile = WriteSeedFile("INSERT INTO kept_table (name) VALUES ('seeded'); INSERT INTO missing_table VALUES (1);");
        var expectedStart = $"Failed to seed '{testDbName}' from {seedFile}:";

        await Asserting.That(System.DatabaseSeeder).FailsToSeed(databaseName, seedFile, expectedStart);

        await Asserting.That(System.RowCounter).CountsRows(databaseName, expected: 3);
        await System.PostgreSQL.DropTestDatabaseAsync(testDbName);
    }

    [Fact]
    public async Task ASeedFileThatDoesNotExist_FailsNamingIt()
    {
        var databaseName = DatabaseName.Parse("postgres").OrThrow();
        var missing = Path.Combine(_folder, "missing.sql");
        var seedFile = SeedFile.Parse(missing).OrThrow();
        var expectedStart = $"Couldn't read the seed file {missing}:";

        await Asserting.That(System.DatabaseSeeder).FailsToSeed(databaseName, seedFile, expectedStart);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SeedFile WriteSeedFile(string sql)
    {
        var path = Path.Combine(_folder, "seed.sql");
        File.WriteAllText(path, sql);
        return SeedFile.Parse(path).OrThrow();
    }
}
