using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The medals of a ranked column: 🥇, 🥈 and 🥉 for its first three places. The best value opens the first place; each
/// next value, best first, shares that place when its gap to the place's first value is within the 95 % margin of that
/// difference (the two margins combined: √(m₁² + m₂²)), and opens the next place when it isn't. So a gap smaller than
/// the noise of the two runs wins no medal over the other, and values without a margin (exact: a margin of 0) share a
/// place only when they are the same, to within 0.1 % of the larger: a relative tolerance, so tiny values (CPU ms per
/// call, sub-millisecond latencies) that differ by more than that never share one. A value whose margin is unknown
/// (none: too few samples to estimate it) always shares the place: the gap can't be told from noise, however large it
/// looks.
/// </summary>
internal static class Medals
{
    /// <summary>Values this close (beyond their noise), as a fraction of the larger one, still share a place.</summary>
    private const double RelativeTolerance = 0.001;

    private static readonly IReadOnlyList<string> Symbols = ["🥇", "🥈", "🥉"];

    /// <summary>The podium of a column where higher is better (throughput, total requests). Only measured values have an estimate.</summary>
    public static Podium PlaceHighestFirst(IEnumerable<Estimate> estimates)
    {
        var sorted = estimates.OrderByDescending(estimate => estimate.Value);
        return Place(sorted);
    }

    /// <summary>The podium of a column where lower is better (runtime, resources, response time). Only measured values have an estimate.</summary>
    public static Podium PlaceLowestFirst(IEnumerable<Estimate> estimates)
    {
        var sorted = estimates.OrderBy(estimate => estimate.Value);
        return Place(sorted);
    }

    /// <summary>
    /// <paramref name="text"/>, followed by the medal of the place <paramref name="estimate"/> took on
    /// <paramref name="podium"/>; unchanged when it took none of the first three.
    /// </summary>
    public static string Award(string text, Estimate estimate, Podium podium) =>
        podium.Placings
            .Where(placing => placing.Estimate == estimate && placing.Place < Symbols.Count)
            .Select(placing => $"{text} {Symbols[placing.Place]}")
            .DefaultIfEmpty(text)
            .First();

    /// <summary>The place of each of <paramref name="sorted"/> (best first), each compared with its place's first value.</summary>
    private static Podium Place(IEnumerable<Estimate> sorted)
    {
        IReadOnlyList<Placing> none = [];
        var placings = sorted.Aggregate(none, PlaceNext);
        return new Podium(placings);
    }

    private static IReadOnlyList<Placing> PlaceNext(IReadOnlyList<Placing> placed, Estimate estimate)
    {
        if (placed.Count == 0)
        {
            var first = new Placing(estimate, 0);
            return [first];
        }

        var current = placed[^1].Place;
        var leader = placed.First(placing => placing.Place == current);
        var place = IsWithinNoise(leader.Estimate, estimate) ? current : current + 1;
        var placing = new Placing(estimate, place);
        return [.. placed, placing];
    }

    /// <summary>
    /// Whether the gap between <paramref name="first"/> and <paramref name="second"/> is within the noise of both;
    /// always when either's noise is unknown.
    /// </summary>
    private static bool IsWithinNoise(Estimate first, Estimate second)
    {
        var margins = from firstMargin in first.Margin
                      from secondMargin in second.Margin
                      select (First: firstMargin, Second: secondMargin);
        return margins.Match(known => IsWithinMargins(first, second, known.Value), unknown => true);
    }

    private static bool IsWithinMargins(Estimate first, Estimate second, (double First, double Second) margins)
    {
        var gap = Math.Abs(first.Value - second.Value);
        var noise = Math.Sqrt((margins.First * margins.First) + (margins.Second * margins.Second));
        var firstSize = Math.Abs(first.Value);
        var secondSize = Math.Abs(second.Value);
        var tolerance = RelativeTolerance * Math.Max(firstSize, secondSize);
        return gap <= noise + tolerance;
    }
}
