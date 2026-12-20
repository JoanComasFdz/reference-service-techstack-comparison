using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Tests.Testing;

public sealed class TestOptionsTests
{
    private static readonly Result<AppConfiguration, IReadOnlyList<string>> Configuration = new Result<AppConfiguration, IReadOnlyList<string>>.Success(Settings.App);

    [Fact]
    public void Parse_WhenEveryOptionIsAtItsDefault_ShouldDescribeTheDefaultRun()
    {
        var request = TestOptions.Parse(Configuration, Settings.Defaults).OrThrow();
        Assert.Equal(10000, request.Test.EventCount.Value);
        Assert.Equal(TimeSpan.FromSeconds(30), request.Test.ApiDuration.Value);
        Assert.Equal(8080, request.Test.ServicePort.Value);
        Assert.Equal("./test-results", request.Test.ResultsFolder.Value);
        Assert.Equal(TimeSpan.FromMinutes(2), request.Test.InactivityTimeout.Value);
        Assert.Equal(Settings.App, request.Configuration);
    }

    [Fact]
    public void Parse_WhenNoContainerOptionIsTyped_ShouldMonitorTheConfiguredContainers()
    {
        var request = TestOptions.Parse(Configuration, Settings.Defaults).OrThrow();
        Assert.Equal(Settings.App.RabbitMqContainerName, request.Test.RabbitMqContainerName);
        Assert.Equal(Settings.App.PostgresContainerName, request.Test.PostgresContainerName);
    }

    [Fact]
    public void Parse_WhenAContainerOptionIsTyped_ShouldMonitorThatContainer()
    {
        var container = new Functional.Option<string>.Some("other-postgres");
        var typed = Settings.Defaults with { PostgresContainer = container };

        var request = TestOptions.Parse(Configuration, typed).OrThrow();
        Assert.Equal("other-postgres", request.Test.PostgresContainerName.Value);
    }

    [Fact]
    public void Parse_WhenAnOptionIsInvalid_ShouldFailWithItsReason()
    {
        var typed = Settings.Defaults with { Port = 70000 };
        IReadOnlyList<string> expected = ["Port must be between 1 and 65535 (got: 70000)"];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenNoDatabaseIsTyped_ShouldFailSayingItIsRequired()
    {
        var notTyped = new Functional.Option<string>.None();
        var typed = Settings.Defaults with { Database = notTyped };
        IReadOnlyList<string> expected = ["--database is required: the PostgreSQL database of the service under test (for example go_db)"];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenNoDatabaseIsTypedAndAnotherOptionIsInvalid_ShouldFailWithBoth()
    {
        var notTyped = new Functional.Option<string>.None();
        var typed = Settings.Defaults with { Database = notTyped, Port = 0 };
        IReadOnlyList<string> expected =
        [
            "Port must be between 1 and 65535 (got: 0)",
            "--database is required: the PostgreSQL database of the service under test (for example go_db)",
        ];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenSeveralOptionsAreInvalid_ShouldFailWithEveryOne()
    {
        var typed = Settings.Defaults with
        {
            Events = -1,
            Port = 0,
            ApiDuration = "banana",
            ApiWorkers = 0,
            MaxApiFailures = -1,
            WarmupEvents = -1,
            WarmupApiCalls = -1,
            WarmupInactivityTimeout = "soon",
            RabbitMqContainer = new Functional.Option<string>.Some(" "),
        };
        IReadOnlyList<string> expected =
        [
            "Event count cannot be negative (got: -1)",
            "Port must be between 1 and 65535 (got: 0)",
            "Invalid API duration format: 'banana'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)",
            "Virtual users must be between 1 and 1000 (got: 0)",
            "Consecutive failure limit cannot be negative (got: -1)",
            "Warmup event count must be between 0 and 100000 (got: -1)",
            "Warmup API call count must be between 0 and 200000 (got: -1)",
            "Invalid inactivity timeout format: 'soon'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)",
            "RabbitMQ container name cannot be empty",
        ];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenTheConfigurationAndAnOptionAreInvalid_ShouldFailWithTheConfigurationFirst()
    {
        IReadOnlyList<string> reasons = ["Host cannot be empty", "Port must be a number (got: 'abc')"];
        Result<AppConfiguration, IReadOnlyList<string>> invalid = new Result<AppConfiguration, IReadOnlyList<string>>.Failure(reasons);
        var typed = Settings.Defaults with { Events = -1 };
        IReadOnlyList<string> expected =
        [
            "Configuration error: Host cannot be empty",
            "Configuration error: Port must be a number (got: 'abc')",
            "Event count cannot be negative (got: -1)",
        ];

        var request = TestOptions.Parse(invalid, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenTheApiDurationIsZero_ShouldFailBeforeAnythingRuns()
    {
        var typed = Settings.Defaults with { ApiDuration = "0s" };
        IReadOnlyList<string> expected = ["Invalid API duration: '0s' is too short"];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenTheApiDurationIsTooLong_ShouldFailInsteadOfOverflowing()
    {
        var typed = Settings.Defaults with { ApiDuration = "999999999h" };
        IReadOnlyList<string> expected = ["Invalid API duration: '999999999h' is too long"];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Theory]
    [InlineData(0, 200, 10, "Virtual users must be between 1 and 1000 (got: 0)")]
    [InlineData(1001, 200, 10, "Virtual users must be between 1 and 1000 (got: 1001)")]
    [InlineData(1, 100001, 10, "Warmup event count must be between 0 and 100000 (got: 100001)")]
    [InlineData(1, -1, 10, "Warmup event count must be between 0 and 100000 (got: -1)")]
    [InlineData(1, 200, 200001, "Warmup API call count must be between 0 and 200000 (got: 200001)")]
    public void Parse_WhenACountIsOutsideTheRangeTheHelpStates_ShouldFailWithTheRange(
        int apiWorkers,
        int warmupEvents,
        int warmupApiCalls,
        string reason)
    {
        var typed = Settings.Defaults with { ApiWorkers = apiWorkers, WarmupEvents = warmupEvents, WarmupApiCalls = warmupApiCalls };
        IReadOnlyList<string> expected = [reason];

        var request = TestOptions.Parse(Configuration, typed);
        var errors = Results.ErrorOf(request);
        Assert.Equal(expected, errors);
    }

    [Fact]
    public void Parse_WhenTheCountsAreAtTheUpperEndOfTheirRange_ShouldAcceptThem()
    {
        var typed = Settings.Defaults with { ApiWorkers = 1000, WarmupEvents = 100000, WarmupApiCalls = 200000 };

        var request = TestOptions.Parse(Configuration, typed).OrThrow();
        Assert.Equal(1000, request.Test.ApiWorkers.Value);
        Assert.Equal(100000, request.Test.WarmupEventCount.Value);
        Assert.Equal(200000, request.Test.WarmupApiCallCount.Value);
    }

    [Theory]
    [InlineData(false, WarmupMode.UntilSteady)]
    [InlineData(true, WarmupMode.Fixed)]
    public void Parse_ShouldStopTheWarmupOnceSteadyUnlessItIsFixed(bool warmupFixed, WarmupMode expected)
    {
        var typed = Settings.Defaults with { WarmupFixed = warmupFixed };

        var request = TestOptions.Parse(Configuration, typed).OrThrow();
        Assert.Equal(expected, request.Test.WarmupMode);
    }
}
