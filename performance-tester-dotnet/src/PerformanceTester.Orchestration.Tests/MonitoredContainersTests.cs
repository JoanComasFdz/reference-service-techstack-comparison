using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Tests;

public sealed class MonitoredContainersTests
{
    private static readonly Option<string> NotGiven = new Option<string>.None();

    [Fact]
    public void Parse_WhenBothNamesAreGiven_ShouldKeepThem()
    {
        var containers = MonitoredContainers.Parse("my-rabbit", "my-postgres").OrThrow();
        Assert.Equal("my-rabbit", containers.RabbitMq);
        Assert.Equal("my-postgres", containers.Postgres);
    }

    [Fact]
    public void Parse_WhenBothNamesAreEmpty_ShouldFailWithBothReasons()
    {
        IReadOnlyList<string> expected = ["RabbitMQ container name cannot be empty", "PostgreSQL container name cannot be empty"];

        var containers = MonitoredContainers.Parse(" ", "");
        var errors = containers.Match(success => throw new InvalidOperationException("Expected a failure"), failure => failure.Error);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void With_WhenOneContainerIsOverridden_ShouldKeepTheOther()
    {
        var configured = MonitoredContainers.Parse("my-rabbit", "my-postgres").OrThrow();
        var otherPostgres = new Option<string>.Some("other-postgres");
        var overrides = ContainerOverrides.Parse(NotGiven, otherPostgres).OrThrow();

        var containers = configured.With(overrides);
        Assert.Equal("my-rabbit", containers.RabbitMq);
        Assert.Equal("other-postgres", containers.Postgres);
    }

    [Fact]
    public void With_WhenNothingIsOverridden_ShouldBeTheConfiguredContainers()
    {
        var configured = MonitoredContainers.Parse("my-rabbit", "my-postgres").OrThrow();
        var overrides = ContainerOverrides.Parse(NotGiven, NotGiven).OrThrow();

        var containers = configured.With(overrides);
        Assert.Equal(configured, containers);
    }
}
