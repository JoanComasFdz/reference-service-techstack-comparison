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
    /// The margin of the mean of <paramref name="samples"/> (oldest first), in their unit; 0 when it can't be
    /// estimated: fewer than 3 samples, fewer than 2 independent ones, or samples that never vary.
    /// </summary>
    public static double Of(IReadOnlyList<double> samples)
    {
        if (samples.Count < MinimumSamples)
        {
            return 0;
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
            return 0;
        }

        var standardDeviation = Math.Sqrt(squares / (samples.Count - 1));
        var standardError = standardDeviation / Math.Sqrt(independent);
        var t = StudentT.InvCDF(0, 1, independent - 1, 0.975);
        return t * standardError;
    }

    /// <summary>
    /// The margin of the mean of all the samples of <paramref name="segments"/>, each a part of the run at its own level
    /// (the event test, the API test): each part's margin weighs by its share of the samples. Mixing parts at different
    /// levels into one series would count the step between them as noise.
    /// </summary>
    public static double OfSegments(IReadOnlyList<IReadOnlyList<double>> segments)
    {
        var total = segments.Sum(segment => segment.Count);
        if (total == 0)
        {
            return 0;
        }

        var variance = segments.Sum(segment => WeightedSquare(segment, total));
        return Math.Sqrt(variance);
    }

    private static double WeightedSquare(IReadOnlyList<double> segment, int total)
    {
        var margin = Of(segment);
        var weight = (double)segment.Count / total;
        return weight * weight * margin * margin;
    }
}
