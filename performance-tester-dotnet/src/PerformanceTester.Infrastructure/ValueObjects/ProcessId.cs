using System.Globalization;
using PerformanceTester.Functional;
using static PerformanceTester.Functional.Result<PerformanceTester.Infrastructure.ValueObjects.ProcessId, string>;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object representing a valid operating system process ID (> 0).
/// Invalid states are unrepresentable — use <see cref="Parse(int)"/> at parse boundaries.
/// </summary>
public sealed record ProcessId
{
    /// <summary>The validated process ID.</summary>
    public int Value { get; }

    private ProcessId(int value) => Value = value;

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is not positive.
    /// </summary>
    public static Result<ProcessId, string> Parse(int value)
    {
        if (value <= 0)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Process ID must be positive (got: {value})");
            return new Failure(message);
        }

        var processId = new ProcessId(value);
        return new Success(processId);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
