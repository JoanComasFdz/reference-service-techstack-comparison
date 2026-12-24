using PerformanceTester.SystemMonitoring.Linux;

namespace PerformanceTester.SystemMonitoring.Tests.Linux;

public sealed class TextLinesTests
{
    public sealed class Split
    {
        [Fact]
        public void EveryKindOfLineBreak_SplitsTheText()
        {
            string[] expected = ["a", "b", "c", "d"];

            var lines = TextLines.Split("a\nb\r\nc\rd");
            Assert.Equal(expected, lines);
        }
    }

    public sealed class SplitPairs
    {
        [Fact]
        public void SeveralSeparators_SplitsAtTheFirstAndTrimsTheKey()
        {
            KeyValuePair<string, string>[] expected = [KeyValuePair.Create("model name", "\tx: y")];

            var pairs = TextLines.SplitPairs("model name\t:\tx: y\nno separator\n", ':');
            Assert.Equal(expected, pairs);
        }
    }
}
