using PerformanceTester.ProcessMonitoring.CommandLines;

namespace PerformanceTester.ProcessMonitoring.Tests.CommandLines;

public sealed class PsArgumentsTests
{
    [Fact]
    public void Arguments_ShouldAskForTheWholeCommandLineOfTheProcess()
    {
        var arguments = PsArguments.Arguments(4242);
        Assert.Equal("-ww -o args= -p 4242", arguments);
    }

    [Fact]
    public void Parse_ShouldSplitTheFirstLineAtWhitespace()
    {
        string[] expected = ["/Users/me/.local/share/mise/installs/java/graalvm-jdk-21.0.2/bin/java", "-jar", "target/java21SpringBootReferenceService.jar"];

        var arguments = PsArguments.Parse("/Users/me/.local/share/mise/installs/java/graalvm-jdk-21.0.2/bin/java  -jar\ttarget/java21SpringBootReferenceService.jar\n");
        Assert.Equal(expected, arguments);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("   \n  ")]
    public void Parse_WhenNothingWasPrinted_ShouldBeEmpty(string output)
    {
        var arguments = PsArguments.Parse(output);
        Assert.Empty(arguments);
    }
}
