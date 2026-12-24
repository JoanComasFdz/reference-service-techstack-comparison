using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Tests;

public sealed class MonitoredContainersTests
{
    private static readonly Option<string> NotGiven = new Option<string>.None();

    public sealed class Parse
    {
        [Fact]
        public void BothNamesAreGiven_KeepsThem()
        {
            var containers = MonitoredContainers.Parse("my-rabbit", "my-postgres").OrThrow();
            Assert.Equal("my-rabbit", containers.RabbitMq);
            Assert.Equal("my-postgres", containers.Postgres);
        }

        [Fact]
        public void BothNamesAreEmpty_FailsWithBothReasons()
        {
            IReadOnlyList<string> expected = ["RabbitMQ container name cannot be empty", "PostgreSQL container name cannot be empty"];

            var containers = MonitoredContainers.Parse(" ", "");
            var errors = containers.Match(success => throw new InvalidOperationException("Expected a failure"), failure => failure.Error);
            Assert.Equal(expected, errors);
        }
    }

    public sealed class With
    {
        [Fact]
        public void OneContainerIsOverridden_KeepsTheOther()
        {
            var configured = MonitoredContainers.Parse("my-rabbit", "my-postgres").OrThrow();
            var otherPostgres = new Option<string>.Some("other-postgres");
            var overrides = ContainerOverrides.Parse(NotGiven, otherPostgres).OrThrow();

            var containers = configured.With(overrides);
            Assert.Equal("my-rabbit", containers.RabbitMq);
            Assert.Equal("other-postgres", containers.Postgres);
        }

        [Fact]
        public void NothingIsOverridden_IsTheConfiguredContainers()
        {
            var configured = MonitoredContainers.Parse("my-rabbit", "my-postgres").OrThrow();
            var overrides = ContainerOverrides.Parse(NotGiven, NotGiven).OrThrow();

            var containers = configured.With(overrides);
            Assert.Equal(configured, containers);
        }
    }
}
