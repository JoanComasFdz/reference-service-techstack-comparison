using PerformanceTester.SystemMonitoring.Linux;

namespace PerformanceTester.SystemMonitoring.Tests.Linux;

public sealed class TextLinesTests
{
    [Fact]
    public void Of_ShouldSplitAtEveryKindOfLineBreak()
    {
        string[] expected = ["a", "b", "c", "d"];

        var lines = TextLines.Split("a\nb\r\nc\rd");
        Assert.Equal(expected, lines);
    }

    [Fact]
    public void SplitPairs_ShouldSplitAtTheFirstSeparatorAndTrimTheKey()
    {
        KeyValuePair<string, string>[] expected = [KeyValuePair.Create("model name", "\tx: y")];

        var pairs = TextLines.SplitPairs("model name\t:\tx: y\nno separator\n", ':');
        Assert.Equal(expected, pairs);
    }
}
