using MathNet.Numerics.Distributions;

namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// How far a run's average could be off from its own samples: the half-width of the 95 % confidence interval of their
/// mean. Neighbouring samples of a run move together (a slow second is often followed by another), so the samples count
/// as fewer independent ones: n × (1 − r) / (1 + r), with r their lag-1 autocorrelation (0 when negative).
/// </summary>
/// <remarks>
/// It covers the noise inside one run, not what differs from one run to the next (the JIT's choices, the machine's
/// state): that needs repeated runs.
/// </remarks>
internal static class MeanMargin
{
    /// <summary>Fewer samples than this give no margin.</summary>
    private const int MinimumSamples = 3;

    /// <summary>
    /// The margin of the mean of <paramref name="samples"/> (oldest first), in their unit; 0 when they never vary;
    /// null when it can't be estimated: fewer than 3 samples, or fewer than 2 independent ones (a series that is still
    /// ramping up moves together so much that it counts as about one). Null is not 0: the noise is unknown, not zero, so
    /// such a value can't win a place over another (<c>Medals</c>).
    /// </summary>
    public static double? Calculate(IReadOnlyList<double> samples)
    {
        if (samples.Count < MinimumSamples)
        {
            return null;
        }

        var mean = samples.Average();
        var squares = samples.Sum(sample => (sample - mean) * (sample - mean));
        if (squares == 0)
        {
            return 0;
        }

        var following = samples.Skip(1);
        var neighbours = samples.Zip(following, (previous, next) => (previous - mean) * (next - mean)).Sum();
        var autocorrelation = Math.Max(0, neighbours / squares);
        var independent = samples.Count * (1 - autocorrelation) / (1 + autocorrelation);
        if (independent < 2)
        {
            return null;
        }

        var standardDeviation = Math.Sqrt(squares / (samples.Count - 1));
        var standardError = standardDeviation / Math.Sqrt(independent);
        var t = StudentT.InvCDF(0, 1, independent - 1, 0.975);
        return t * standardError;
    }
}
