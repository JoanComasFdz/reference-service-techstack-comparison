using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Tests.Testing;

public sealed class TestOptionsTests
{
    private static readonly Result<AppConfiguration, string> Configuration = new Result<AppConfiguration, string>.Success(Settings.App);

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
        Result<TestRequest, string> expected = new Result<TestRequest, string>.Failure("Port must be between 1 and 65535 (got: 70000)");

        var request = TestOptions.Parse(Configuration, typed);
        Assert.Equal(expected, request);
    }

    [Fact]
    public void Parse_WhenSeveralOptionsAreInvalid_ShouldFailWithTheFirst()
    {
        var typed = Settings.Defaults with { Events = -1, Port = 0 };
        Result<TestRequest, string> expected = new Result<TestRequest, string>.Failure("Event count cannot be negative (got: -1)");

        var request = TestOptions.Parse(Configuration, typed);
        Assert.Equal(expected, request);
    }

    [Fact]
    public void Parse_WhenTheConfigurationIsInvalid_ShouldFailWithItBeforeTheOptions()
    {
        Result<AppConfiguration, string> invalid = new Result<AppConfiguration, string>.Failure("Host cannot be empty");
        var typed = Settings.Defaults with { Events = -1 };
        Result<TestRequest, string> expected = new Result<TestRequest, string>.Failure("Configuration error: Host cannot be empty");

        var request = TestOptions.Parse(invalid, typed);
        Assert.Equal(expected, request);
    }

    [Fact]
    public void Parse_WhenTheApiDurationIsTooLong_ShouldFailInsteadOfOverflowing()
    {
        var typed = Settings.Defaults with { ApiDuration = "999999999h" };
        Result<TestRequest, string> expected = new Result<TestRequest, string>.Failure("Invalid API duration: '999999999h' is too long");

        var request = TestOptions.Parse(Configuration, typed);
        Assert.Equal(expected, request);
    }
}
