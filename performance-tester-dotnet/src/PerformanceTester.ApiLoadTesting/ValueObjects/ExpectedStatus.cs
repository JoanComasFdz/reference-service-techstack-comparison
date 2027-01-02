using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>The HTTP status a call must answer with to count as a success, such as 200: 100 to 599.</summary>
public sealed record ExpectedStatus
{
    private ExpectedStatus(int value) => Value = value;

    /// <summary>The status code.</summary>
    public int Value { get; }

    /// <summary>Parses <paramref name="value"/>. Fails when it is outside 100 to 599.</summary>
    public static Result<ExpectedStatus, string> Parse(int value)
    {
        if (value is < 100 or > 599)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Expected status must be between 100 and 599 (got: {value})");
            return new Result<ExpectedStatus, string>.Failure(message);
        }

        var status = new ExpectedStatus(value);
        return new Result<ExpectedStatus, string>.Success(status);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
