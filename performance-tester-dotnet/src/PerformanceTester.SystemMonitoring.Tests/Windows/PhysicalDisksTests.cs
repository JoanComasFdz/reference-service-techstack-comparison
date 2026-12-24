using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Windows;

namespace PerformanceTester.SystemMonitoring.Tests.Windows;

public sealed class PhysicalDisksTests
{
    public sealed class Parse
    {
        [Fact]
        public void SeveralDisks_ListsTheLargeOnesThatAreNotVirtual()
        {
            MachineDisk[] expected =
            [
                new() { Name = "Samsung SSD 990 PRO 2TB", Size = "1.9T", Type = "SSD (NVMe)", Model = "Samsung SSD 990 PRO 2TB" },
                new() { Name = "WDC WD40EZAZ-00SF3B0", Size = "3.7T", Type = "HDD (SATA)", Model = "WDC WD40EZAZ-00SF3B0" },
                new() { Name = "Unknown Disk", Size = "931.5G", Type = "SCM" },
            ];

            var disks = Cultures.Under(Cultures.German, () => PhysicalDisks.Parse(Samples.PhysicalDisks)).OrThrow();
            Assert.Equal(expected, disks);
        }

        [Fact]
        public void OneDisk_ReadsTheObject()
        {
            MachineDisk[] expected = [new() { Name = "KINGSTON SNV2S1000G", Size = "931.5G", Type = "SSD (NVMe)", Model = "KINGSTON SNV2S1000G" }];

            var disks = PhysicalDisks.Parse(Samples.OnePhysicalDisk).OrThrow();
            Assert.Equal(expected, disks);
        }

        [Fact]
        public void TheTypesAsNumbers_NamesThem()
        {
            MachineDisk[] expected = [new() { Name = "Samsung SSD 870 EVO 1TB", Size = "931.5G", Type = "SSD (SATA)", Model = "Samsung SSD 870 EVO 1TB" }];

            var disks = PhysicalDisks.Parse(Samples.PhysicalDiskAsNumbers).OrThrow();
            Assert.Equal(expected, disks);
        }

        [Fact]
        public void AnEmptyName_IsAnUnknownDiskWithoutModel()
        {
            const string output = """[ { "FriendlyName": "", "Size": 1000204886016, "MediaType": "HDD", "BusType": "SATA" } ]""";
            MachineDisk[] expected = [new() { Name = "Unknown Disk", Size = "931.5G", Type = "HDD (SATA)" }];

            var disks = PhysicalDisks.Parse(output).OrThrow();
            Assert.Equal(expected, disks);
        }

        [Theory]
        [InlineData("", "didn't print JSON")]
        [InlineData("Get-PhysicalDisk : Access denied", "didn't print JSON")]
        [InlineData("[]", "printed no disk")]
        public void WithoutADisk_Fails(string output, string expectedReason)
        {
            var parsed = PhysicalDisks.Parse(output);
            var failure = Assert.IsType<Result<IReadOnlyList<MachineDisk>, string>.Failure>(parsed);
            Assert.Contains(expectedReason, failure.Error);
        }

        [Fact]
        public void ALineBreakInTheName_KeepsTheNameOnOneLine()
        {
            const string output = """[ { "FriendlyName": "Samsung SSD\n990 PRO  ", "Size": 2000398934016, "MediaType": "SSD", "BusType": "NVMe" } ]""";
            MachineDisk[] expected = [new() { Name = "Samsung SSD 990 PRO", Size = "1.9T", Type = "SSD (NVMe)", Model = "Samsung SSD 990 PRO" }];

            var disks = PhysicalDisks.Parse(output).OrThrow();
            Assert.Equal(expected, disks);
        }
    }
}
