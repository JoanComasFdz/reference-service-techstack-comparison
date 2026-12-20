using PerformanceTester.Reporting.Files;

namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// The statistics of a report's series: sample standard deviation (N-1), CV% = stdDev / mean * 100, a min that
/// excludes zeros, and a mode over values rounded to integers.
/// </summary>
internal static class SampleStatistics
{
    /// <summary>
    /// Calculates average (mean) of values.
    /// Returns NaN if collection is empty: nothing was measured, which is not the same as 0, and must not win a
    /// "lower is better" medal (<see cref="Comparisons.Medals"/> skips NaN).
    /// </summary>
    public static double CalculateAverage(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return double.NaN;
        }

        return valuesList.Average();
    }

    /// <summary>
    /// Calculates sample standard deviation (N-1 denominator).
    /// Returns 0.0 if fewer than 2 values.
    /// </summary>
    public static double CalculateStandardDeviation(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count < 2)
        {
            return 0.0;
        }

        return Statistics.StandardDeviation(valuesList);
    }

    /// <summary>
    /// Calculates coefficient of variation as percentage.
    /// Formula: (standardDeviation / mean) * 100.
    /// Returns 0.0 if mean is zero (division by zero).
    /// </summary>
    /// <remarks>
    /// Lower CV% indicates more stable, consistent performance.
    /// Typical interpretation:
    /// - CV% &lt; 10%: Low variability (very stable)
    /// - CV% 10-20%: Moderate variability
    /// - CV% &gt; 20%: High variability (unstable)
    /// </remarks>
    public static double CalculateCoefficientOfVariation(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count < 2)
        {
            return 0.0;
        }

        var mean = valuesList.Average();
        if (mean == 0.0)
        {
            return 0.0;
        }

        var stdDev = Statistics.StandardDeviation(valuesList);
        return (stdDev / mean) * 100.0;
    }

    /// <summary>
    /// Calculates mode (most frequently occurring value).
    /// Values are rounded to nearest integer before frequency analysis.
    /// Returns 0 if collection is empty. A tie goes to the higher value.
    /// </summary>
    public static int CalculateMode(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return 0;
        }

        // Round to nearest integer and count frequency
        var frequencies = valuesList
            .Select(v => (int)Math.Round(v))
            .GroupBy(v => v)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Key) // Tie-breaker: prefer higher value
            .FirstOrDefault();

        return frequencies?.Key ?? 0;
    }

    /// <summary>
    /// Calculates minimum value, excluding zeros.
    /// Returns 0.0 if no non-zero values exist. The average includes the zeros.
    /// </summary>
    public static double CalculateMinExcludingZeros(IEnumerable<double> values)
    {
        var nonZeroValues = values.Where(v => v > 0).ToList();
        if (nonZeroValues.Count == 0)
        {
            return 0.0;
        }

        return nonZeroValues.Min();
    }

    /// <summary>
    /// Calculates maximum value.
    /// Returns NaN if collection is empty (nothing was measured; see <see cref="CalculateAverage"/>).
    /// </summary>
    public static double CalculateMax(IEnumerable<double> values)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return double.NaN;
        }

        return valuesList.Max();
    }

    /// <summary>
    /// The mean time per event or call in milliseconds, 1000.0 / averageRate (1000 events/s is 1.0 ms).
    /// Not a measured response time. Returns 0.0 if average rate is zero.
    /// </summary>
    public static double CalculateAverageResponseTime(double averageRate)
    {
        if (averageRate == 0.0)
        {
            return 0.0;
        }

        return 1000.0 / averageRate;
    }

    /// <summary>
    /// Calculates throughput summary statistics for a collection of samples, oldest first.
    /// </summary>
    /// <param name="samples">Throughput samples (events or API calls), oldest first.</param>
    /// <returns>Throughput summary with all statistical metrics.</returns>
    /// <remarks>
    /// The average is the count over the time the samples cover (<see cref="CalculateOverallRate"/>), not the
    /// mean of their rates: windows differ in length, and an unweighted mean gives a short window as much say as a long
    /// one. Peak, min (zeros excluded), standard deviation and CV% describe the windows' rates.
    /// </remarks>
    public static ThroughputSummary CalculateThroughputSummary(IReadOnlyList<ThroughputMetricSample> samples)
    {
        if (samples.Count == 0)
        {
            return new ThroughputSummary
            {
                AvgRate = 0.0,
                PeakRate = 0.0,
                MinRate = 0.0,
                StdDevRate = 0.0,
                CvRate = 0.0,
                AvgResponseTimeMs = 0.0,
                TotalSamples = 0,
                TotalCount = 0
            };
        }

        var rates = samples.Select(sample => sample.Rate).ToList();
        var avgRate = CalculateOverallRate(samples);
        var peakRate = CalculateMax(rates);
        var minRate = CalculateMinExcludingZeros(rates); // Excludes zeros
        var stdDevRate = CalculateStandardDeviation(rates);
        var cvRate = CalculateCoefficientOfVariation(rates);
        var avgResponseTimeMs = CalculateAverageResponseTime(avgRate);
        var totalCount = samples[^1].CumulativeCount;

        return new ThroughputSummary
        {
            AvgRate = Math.Round(avgRate, 2),
            PeakRate = Math.Round(peakRate, 2),
            MinRate = Math.Round(minRate, 2),
            StdDevRate = Math.Round(stdDevRate, 2),
            CvRate = Math.Round(cvRate, 1), // 1 decimal place for CV%
            AvgResponseTimeMs = Math.Round(avgResponseTimeMs, 3),
            TotalSamples = samples.Count,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// The count over the time from the first sample to the last: each window weighs by its length. With one sample,
    /// its rate. 0 when the samples cover no time.
    /// </summary>
    /// <param name="samples">At least one sample, oldest first.</param>
    /// <remarks>
    /// Each window starts at the previous sample, so the windows after the first cover exactly that time. The first
    /// window is left out: its start isn't stored, and in reports written before the window restarted with each tracking
    /// call it spans the idle time before the run.
    /// </remarks>
    public static double CalculateOverallRate(IReadOnlyList<ThroughputMetricSample> samples)
    {
        var first = samples[0];
        var last = samples[^1];
        if (samples.Count == 1)
        {
            return first.Rate;
        }

        var seconds = (last.Timestamp - first.Timestamp).TotalSeconds;
        var count = last.CumulativeCount - first.CumulativeCount;
        return seconds > 0 ? count / seconds : 0.0;
    }

    /// <summary>
    /// Calculates resource summary statistics (CPU or memory).
    /// </summary>
    /// <param name="values">Resource metric values.</param>
    /// <param name="unit">Unit of measurement (e.g., "%", "MiB").</param>
    /// <returns>Resource summary with statistical metrics.</returns>
    public static ResourceSummary CalculateResourceSummary(IEnumerable<double> values, string unit)
    {
        var valuesList = values.ToList();
        if (valuesList.Count == 0)
        {
            return new ResourceSummary
            {
                Avg = 0.0,
                Min = 0.0,
                Max = 0.0,
                Mode = 0,
                Unit = unit
            };
        }

        var avg = CalculateAverage(valuesList);
        var min = valuesList.Min();
        var max = valuesList.Max();
        var mode = CalculateMode(valuesList);

        return new ResourceSummary
        {
            Avg = Math.Round(avg, 2),
            Min = Math.Round(min, 2),
            Max = Math.Round(max, 2),
            Mode = mode,
            Unit = unit
        };
    }
}
