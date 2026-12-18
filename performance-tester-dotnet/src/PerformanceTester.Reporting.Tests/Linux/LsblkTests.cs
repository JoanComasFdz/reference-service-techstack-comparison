using PerformanceTester.Reporting.Linux;
using PerformanceTester.Reporting.Tests.Comparisons;

namespace PerformanceTester.Reporting.Tests.Linux;

public sealed class LsblkTests
{
    [Fact]
    public void Disks_ShouldListTheLargeDisksWithTheirTypeFromTheName()
    {
        DiskInfo[] expected =
        [
            new() { Name = "sda", Size = "3.7T", Type = "SSD/HDD" },
            new() { Name = "nvme0n1", Size = "1.9T", Type = "NVMe SSD" },
            new() { Name = "hdb", Size = "596.2G", Type = "HDD" },
            new() { Name = "mmcblk0", Size = "931.5G", Type = "Unknown" },
        ];

        var disks = Lsblk.Disks(Samples.LsblkDesktop);
        Assert.Equal(expected, disks);
    }

    [Fact]
    public void Disks_ShouldWriteSizesWithAPointWhateverTheCulture()
    {
        string[] expected = ["1.0T", "1.0T"];

        var disks = Cultures.Under(Cultures.German, () => Lsblk.Disks(Samples.LsblkWsl2));
        var sizes = disks.Select(disk => disk.Size);
        Assert.Equal(expected, sizes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sda\n")]
    [InlineData("sda unknown disk\n")]
    public void Disks_WithoutAUsableLine_ShouldBeEmpty(string output)
    {
        var disks = Lsblk.Disks(output);
        Assert.Empty(disks);
    }
}
