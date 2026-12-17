using ScottPlot;
using SkiaSharp;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Renders the panels' plots and stacks them, top to bottom, into one PNG image, in memory.
/// </summary>
internal static class ChartImage
{
    private const int PngQuality = 100;

    /// <summary>The PNG bytes of <paramref name="plots"/> stacked; each panel as tall as <paramref name="chart"/> says.</summary>
    public static byte[] Encode(IReadOnlyList<Plot> plots, Chart chart, ChartConfig config)
    {
        var width = config.Dimensions.Width;
        var bitmaps = plots.Select((plot, index) => Render(plot, width, chart.Panels[index].Height)).ToList();
        try
        {
            var height = bitmaps.Sum(bitmap => bitmap.Height);
            using var combined = new SKBitmap(width, height);
            using var canvas = new SKCanvas(combined);
            canvas.Clear(SKColors.White);
            var top = 0;
            foreach (var bitmap in bitmaps)
            {
                canvas.DrawBitmap(bitmap, 0, top);
                top += bitmap.Height;
            }

            using var data = combined.Encode(SKEncodedImageFormat.Png, PngQuality);
            return data.ToArray();
        }
        finally
        {
            foreach (var bitmap in bitmaps)
            {
                bitmap.Dispose();
            }
        }
    }

    private static SKBitmap Render(Plot plot, int width, int height)
    {
        var image = plot.GetImage(width, height);
        var bytes = image.GetImageBytes();
        return SKBitmap.Decode(bytes);
    }
}
