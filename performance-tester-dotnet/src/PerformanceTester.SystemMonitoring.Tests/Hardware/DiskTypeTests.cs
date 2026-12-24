using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Tests.Hardware;

public sealed class DiskTypeTests
{
    public sealed class FromDeviceName
    {
        [Theory]
        [InlineData("nvme0n1", "NVMe SSD")]
        [InlineData("sda", "SSD/HDD")]
        [InlineData("hdb", "HDD")]
        [InlineData("mmcblk0", "Unknown")]
        public void AKnownPrefix_GuessesTheType(string deviceName, string expected)
        {
            var type = DiskType.FromDeviceName(deviceName);
            Assert.Equal(expected, type);
        }
    }

    public sealed class FromMediaAndBus
    {
        [Theory]
        [InlineData("SSD", "NVMe", "SSD (NVMe)")]
        [InlineData("hdd", "sata", "HDD (SATA)")]
        [InlineData("SCM", "RAID", "SCM")]
        [InlineData("SSD", "", "SSD")]
        [InlineData("Unspecified", "NVMe", "Unknown")]
        [InlineData("", "", "Unknown")]
        public void NvmeOrSata_AddsTheBus(string mediaType, string busType, string expected)
        {
            var type = DiskType.FromMediaAndBus(mediaType, busType);
            Assert.Equal(expected, type);
        }
    }

    public sealed class FromWmiMediaType
    {
        [Theory]
        [InlineData("Solid State Drive", "SSD")]
        [InlineData("Fixed hard disk media", "HDD")]
        [InlineData("Removable Media", "Unknown")]
        [InlineData("", "Unknown")]
        public void TheMediaTypesWords_AreRead(string mediaType, string expected)
        {
            var type = DiskType.FromWmiMediaType(mediaType);
            Assert.Equal(expected, type);
        }
    }
}
