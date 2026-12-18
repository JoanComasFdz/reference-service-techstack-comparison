using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How many k6 virtual users send requests at the same time. At least one.
/// </summary>
public sealed record VirtualUsers
{
    private VirtualUsers(int value) => Value = value;

    /// <summary>The number of virtual users.</summary>
    public int Value { get; }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is less than one.
    /// </summary>
    public static Result<VirtualUsers, string> Parse(int value)
    {
        if (value < 1)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Virtual users must be at least 1 (got: {value})");
            return new Result<VirtualUsers, string>.Failure(message);
        }

        var users = new VirtualUsers(value);
        return new Result<VirtualUsers, string>.Success(users);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
