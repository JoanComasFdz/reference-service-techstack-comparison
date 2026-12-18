using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Reporting.Linux;

namespace PerformanceTester.Reporting.Mac;

/// <summary>
/// The CPU and the RAM from <c>sysctl</c>'s output on macOS: one <c>name: value</c> line per name asked for.
/// </summary>
internal static class Sysctl
{
    /// <summary>The command.</summary>
    public const string FileName = "sysctl";

    /// <summary>
    /// The CPU's model, its packages and the physical memory in bytes: names that exist on Intel and Apple silicon Macs.
    /// </summary>
    public const string Arguments = "machdep.cpu.brand_string hw.packages hw.memsize";

    /// <summary>The longest wait for it.</summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(5);

    private const double BytesPerGigabyte = 1024.0 * 1024.0 * 1024.0;

    /// <summary>
    /// The CPU: the model from <c>machdep.cpu.brand_string</c> ("Apple M3 Pro", "Intel(R) Core(TM) i9-9980HK …"),
    /// cleaned of control characters, or "Unknown CPU"; the packages from <c>hw.packages</c> (1 when it isn't a
    /// number). No speed: Apple silicon doesn't report one.
    /// </summary>
    /// <param name="output">What <c>sysctl</c> printed.</param>
    /// <param name="logicalProcessors">The logical processors the runtime sees.</param>
    public static CpuInfo Cpu(string output, int logicalProcessors)
    {
        var pairs = TextLines.Pairs(output, ':');
        var model = pairs
            .Where(pair => pair.Key == "machdep.cpu.brand_string")
            .Select(pair => ControlCharacters.Clean(pair.Value))
            .Where(value => value.Length > 0)
            .DefaultIfEmpty(Hardware.Undetected.CpuModel)
            .First();
        var packages = pairs
            .Where(pair => pair.Key == "hw.packages")
            .Select(pair => Number(pair.Value))
            .FirstOrDefault();
        return new CpuInfo
        {
            Model = model,
            LogicalProcessors = logicalProcessors,
            PhysicalProcessors = (int)Math.Max(packages, 1),
        };
    }

    /// <summary>
    /// The RAM's size from <c>hw.memsize</c>, in GB (GiB) rounded to two decimals. Nothing about speed, type or
    /// manufacturer. Fails when there is no <c>hw.memsize</c>, or it isn't a positive number of bytes.
    /// </summary>
    public static Result<RamInfo, string> Ram(string output)
    {
        var pairs = TextLines.Pairs(output, ':');
        var bytes = pairs
            .Where(pair => pair.Key == "hw.memsize")
            .Select(pair => Number(pair.Value))
            .FirstOrDefault();
        if (bytes <= 0)
        {
            return new Result<RamInfo, string>.Failure("sysctl printed no positive hw.memsize");
        }

        var totalGb = Math.Round(bytes / BytesPerGigabyte, 2);
        var ram = new RamInfo { TotalGb = totalGb };
        return new Result<RamInfo, string>.Success(ram);
    }

    // " 17179869184" → 17179869184, in every culture; 0 when it isn't a number.
    private static long Number(string value)
    {
        var trimmed = value.Trim();
        return long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }
}
