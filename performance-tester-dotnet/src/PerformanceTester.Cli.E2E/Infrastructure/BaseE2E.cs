using Npgsql;
using PerformanceTester.Cli.E2E.Infrastructure.Disk;
using PerformanceTester.Cli.E2E.Infrastructure.Shell;
using PerformanceTester.IntegrationTesting;
using Xunit.Abstractions;

namespace PerformanceTester.Cli.E2E.Infrastructure;

/// <summary>
/// Everything that isn't the scenario (E2E-TEST-CODE-RULES.md, rule b):
/// <list type="bullet">
/// <item>the RabbitMQ and PostgreSQL test containers (IntegrationTesting's, shared by every test project), a vhost
/// of the scenario's own, and the reference service's database;</item>
/// <item>the <see cref="Terminal"/>, its environment pointing the CLI at all of that, and its current folder, a
/// fresh one per scenario, where the CLI writes its logs;</item>
/// <item>the <see cref="ReferenceService"/>, which the scenario's Given starts and sets up;</item>
/// <item>the <see cref="ResultsFolder"/>, inside that current folder;</item>
/// <item>after the scenario: the CLI stopped if it still runs, the reference service stopped, the vhost and the
/// folder deleted.</item>
/// </list>
/// </summary>
public abstract class BaseE2E(ITestOutputHelper output) : ContainerIntegrationTestBase<VhostIsolatedSystem>(output)
{
    /// <summary>The reference service's database, which the CLI clears: one for every scenario.</summary>
    internal const string ReferenceServiceDatabase = "cli_e2e_reference_service_db";

    private string _currentFolder = string.Empty;

    protected Terminal Terminal { get; private set; } = null!;

    protected FakeReferenceService ReferenceService { get; private set; } = null!;

    protected ResultsFolder ResultsFolder { get; private set; } = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await CreateReferenceServiceDatabaseAsync();

        _currentFolder = Directory.CreateTempSubdirectory("performance-tester-cli-e2e-").FullName;
        var environment = BuildEnvironment();
        Terminal = new Terminal(_currentFolder, environment, Output);
        ReferenceService = new FakeReferenceService(
            Output,
            System.RabbitMQ.ConnectionString,
            database: ReferenceServiceDatabase,
            postgresConnectionString: System.PostgreSQL.ConnectionString);
        var resultsFolder = Path.Combine(_currentFolder, "results", "nested");
        ResultsFolder = new ResultsFolder(resultsFolder);
    }

    public override async Task DisposeAsync()
    {
        await Terminal.DisposeAsync();
        await ReferenceService.DisposeAsync();
        Directory.Delete(_currentFolder, recursive: true);
        await base.DisposeAsync();
    }

    /// <summary>What the user would export to point the CLI at the test containers and the scenario's vhost.</summary>
    private Dictionary<string, string> BuildEnvironment()
    {
        var postgres = new NpgsqlConnectionStringBuilder(System.PostgreSQL.ConnectionString);
        var rabbitMq = new Uri(System.RabbitMQ.ConnectionString);
        var rabbitMqUser = rabbitMq.UserInfo.Split(':');
        var rabbitMqVhost = rabbitMq.AbsolutePath.TrimStart('/');

        return new Dictionary<string, string>
        {
            [new EnvironmentVariable.PostgresHost().ToShownText()] = postgres.Host!,
            [new EnvironmentVariable.PostgresPort().ToShownText()] = postgres.Port.ToString(),
            [new EnvironmentVariable.PostgresUser().ToShownText()] = postgres.Username!,
            [new EnvironmentVariable.PostgresPassword().ToShownText()] = postgres.Password!,
            [new EnvironmentVariable.PostgresDb().ToShownText()] = postgres.Database!,
            [new EnvironmentVariable.RabbitMqHost().ToShownText()] = rabbitMq.Host,
            [new EnvironmentVariable.RabbitMqPort().ToShownText()] = rabbitMq.Port.ToString(),
            [new EnvironmentVariable.RabbitMqUser().ToShownText()] = Uri.UnescapeDataString(rabbitMqUser[0]),
            [new EnvironmentVariable.RabbitMqPassword().ToShownText()] = Uri.UnescapeDataString(rabbitMqUser[1]),
            [new EnvironmentVariable.RabbitMqVhost().ToShownText()] = Uri.UnescapeDataString(rabbitMqVhost),
            [new EnvironmentVariable.RabbitMqManagementPort().ToShownText()] = System.RabbitMQ.ManagementPort.ToString(),
            [new EnvironmentVariable.RabbitMqContainer().ToShownText()] = new Container.TheTestRabbitMq().ToShownText(),
            [new EnvironmentVariable.PostgresContainer().ToShownText()] = new Container.TheTestPostgres().ToShownText()
        };
    }

    private async Task CreateReferenceServiceDatabaseAsync()
    {
        try
        {
            await System.PostgreSQL.CreateTestDatabaseAsync(ReferenceServiceDatabase);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.DuplicateDatabase)
        {
            // Made by an earlier scenario: it only ever holds what the CLI clears.
        }
    }
}
