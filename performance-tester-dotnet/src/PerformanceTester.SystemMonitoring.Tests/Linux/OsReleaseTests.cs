using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Linux;

namespace PerformanceTester.SystemMonitoring.Tests.Linux;

public sealed class OsReleaseTests
{
    [Fact]
    public void ReadDistroName_ShouldPreferThePrettyName()
    {
        var expected = new Option<string>.Some("Ubuntu 24.04.5 LTS");

        var name = OsRelease.ReadDistroName(Samples.OsReleaseUbuntu);
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData("NAME=\"Fedora Linux\"\nVERSION_ID=41\nID=fedora\n", "Fedora Linux 41")]
    [InlineData("PRETTY_NAME=\"\"\nNAME=\"openSUSE Leap\"\nVERSION_ID=\"15.6\"\n", "openSUSE Leap 15.6")]
    [InlineData("NAME=Arch Linux\nID=arch\n", "Arch Linux")]
    [InlineData("NAME=\"Alpine Linux\"\nID=alpine\nVERSION_ID=3.20.3\nPRETTY_NAME=\"Alpine Linux v3.20\"\n", "Alpine Linux v3.20")]
    public void ReadDistroName_WithoutAPrettyName_ShouldUseTheNameAndVersion(string text, string expected)
    {
        var name = OsRelease.ReadDistroName(text);
        var some = Assert.IsType<Option<string>.Some>(name);
        Assert.Equal(expected, some.Value);
    }

    [Fact]
    public void ReadDistroName_WithAKeyTwice_ShouldTakeTheLastValue()
    {
        const string text = "# Rocky\nNAME=\"Rocky Linux\"\nPRETTY_NAME=\"Rocky Linux 9.4 (Blue Onyx)\"\nPRETTY_NAME=\"Rocky Linux 9.4\"\n";
        var expected = new Option<string>.Some("Rocky Linux 9.4");

        var name = OsRelease.ReadDistroName(text);
        Assert.Equal(expected, name);
    }

    [Fact]
    public void ReadDistroName_WithoutAName_ShouldBeNone()
    {
        var name = OsRelease.ReadDistroName("ID=unknown\n");
        Assert.IsType<Option<string>.None>(name);
    }
}
