namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// Whether a measured phase was still warming up: how much slower its start was than its second half.
/// </summary>
internal static class Ramp
{
    /// <summary>The share of the samples, from the start, that counts as the phase's start: 10 %.</summary>
    private const double StartShare = 0.1;

    /// <summary>
    /// How much lower the average of the first 10 % of <paramref name="rates"/> (oldest first, zero rates left out) is
    /// than the average of their second half, in percent of the second half. Negative when the start was faster. NaN
    /// with fewer than 10 rates, or when the second half averages zero.
    /// </summary>
    public static double CalculatePercent(IEnumerable<double> rates)
    {
        var nonZero = rates.Where(rate => rate > 0).ToList();
        if (nonZero.Count < 10)
        {
            return double.NaN;
        }

        var startCount = Math.Max(1, (int)(nonZero.Count * StartShare));
        var start = nonZero.Take(startCount).Average();
        var secondHalf = nonZero.Skip(nonZero.Count / 2).Average();
        return secondHalf > 0 ? (secondHalf - start) / secondHalf * 100 : double.NaN;
    }
}
