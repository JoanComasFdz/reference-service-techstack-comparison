using PerformanceTester.Cli.Screen;

namespace PerformanceTester.Cli.Tests.Screen;

public sealed class ConsoleLinesTests
{
    [Fact]
    public void EachMessage_HasItsTagAndColour()
    {
        IReadOnlyList<string> expected = ["{Green:[OK] done}", "{Yellow:[WARN] careful}", "{Red:[ERROR] broken}", "  detail"];

        IReadOnlyList<ConsoleLine> lines =
        [
            ConsoleLines.FormatSuccess("done"),
            ConsoleLines.FormatWarning("careful"),
            ConsoleLines.FormatError("broken"),
            ConsoleLines.FormatInfo("detail"),
        ];
        var shown = Shown.ReadTexts(lines);
        Assert.Equal(expected, shown);
    }

    public sealed class FormatHeading
    {
        [Fact]
        public void ATitle_IsAnEmptyLineThenTheTitleInCyan()
        {
            IReadOnlyList<string> expected = ["", "{Cyan:=== Test Results ===}"];

            var heading = ConsoleLines.FormatHeading("Test Results");
            var shown = Shown.ReadTexts(heading);
            Assert.Equal(expected, shown);
        }
    }

    public sealed class FormatRow
    {
        [Fact]
        public void ALabel_IsPaddedToTwentyCharactersInDarkGrey()
        {
            var expected = "{DarkGray:  Events              }10,000";

            var row = ConsoleLines.FormatRow("Events", "10,000");
            var shown = Shown.ReadText(row);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void TheLabelIsEmpty_IsAnEmptyLine()
        {
            var row = ConsoleLines.FormatRow("", "");
            var shown = Shown.ReadText(row);
            Assert.Equal("", shown);
        }
    }
}
