using PerformanceTester.Cli.Testing;

namespace PerformanceTester.Cli.Tests.Testing;

public sealed class DurationsTests
{
    [Theory]
    [InlineData(7200, "2h")]
    [InlineData(5400, "90m")]
    [InlineData(120, "2m")]
    [InlineData(30, "30s")]
    [InlineData(90, "90s")]
    [InlineData(1.5, "1.5s")]
    public void Format_ShouldWriteTheDurationAsTheUserTypesIt(double seconds, string expected)
    {
        var duration = TimeSpan.FromSeconds(seconds);

        var formatted = Cultures.Under(Cultures.German, () => Durations.Format(duration));
        Assert.Equal(expected, formatted);
    }
}
