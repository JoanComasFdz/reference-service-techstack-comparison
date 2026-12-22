using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Tests;

public sealed class ContainerOverridesTests
{
    [Fact]
    public void Parse_WhenAGivenNameIsEmpty_ShouldFailWithItsReason()
    {
        var blank = new Option<string>.Some(" ");
        var notGiven = new Option<string>.None();
        IReadOnlyList<string> expected = ["RabbitMQ container name cannot be empty"];

        var overrides = ContainerOverrides.Parse(blank, notGiven);
        var errors = overrides.Match(success => throw new InvalidOperationException("Expected a failure"), failure => failure.Error);
        Assert.Equal(expected, errors);
    }
}
