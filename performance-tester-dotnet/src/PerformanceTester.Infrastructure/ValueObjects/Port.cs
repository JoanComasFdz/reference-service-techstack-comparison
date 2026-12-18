using System.Globalization;
using PerformanceTester.Functional;
using static PerformanceTester.Functional.Result<PerformanceTester.Infrastructure.ValueObjects.Port, string>;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object representing a valid network port (1–65535).
/// Invalid states are unrepresentable — use <see cref="Parse(int)"/> or <see cref="Parse(string)"/> at parse boundaries.
/// </summary>
public sealed record Port
{
    /// <summary>The validated port number.</summary>
    public int Value { get; }

    private Port(int value) => Value = value;

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is not in the range 1–65535.
    /// </summary>
    public static Result<Port, string> Parse(int value)
    {
        if (value is < 1 or > 65535)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Port must be between 1 and 65535 (got: {value})");
            return new Failure(message);
        }

        var port = new Port(value);
        return new Success(port);
    }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is not a whole number or not in the range 1–65535.
    /// </summary>
    public static Result<Port, string> Parse(string value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? Parse(parsed)
            : new Failure($"Port must be a number (got: '{value}')");

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
