using PerformanceTester.SystemMonitoring.Linux;

namespace PerformanceTester.SystemMonitoring.Tests.Linux;

public sealed class LsblkTests
{
    public sealed class ParseDisks
    {
        [Fact]
        public void SeveralDisks_ListsTheLargeOnesWithTheirTypeFromTheName()
        {
            MachineDisk[] expected =
            [
                new() { Name = "sda", Size = "3.7T", Type = "SSD/HDD" },
                new() { Name = "nvme0n1", Size = "1.9T", Type = "NVMe SSD" },
                new() { Name = "hdb", Size = "596.2G", Type = "HDD" },
                new() { Name = "mmcblk0", Size = "931.5G", Type = "Unknown" },
            ];

            var disks = Lsblk.ParseDisks(Samples.LsblkDesktop);
            Assert.Equal(expected, disks);
        }

        [Fact]
        public void AnyCulture_WritesSizesWithAPoint()
        {
            string[] expected = ["1.0T", "1.0T"];

            var disks = Cultures.Under(Cultures.German, () => Lsblk.ParseDisks(Samples.LsblkWsl2));
            var sizes = disks.Select(disk => disk.Size);
            Assert.Equal(expected, sizes);
        }

        [Theory]
        [InlineData("")]
        [InlineData("sda\n")]
        [InlineData("sda unknown disk\n")]
        public void WithoutAUsableLine_IsEmpty(string output)
        {
            var disks = Lsblk.ParseDisks(output);
            Assert.Empty(disks);
        }
    }
}
