using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How many k6 virtual users were running when k6 counted them. Never negative; zero before they start and after they
/// stop, unlike <see cref="VirtualUsers"/>, the number a test asks for.
/// </summary>
public sealed record ActiveVirtualUsers : NonNegative<int, ActiveVirtualUsers>
{
    private ActiveVirtualUsers(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<ActiveVirtualUsers, string> Parse(int value) => Parse(value, "Active virtual users", v => new ActiveVirtualUsers(v));
}
