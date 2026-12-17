using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Draws a <see cref="Chart"/>'s panels on new ScottPlot plots: series filled underneath with a dashed average line,
/// dotted phase lines on every panel, the phase labels and the title on the top one, the time axis label on the bottom
/// one, and the same time range on all. It only creates and returns new plots.
/// </summary>
internal static class PanelDrawing
{
    private const double TopHeadroom = 1.1;
    private const double PhaseLabelHeight = 0.95;
    private const double PhaseLineAlpha = 0.6;

    /// <summary>One plot per panel, top to bottom.</summary>
    public static IReadOnlyList<Plot> Draw(Chart chart, ChartConfig config)
    {
        var plots = chart.Panels.Select(panel => DrawPanel(panel, chart.PhaseLines, config)).ToList();
        AddTitleAndPhaseLabels(plots[0], chart, config);
        ConfigureBottomPlot(plots[^1], config);
        SyncTimeRange(plots);
        return plots;
    }

    private static Plot DrawPanel(Panel panel, IReadOnlyList<PhaseLine> phaseLines, ChartConfig config)
    {
        var plot = new Plot();
        ConfigureAxisLabel(plot.Axes.Left, panel.Left, config.Font);
        panel.Right.Match(
            right => ConfigureAxisLabel(plot.Axes.Right, right.Value, config.Font),
            none => { });
        if (panel.Series.Count == 0 && panel.Right is Functional.Option<AxisLabel>.Some)
        {
            // An empty resource panel keeps both axes, with a default range, so the panels line up.
            plot.Axes.Left.IsVisible = true;
            plot.Axes.Right.IsVisible = true;
            plot.Axes.SetLimitsY(0, 100);
            plot.Axes.Right.Min = 0;
            plot.Axes.Right.Max = 1000;
        }

        foreach (var series in panel.Series)
        {
            AddSeries(plot, series, config);
        }

        foreach (var phaseLine in phaseLines)
        {
            AddPhaseLine(plot, phaseLine, config);
        }

        ApplyStandardConfiguration(plot, panel, config);
        return plot;
    }

    private static void AddSeries(Plot plot, Series series, ChartConfig config)
    {
        var times = series.Times.ToArray();
        var values = series.Values.ToArray();
        var scatter = plot.Add.Scatter(times, values);
        scatter.Color = series.Line;
        scatter.LineWidth = config.Line.PrimaryLineWidth;
        scatter.FillY = true;
        scatter.FillYColor = series.Line.WithAlpha(series.FillAlpha);
        scatter.LegendText = series.Legend;
        var average = plot.Add.HorizontalLine(series.Average);
        average.Color = series.AverageLine;
        average.LineWidth = config.Line.AverageLineWidth;
        average.LinePattern = LinePattern.Dashed;
        if (series.Axis == YAxis.Right)
        {
            scatter.Axes.YAxis = plot.Axes.Right;
            average.Axes.YAxis = plot.Axes.Right;
        }
    }

    private static void AddPhaseLine(Plot plot, PhaseLine phaseLine, ChartConfig config)
    {
        var line = plot.Add.VerticalLine(phaseLine.Time);
        line.Color = phaseLine.Color.WithAlpha(PhaseLineAlpha);
        line.LinePattern = LinePattern.Dotted;
        line.LineWidth = config.Line.BoundaryLineWidth;
    }

    private static void ConfigureAxisLabel(ScottPlot.IAxis axis, AxisLabel label, FontConfig font)
    {
        axis.Label.Text = label.Text;
        axis.Label.ForeColor = label.Color;
        axis.Label.Bold = true;
        axis.Label.FontSize = font.AxisLabelFontSize;
        axis.Label.FontName = font.FontName;
    }

    private static void ApplyStandardConfiguration(Plot plot, Panel panel, ChartConfig config)
    {
        var gridColor = Color.FromHex(config.Grid.LineColorHex);
        plot.Grid.MajorLineColor = gridColor.WithAlpha(config.Grid.LineAlpha);
        plot.ShowLegend(Edge.Right);
        plot.Legend.OutlineColor = Colors.Transparent;
        plot.Legend.ShadowColor = Colors.Transparent;
        plot.Legend.FontSize = config.Font.LegendFontSize;
        plot.Legend.FontName = config.Font.FontName;
        plot.Legend.Orientation = Orientation.Vertical;
        plot.Legend.InterItemPadding = new PixelPadding(0, 0, 15, 0);
        var dimensions = config.Dimensions;
        var top = panel.HasTitle ? dimensions.PaddingTopWithTitle : dimensions.PaddingTop;
        var padding = new PixelPadding(dimensions.PaddingLeft, dimensions.PaddingRight, dimensions.PaddingBottom, top);
        plot.Layout.Fixed(padding);
        var ticks = new ScottPlot.TickGenerators.DateTimeAutomatic { LabelFormatter = time => time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) };
        plot.Axes.Bottom.TickGenerator = ticks;
    }

    /// <summary>The top panel: 10% headroom above its highest value, the phase labels near the top, and the title.</summary>
    private static void AddTitleAndPhaseLabels(Plot plot, Chart chart, ChartConfig config)
    {
        plot.Axes.AutoScale();
        var limits = plot.Axes.GetLimits();
        var top = limits.Top * TopHeadroom;
        plot.Axes.SetLimitsY(limits.Bottom, top);
        foreach (var phaseLabel in chart.PhaseLabels)
        {
            var text = plot.Add.Text(phaseLabel.Text, phaseLabel.Time, top * PhaseLabelHeight);
            text.LabelFontColor = phaseLabel.Color;
            text.LabelFontSize = config.Font.PhaseLabelFontSize;
            text.LabelFontName = config.Font.FontName;
            text.LabelBold = true;
            text.LabelAlignment = Alignment.UpperCenter;
        }

        plot.Axes.Title.Label.Text = chart.Title;
        plot.Axes.Title.Label.FontSize = config.Font.TitleFontSize;
        plot.Axes.Title.Label.FontName = config.Font.FontName;
        plot.Axes.Title.Label.Bold = true;
    }

    /// <summary>The bottom panel: the "Time" label, and its tick labels turned 45° to stay readable.</summary>
    private static void ConfigureBottomPlot(Plot plot, ChartConfig config)
    {
        plot.Axes.Bottom.Label.Text = "Time";
        plot.Axes.Bottom.Label.Bold = true;
        plot.Axes.Bottom.Label.FontSize = config.Font.AxisLabelFontSize;
        plot.Axes.Bottom.Label.FontName = config.Font.FontName;
        plot.Axes.Bottom.TickLabelStyle.Rotation = 45;
        plot.Axes.Bottom.TickLabelStyle.Alignment = Alignment.MiddleLeft;
    }

    /// <summary>Every panel gets the time range that covers all of them, so the phases line up.</summary>
    private static void SyncTimeRange(IReadOnlyList<Plot> plots)
    {
        foreach (var plot in plots)
        {
            plot.Axes.AutoScale();
        }

        var left = plots.Min(plot => plot.Axes.GetLimits().Left);
        var right = plots.Max(plot => plot.Axes.GetLimits().Right);
        foreach (var plot in plots)
        {
            plot.Axes.SetLimitsX(left, right);
        }
    }
}
