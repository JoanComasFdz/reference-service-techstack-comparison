using PerformanceTester.Cli.Screen;

namespace PerformanceTester.Cli.Tests.Screen;

public sealed class ConsoleLinesTests
{
    [Fact]
    public void Heading_ShouldBeAnEmptyLineThenTheTitleInCyan()
    {
        IReadOnlyList<string> expected = ["", "{Cyan:=== Test Results ===}"];

        var heading = ConsoleLines.Heading("Test Results");
        var shown = Shown.Texts(heading);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Messages_ShouldHaveTheirTagAndColour()
    {
        IReadOnlyList<string> expected = ["{Green:[OK] done}", "{Yellow:[WARN] careful}", "{Red:[ERROR] broken}", "  detail"];

        IReadOnlyList<ConsoleLine> lines =
        [
            ConsoleLines.Success("done"),
            ConsoleLines.Warning("careful"),
            ConsoleLines.Error("broken"),
            ConsoleLines.Info("detail"),
        ];
        var shown = Shown.Texts(lines);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Row_ShouldPadItsLabelToTwentyCharactersInDarkGrey()
    {
        var expected = "{DarkGray:  Events              }10,000";

        var row = ConsoleLines.FormatRow("Events", "10,000");
        var shown = Shown.Text(row);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void Row_WhenTheLabelIsEmpty_ShouldBeAnEmptyLine()
    {
        var row = ConsoleLines.FormatRow("", "");
        var shown = Shown.Text(row);
        Assert.Equal("", shown);
    }
}
