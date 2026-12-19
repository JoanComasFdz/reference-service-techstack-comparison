namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The medals of a ranked column: 🥇, 🥈 and 🥉 for its three best distinct values. Runs with the same value share a
/// medal.
/// </summary>
internal static class Medals
{
    /// <summary>A value this close to a place gets its medal.</summary>
    private const double Tolerance = 0.001;

    private static readonly IReadOnlyList<string> Symbols = ["🥇", "🥈", "🥉"];

    /// <summary>The podium of a column where higher is better (throughput, total requests). Missing values (NaN) get no medal.</summary>
    public static Podium HighestFirst(IEnumerable<double> values)
    {
        var places = values.Where(IsKnown).OrderByDescending(value => value).Distinct().Take(3).ToList();
        return new Podium(places);
    }

    /// <summary>The podium of a column where lower is better (runtime, resources, variability, response time). Missing values (NaN) get no medal.</summary>
    public static Podium LowestFirst(IEnumerable<double> values)
    {
        var places = values.Where(IsKnown).Order().Distinct().Take(3).ToList();
        return new Podium(places);
    }

    /// <summary>
    /// <paramref name="text"/>, followed by the medal of the first place <paramref name="value"/> is within 0.001 of;
    /// unchanged when it is on none.
    /// </summary>
    public static string Award(string text, double value, Podium podium) =>
        podium.Places
            .Zip(Symbols)
            .Where(place => Math.Abs(value - place.First) < Tolerance)
            .Select(place => $"{text} {place.Second}")
            .DefaultIfEmpty(text)
            .First();

    private static bool IsKnown(double value) => !double.IsNaN(value);
}
