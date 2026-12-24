namespace PerformanceTester.SystemMonitoring.Linux;

/// <summary>
/// The disks from <c>lsblk</c>'s output: one line per block device, <c>NAME SIZE TYPE</c>, the size in bytes.
/// </summary>
internal static class Lsblk
{
    /// <summary>The command.</summary>
    public const string FileName = "lsblk";

    /// <summary>
    /// Whole devices only (<c>-d</c>), without a header (<c>-n</c>), the name, size in bytes and type (<c>-o</c>).
    /// </summary>
    public const string Arguments = "-dno NAME,SIZE,TYPE --bytes";

    /// <summary>The longest wait for it.</summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Each device of type <c>disk</c> of at least <see cref="Hardware.DiskSize.MinimumGb"/> (loops, ROMs, zram and
    /// small disks left out), its type guessed from its name. No model: <c>lsblk</c> isn't asked for one. A line with
    /// fewer than three fields is skipped; a size that isn't a number counts as 0, so the disk is left out.
    /// </summary>
    public static IReadOnlyList<MachineDisk> ParseDisks(string output) =>
        TextLines.Split(output)
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(fields => fields.Length >= 3 && fields[2] == "disk")
            .Select(fields => (Name: fields[0], Bytes: ParseBytes(fields[1])))
            .Where(device => Hardware.DiskSize.IsListed(device.Bytes))
            .Select(device => ToMachineDisk(device.Name, device.Bytes))
            .ToList();

    private static long ParseBytes(string size)
    {
        return long.TryParse(size, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bytes) ? bytes : 0;
    }

    private static MachineDisk ToMachineDisk(string name, long bytes) => new()
    {
        Name = name,
        Size = Hardware.DiskSize.Format(bytes),
        Type = Hardware.DiskType.FromDeviceName(name),
    };
}
