using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// How the chart looks: fonts, line widths, fill, grid, sizes and colours. Fixed values, never configured.
/// </summary>
internal static class ChartStyle
{
    // Fonts. DejaVu Sans renders the same on every platform; sizes in pixels.

    /// <summary>The font of every text on the chart.</summary>
    public const string FontName = "DejaVu Sans";

    /// <summary>The title's font size.</summary>
    public const float TitleFontSize = 36f;

    /// <summary>The axis labels' font size.</summary>
    public const float AxisLabelFontSize = 26f;

    /// <summary>The legends' font size.</summary>
    public const float LegendFontSize = 22f;

    /// <summary>The phase labels' font size.</summary>
    public const float PhaseLabelFontSize = 22f;

    // Lines and fill.

    /// <summary>The width of a series' line.</summary>
    public const float PrimaryLineWidth = 4f;

    /// <summary>The width of a series' dashed average line.</summary>
    public const float AverageLineWidth = 3f;

    /// <summary>The width of a phase boundary line.</summary>
    public const float BoundaryLineWidth = 3f;

    /// <summary>The fill under a primary series (throughput, CPU), 0 to 1.</summary>
    public const double PrimaryFillAlpha = 0.3;

    /// <summary>The fill under a secondary series (RAM), 0 to 1.</summary>
    public const double SecondaryFillAlpha = 0.2;

    // Grid.

    /// <summary>The grid lines' alpha, 0 to 1.</summary>
    public const double GridLineAlpha = 0.3;

    /// <summary>The grid lines' colour: #cccccc.</summary>
    public static readonly Color GridLine = Color.FromHex("#cccccc");

    // Sizes, in pixels.

    /// <summary>The chart's width.</summary>
    public const int Width = 2400;

    /// <summary>A resource panel's height.</summary>
    public const int Height = 480;

    /// <summary>The throughput panel's height: taller, for the title and 3 legend items (events, read API, write API).</summary>
    public const int ThroughputHeight = 900;

    /// <summary>The padding left of a panel.</summary>
    public const int PaddingLeft = 100;

    /// <summary>The padding right of a panel, where the legend goes.</summary>
    public const int PaddingRight = 480;

    /// <summary>The padding under a panel.</summary>
    public const int PaddingBottom = 50;

    /// <summary>The padding above a panel without the title.</summary>
    public const int PaddingTop = 50;

    /// <summary>The padding above the panel with the title.</summary>
    public const int PaddingTopWithTitle = 100;

    // Throughput colours (the first panel).

    /// <summary>Events throughput line: #2ecc71 (green).</summary>
    public static readonly Color EventsPrimary = Color.FromHex("#2ecc71");

    /// <summary>Events throughput average: #27ae60 (darker green).</summary>
    public static readonly Color EventsAverage = Color.FromHex("#27ae60");

    /// <summary>API throughput line: #e67e22 (orange).</summary>
    public static readonly Color ApiPrimary = Color.FromHex("#e67e22");

    /// <summary>API throughput average: #d35400 (darker orange).</summary>
    public static readonly Color ApiAverage = Color.FromHex("#d35400");

    /// <summary>Write API throughput line: #8e44ad (purple).</summary>
    public static readonly Color WriteApiPrimary = Color.FromHex("#8e44ad");

    /// <summary>Write API throughput average: #6c3483 (darker purple).</summary>
    public static readonly Color WriteApiAverage = Color.FromHex("#6c3483");

    // Resource colours (one panel each: <see cref="ResourceColors"/>).

    /// <summary>Service CPU: #3498db (blue).</summary>
    public static readonly Color ServiceCpu = Color.FromHex("#3498db");

    /// <summary>Service CPU average: #2980b9 (darker blue).</summary>
    public static readonly Color ServiceCpuAvg = Color.FromHex("#2980b9");

    /// <summary>Service RAM: #e74c3c (red).</summary>
    public static readonly Color ServiceRam = Color.FromHex("#e74c3c");

    /// <summary>Service RAM average: #c0392b (darker red).</summary>
    public static readonly Color ServiceRamAvg = Color.FromHex("#c0392b");

    /// <summary>RabbitMQ CPU: #9b59b6 (purple).</summary>
    public static readonly Color RabbitMqCpu = Color.FromHex("#9b59b6");

    /// <summary>RabbitMQ CPU average: #8e44ad (darker purple).</summary>
    public static readonly Color RabbitMqCpuAvg = Color.FromHex("#8e44ad");

    /// <summary>RabbitMQ RAM: #e67e22 (orange).</summary>
    public static readonly Color RabbitMqRam = Color.FromHex("#e67e22");

    /// <summary>RabbitMQ RAM average: #d35400 (darker orange).</summary>
    public static readonly Color RabbitMqRamAvg = Color.FromHex("#d35400");

    /// <summary>PostgreSQL CPU: #16a085 (teal).</summary>
    public static readonly Color PostgresCpu = Color.FromHex("#16a085");

    /// <summary>PostgreSQL CPU average: #138d75 (darker teal).</summary>
    public static readonly Color PostgresCpuAvg = Color.FromHex("#138d75");

    /// <summary>PostgreSQL RAM: #f39c12 (gold).</summary>
    public static readonly Color PostgresRam = Color.FromHex("#f39c12");

    /// <summary>PostgreSQL RAM average: #e67e22 (orange).</summary>
    public static readonly Color PostgresRamAvg = Color.FromHex("#e67e22");

    /// <summary>System CPU: #34495e (dark grey).</summary>
    public static readonly Color SystemCpu = Color.FromHex("#34495e");

    /// <summary>System CPU average: #2c3e50 (darker grey).</summary>
    public static readonly Color SystemCpuAvg = Color.FromHex("#2c3e50");

    /// <summary>System RAM: #c0392b (dark red).</summary>
    public static readonly Color SystemRam = Color.FromHex("#c0392b");

    /// <summary>System RAM average: #a93226 (darker red).</summary>
    public static readonly Color SystemRamAvg = Color.FromHex("#a93226");

    // Phase colours.

    /// <summary>The consume phase's start line and label: #27ae60 (green).</summary>
    public static readonly Color ConsumePhase = Color.FromHex("#27ae60");

    /// <summary>The consume phase's end line: #2980b9 (blue).</summary>
    public static readonly Color ConsumeBoundary = Color.FromHex("#2980b9");

    /// <summary>The API phase's lines and label: #e67e22 (orange).</summary>
    public static readonly Color ApiPhase = Color.FromHex("#e67e22");

    /// <summary>The write API phase's lines and label: #8e44ad (purple).</summary>
    public static readonly Color WriteApiPhase = Color.FromHex("#8e44ad");
}
