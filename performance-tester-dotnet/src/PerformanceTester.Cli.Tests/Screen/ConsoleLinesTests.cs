using PerformanceTester.Cli.Screen;

namespace PerformanceTester.Cli.Tests.Screen;

public sealed class ConsoleLinesTests
{
    public sealed class FormatSuccess
    {
        [Fact]
        public void AMessage_IsTaggedOkInGreen()
        {
            IReadOnlyList<string> expected = ["{Green:[OK] done}"];

            var line = ConsoleLines.FormatSuccess("done");
            IReadOnlyList<ConsoleLine> lines = [line];
            var shown = Shown.ReadTexts(lines);
            Assert.Equal(expected, shown);
        }
    }

    public sealed class FormatWarning
    {
        [Fact]
        public void AMessage_IsTaggedWarnInYellow()
        {
            IReadOnlyList<string> expected = ["{Yellow:[WARN] careful}"];

            var line = ConsoleLines.FormatWarning("careful");
            IReadOnlyList<ConsoleLine> lines = [line];
            var shown = Shown.ReadTexts(lines);
            Assert.Equal(expected, shown);
        }
    }

    public sealed class FormatError
    {
        [Fact]
        public void AMessage_IsTaggedErrorInRed()
        {
            IReadOnlyList<string> expected = ["{Red:[ERROR] broken}"];

            var line = ConsoleLines.FormatError("broken");
            IReadOnlyList<ConsoleLine> lines = [line];
            var shown = Shown.ReadTexts(lines);
            Assert.Equal(expected, shown);
        }
    }

    public sealed class FormatInfo
    {
        [Fact]
        public void AMessage_IsIndentedWithoutATag()
        {
            IReadOnlyList<string> expected = ["  detail"];

            var line = ConsoleLines.FormatInfo("detail");
            IReadOnlyList<ConsoleLine> lines = [line];
            var shown = Shown.ReadTexts(lines);
            Assert.Equal(expected, shown);
        }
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
