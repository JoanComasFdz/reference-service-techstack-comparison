using JoanComasFdz.AssertingThat;
using PerformanceTester.Reporting.Charts;
using SkiaSharp;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the PNG file <see cref="ChartGenerator"/> drew.
/// </summary>
public static class ChartPngAssertions
{
    private const long MinimumBytes = 10_000;
    private const long MaximumBytes = 5_000_000;

    /// <summary>
    /// Asserts that the file starts with the PNG signature and is between 10 KB and 5 MB: neither empty nor corrupted.
    /// </summary>
    public static async Task<AssertingThat<ChartPng>> IsAValidPng(
        this AssertingThat<ChartPng> assertingThat)
    {
        byte[] signature = [0x89, 0x50, 0x4E, 0x47]; // \x89 P N G

        var path = assertingThat.InstanceToAssert.Path;
        var fileInfo = new FileInfo(path);
        Assert.InRange(fileInfo.Length, MinimumBytes, MaximumBytes);
        var header = new byte[signature.Length];
        await using var stream = File.OpenRead(path);
        await stream.ReadExactlyAsync(header, CancellationToken.None);
        Assert.Equal(signature, header);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the image is the height of the throughput panel and the four resource panels, stacked.
    /// </summary>
    public static AssertingThat<ChartPng> StacksFivePanels(
        this AssertingThat<ChartPng> assertingThat)
    {
        var dimensions = ChartConfig.Default.Dimensions;
        var expectedHeight = dimensions.ThroughputHeight + (4 * dimensions.Height);
        using var bitmap = SKBitmap.Decode(assertingThat.InstanceToAssert.Path);
        Assert.Equal(expectedHeight, bitmap.Height);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the image is <paramref name="expectedWidth"/> by <paramref name="expectedHeight"/> pixels.
    /// </summary>
    public static AssertingThat<ChartPng> MeasuresPixels(
        this AssertingThat<ChartPng> assertingThat,
        int expectedWidth,
        int expectedHeight)
    {
        using var bitmap = SKBitmap.Decode(assertingThat.InstanceToAssert.Path);
        Assert.NotNull(bitmap);
        Assert.Equal(expectedWidth, bitmap.Width);
        Assert.Equal(expectedHeight, bitmap.Height);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the image is at least <paramref name="minimumWidth"/> pixels wide.
    /// </summary>
    public static AssertingThat<ChartPng> IsAtLeastWide(
        this AssertingThat<ChartPng> assertingThat,
        int minimumWidth)
    {
        using var bitmap = SKBitmap.Decode(assertingThat.InstanceToAssert.Path);
        Assert.NotNull(bitmap);
        Assert.True(bitmap.Width >= minimumWidth, $"Image width {bitmap.Width}px should be at least {minimumWidth}px");
        return assertingThat;
    }
}
