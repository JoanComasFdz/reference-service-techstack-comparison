using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Tests.Hardware;

public sealed class DiskTypeTests
{
    [Theory]
    [InlineData("nvme0n1", "NVMe SSD")]
    [InlineData("sda", "SSD/HDD")]
    [InlineData("hdb", "HDD")]
    [InlineData("mmcblk0", "Unknown")]
    public void FromDeviceName_ShouldGuessFromThePrefix(string deviceName, string expected)
    {
        var type = DiskType.FromDeviceName(deviceName);
        Assert.Equal(expected, type);
    }

    [Theory]
    [InlineData("SSD", "NVMe", "SSD (NVMe)")]
    [InlineData("hdd", "sata", "HDD (SATA)")]
    [InlineData("SCM", "RAID", "SCM")]
    [InlineData("SSD", "", "SSD")]
    [InlineData("Unspecified", "NVMe", "Unknown")]
    [InlineData("", "", "Unknown")]
    public void FromMediaAndBus_ShouldAddTheBusWhenItIsNvmeOrSata(string mediaType, string busType, string expected)
    {
        var type = DiskType.FromMediaAndBus(mediaType, busType);
        Assert.Equal(expected, type);
    }

    [Theory]
    [InlineData("Solid State Drive", "SSD")]
    [InlineData("Fixed hard disk media", "HDD")]
    [InlineData("Removable Media", "Unknown")]
    [InlineData("", "Unknown")]
    public void FromWmiMediaType_ShouldReadTheWords(string mediaType, string expected)
    {
        var type = DiskType.FromWmiMediaType(mediaType);
        Assert.Equal(expected, type);
    }
}
