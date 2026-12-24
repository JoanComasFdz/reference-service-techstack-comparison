using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Tests.Hardware;

public sealed class DiskSizeTests
{
    public sealed class IsListed
    {
        [Theory]
        [InlineData(536870912000, true)]   // 500 GiB
        [InlineData(536870911999, false)]
        [InlineData(512110190592, false)]  // a "512 GB" disk is 476.9 GiB
        public void SizesFrom500Gb_AreListed(long bytes, bool expected)
        {
            var listed = DiskSize.IsListed(bytes);
            Assert.Equal(expected, listed);
        }
    }

    public sealed class Format
    {
        [Theory]
        [InlineData(1000204886016, "931.5G")]
        [InlineData(1073741824000, "1.0T")]   // 1000 GiB
        [InlineData(2000398934016, "1.9T")]
        public void SizesBelowAndFrom1000Gb_UseGAndT(long bytes, string expected)
        {
            var size = Cultures.Under(Cultures.German, () => DiskSize.Format(bytes));
            Assert.Equal(expected, size);
        }
    }
}
