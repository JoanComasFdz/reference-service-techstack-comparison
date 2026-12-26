using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>A Docker container the CLI monitors, by the name the user gives it.</summary>
[Union]
public partial record Container
{
    /// <summary>The test RabbitMQ container BaseE2E runs every scenario against.</summary>
    public partial record TheTestRabbitMq;

    /// <summary>The test PostgreSQL container BaseE2E runs every scenario against.</summary>
    public partial record TheTestPostgres;

    /// <summary>A container that doesn't exist: for the environment to name something else than the options.</summary>
    public partial record Missing;

    public partial record Unlisted(string Shown);

    /// <summary>The only place the containers' names live (they are IntegrationTesting's ContainerManager's).</summary>
    public string ToShownText() => Match(
        theTestRabbitMq => "performance-tester-rabbitmq",
        theTestPostgres => "performance-tester-postgres",
        missing => "no-such-container",
        unlisted => unlisted.Shown);

    private static readonly Container[] s_known = [new TheTestRabbitMq(), new TheTestPostgres(), new Missing()];

    public static Container Read(string shown)
    {
        var unlisted = new Unlisted(shown);
        return s_known
            .Where(container => container.ToShownText() == shown)
            .DefaultIfEmpty(unlisted)
            .First();
    }
}
