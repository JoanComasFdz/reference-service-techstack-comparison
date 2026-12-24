namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// Decides when a warmup's rate has stopped improving, from the rates of its batches, oldest first. The same rule
/// applies to every service, so the warmup is the same procedure for all of them.
/// </summary>
/// <remarks>
/// A JIT runtime speeds up in steps as it compiles more methods, and a batch's rate is noisy (±5-10 % on a native
/// service), so comparing one batch with the next stops too early. The rule compares two long windows instead: the
/// median of the last <see cref="Window"/> batches with the median of the <see cref="Window"/> before them. Sized on the
/// 2026-12-18 run in <c>docs/jit-warmup-sizing.md</c>: services without a ramp stop at the first check, Spring Boot on
/// the JVM after about 10,000-15,000 events and 22,000-26,000 API calls.
/// </remarks>
internal static class SteadyRate
{
    /// <summary>Events in one warmup batch.</summary>
    public const int EventBatch = 500;

    /// <summary>API calls in one warmup batch, for the read API and for the write API.</summary>
    public const int ApiCallBatch = 1000;

    /// <summary>Batches in each of the two windows that are compared.</summary>
    public const int Window = 6;

    /// <summary>How much faster the last window may be than the one before, and still count as steady: 3 %.</summary>
    public const double Tolerance = 0.03;

    /// <summary>
    /// Whether the median rate of the last <see cref="Window"/> batches is less than <see cref="Tolerance"/> above the
    /// median of the <see cref="Window"/> batches before them. False with fewer than two windows of batches: too few to
    /// tell.
    /// </summary>
    public static bool IsSteady(IReadOnlyList<double> batchRates)
    {
        if (batchRates.Count < 2 * Window)
        {
            return false;
        }

        var lastWindow = batchRates.Skip(batchRates.Count - Window);
        var windowBefore = batchRates.Skip(batchRates.Count - 2 * Window).Take(Window);
        var last = CalculateMedian(lastWindow);
        var before = CalculateMedian(windowBefore);
        return last < before * (1 + Tolerance);
    }

    /// <summary>The median of <paramref name="values"/>, at least one.</summary>
    public static double CalculateMedian(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
