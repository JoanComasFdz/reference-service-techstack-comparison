using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.SystemMonitoring.Linux;

/// <summary>
/// The CPU from the text of <c>/proc/cpuinfo</c>, which has one block of <c>key : value</c> lines per logical
/// processor.
/// </summary>
internal static class ProcCpuinfo
{
    /// <summary>The file's path.</summary>
    public const string Path = "/proc/cpuinfo";

    /// <summary>
    /// The first <c>model name</c> (none on ARM: "Unknown CPU"), cleaned of control characters, the first
    /// <c>cpu MHz</c> that is a number, and the number of distinct <c>physical id</c>s (packages; 1 when there is
    /// none).
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="logicalProcessors">The logical processors the runtime sees, which the file isn't asked for.</param>
    public static MachineCpu Parse(string text, int logicalProcessors)
    {
        var pairs = TextLines.SplitPairs(text, ':');
        var model = pairs
            .Where(pair => pair.Key == "model name")
            .Select(pair => ControlCharacters.Clean(pair.Value))
            .DefaultIfEmpty(Hardware.Undetected.CpuModel)
            .First();
        var speedMhz = pairs
            .Where(pair => pair.Key == "cpu MHz")
            .Select(pair => ParseMegahertz(pair.Value))
            .FirstOrDefault(mhz => mhz is not null);
        var packages = pairs
            .Where(pair => pair.Key == "physical id")
            .Select(pair => pair.Value.Trim())
            .Distinct(StringComparer.Ordinal)
            .Count();
        return new MachineCpu
        {
            Model = model,
            LogicalProcessors = logicalProcessors,
            PhysicalProcessors = Math.Max(packages, 1),
            SpeedMhz = speedMhz,
        };
    }

    // "\t\t: 3686.400" → 3686.4, in every culture; null when it isn't a number. Null, not an Option: MachineCpu.SpeedMhz is
    // the report's JSON field, where null is left out.
    private static double? ParseMegahertz(string value)
    {
        var trimmed = value.Trim();
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var mhz) ? mhz : null;
    }
}
