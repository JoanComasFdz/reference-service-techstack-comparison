using System.Text.RegularExpressions;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing.ValueObjects;

/// <summary>
/// A device identifier in the published events, such as <c>DEVICE-001</c>. Never empty; always <c>DEVICE-</c>
/// followed by digits.
/// </summary>
internal sealed record DeviceId : NonEmptyString
{
    private static readonly Regex Format = new(@"^DEVICE-\d+$", RegexOptions.Compiled);

    private DeviceId(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or doesn't match <c>DEVICE-NNN</c>; trims it otherwise.
    /// </summary>
    public static Result<DeviceId, string> Parse(string value) =>
        from nonEmpty in Parse(value, "Device ID", v => new DeviceId(v))
        from formatted in RequireFormat(nonEmpty)
        select formatted;

    private static Result<DeviceId, string> RequireFormat(DeviceId candidate) =>
        Format.IsMatch(candidate.Value)
            ? new Result<DeviceId, string>.Success(candidate)
            : new Result<DeviceId, string>.Failure($"Device ID must match DEVICE-NNN (got '{candidate.Value}')");
}
