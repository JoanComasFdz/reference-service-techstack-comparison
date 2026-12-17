using PerformanceTester.Reporting.Hardware;
using PerformanceTester.Reporting.Tests.Comparisons;

namespace PerformanceTester.Reporting.Tests.Hardware;

public sealed class DiskSizeTests
{
    [Theory]
    [InlineData(536870912000, true)]   // 500 GiB
    [InlineData(536870911999, false)]
    [InlineData(512110190592, false)]  // a "512 GB" disk is 476.9 GiB
    public void IsListed_ShouldStartAt500Gb(long bytes, bool expected)
    {
        var listed = DiskSize.IsListed(bytes);
        Assert.Equal(expected, listed);
    }

    [Theory]
    [InlineData(1000204886016, "931.5G")]
    [InlineData(1073741824000, "1.0T")]   // 1000 GiB
    [InlineData(2000398934016, "1.9T")]
    public void Format_ShouldUseGBelow1000GbAndTAbove(long bytes, string expected)
    {
        var size = Cultures.Under(Cultures.German, () => DiskSize.Format(bytes));
        Assert.Equal(expected, size);
    }
}
