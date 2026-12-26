using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// The Windows host's disks, from PowerShell's <c>Get-PhysicalDisk</c>, which tells SSDs, HDDs and the bus apart.
/// </summary>
internal static class PhysicalDisks
{
    /// <summary>The query.</summary>
    public const string Command = "Get-PhysicalDisk | Select-Object FriendlyName, Size, MediaType, BusType | ConvertTo-Json";

    private const string UnknownName = "Unknown Disk";

    // Some PowerShell versions print the storage module's enumerations as their numbers.
    private static readonly IReadOnlyDictionary<string, string> MediaTypeNames = new Dictionary<string, string>
    {
        ["3"] = "HDD",
        ["4"] = "SSD",
        ["5"] = "SCM",
    };

    private static readonly IReadOnlyDictionary<string, string> BusTypeNames = new Dictionary<string, string>
    {
        ["11"] = "SATA",
        ["17"] = "NVMe",
    };

    /// <summary>
    /// Each disk of at least <see cref="DiskSize.MinimumGb"/> that isn't virtual (a name with "Virtual"), with its type
    /// from the media and the bus. Its name is cleaned of control characters; a disk without one is "Unknown Disk",
    /// with no model. Empty when every disk is small or virtual. Fails when the output isn't JSON or lists no disk.
    /// </summary>
    public static Result<IReadOnlyList<MachineDisk>, string> Parse(string output)
    {
        var read = PowerShellJson.ParseObjects(output, "disk", ToPhysicalDisk);
        return read.Select(disks => ToMachineDisks(disks));
    }

    private static PhysicalDisk ToPhysicalDisk(JsonElement element)
    {
        var friendlyName = PowerShellJson.ReadText(element, "FriendlyName");
        var name = friendlyName.Match(some => ControlCharacters.Clean(some.Value), none => string.Empty);
        var bytes = PowerShellJson.ReadNumber(element, "Size");
        var mediaType = ReadName(element, "MediaType", MediaTypeNames);
        var busType = ReadName(element, "BusType", BusTypeNames);
        return new PhysicalDisk(name, bytes, mediaType, busType);
    }

    private static string ReadName(JsonElement element, string property, IReadOnlyDictionary<string, string> names)
    {
        var text = PowerShellJson.ReadText(element, property).ValueOr(string.Empty);
        return names.GetValueOrDefault(text, text);
    }

    private static IReadOnlyList<MachineDisk> ToMachineDisks(IReadOnlyList<PhysicalDisk> disks) =>
        disks
            .Where(disk => DiskSize.IsListed(disk.Bytes))
            .Where(disk => !disk.FriendlyName.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
            .Select(ToDiskInfo)
            .ToList();

    private static MachineDisk ToDiskInfo(PhysicalDisk disk) => new()
    {
        Name = disk.FriendlyName.Length > 0 ? disk.FriendlyName : UnknownName,
        Size = DiskSize.Format(disk.Bytes),
        Type = DiskType.FromMediaAndBus(disk.MediaType, disk.BusType),
        Model = disk.FriendlyName.Length > 0 ? new Option<string>.Some(disk.FriendlyName) : new Option<string>.None(),
    };
}
