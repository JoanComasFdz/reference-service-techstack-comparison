using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How many k6 virtual users send requests at the same time: 1 to 1,000.
/// </summary>
public sealed record VirtualUsers
{
    /// <summary>The most virtual users a test asks k6 for.</summary>
    public const int Maximum = 1000;

    private VirtualUsers(int value) => Value = value;

    /// <summary>The number of virtual users.</summary>
    public int Value { get; }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is outside 1 to <see cref="Maximum"/>.
    /// </summary>
    public static Result<VirtualUsers, string> Parse(int value)
    {
        if (value is < 1 or > Maximum)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Virtual users must be between 1 and {Maximum} (got: {value})");
            return new Result<VirtualUsers, string>.Failure(message);
        }

        var users = new VirtualUsers(value);
        return new Result<VirtualUsers, string>.Success(users);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
