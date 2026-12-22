using MathNet.Numerics.Distributions;
using PerformanceTester.Orchestration.Run;

namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// The time one part of the warmup lost because the service wasn't yet at full speed: the time its batches took minus
/// the time the same work takes at full speed, ± <paramref name="MarginSeconds"/>. A service at full speed from the
/// first batch loses about 0 s, however fast it is; a JIT runtime loses the time it pays before it runs at full speed.
/// </summary>
/// <remarks>
/// Full speed is the median rate of the last <see cref="SteadyRate.Window"/> batches, the window the steady rule
/// compares. The margin is the 95 % interval of a sum of as many batch times as the part ran, from how much the
/// batches of that last window vary around full speed (Student's t with <see cref="SteadyRate.Window"/> − 1 degrees of
/// freedom): a native service's time lost is noise around zero, and two runs within their margins share a medal.
/// </remarks>
internal sealed record WarmupCost(double LostSeconds, double MarginSeconds)
{
    /// <summary>A part that ran nothing lost nothing.</summary>
    public static readonly WarmupCost None = new(0, 0);

    /// <summary>
    /// The time lost over <paramref name="batches"/>, oldest first; null with fewer than two windows of batches (as
    /// <see cref="SteadyRate.IsSteady"/>, too few to tell what full speed is), <see cref="None"/> with none.
    /// </summary>
    public static WarmupCost? Of(IReadOnlyList<WarmupBatch> batches)
    {
        if (batches.Count == 0)
        {
            return None;
        }

        if (batches.Count < 2 * SteadyRate.Window)
        {
            return null;
        }

        var lastWindow = batches.Skip(batches.Count - SteadyRate.Window).ToList();
        var rates = lastWindow.Select(batch => batch.Rate);
        var fullSpeed = SteadyRate.Median(rates);
        var took = batches.Sum(batch => batch.Took.TotalSeconds);
        var units = batches.Sum(batch => batch.Size);
        var lost = took - (units / fullSpeed);
        var residuals = lastWindow.Select(batch => batch.Took.TotalSeconds - (batch.Size / fullSpeed)).ToList();
        var margin = Margin(residuals, batches.Count);
        return new WarmupCost(lost, margin);
    }

    private static double Margin(IReadOnlyList<double> residuals, int batchCount)
    {
        var mean = residuals.Average();
        var squares = residuals.Sum(residual => (residual - mean) * (residual - mean));
        var standardDeviation = Math.Sqrt(squares / (residuals.Count - 1));
        var t = StudentT.InvCDF(0, 1, residuals.Count - 1, 0.975);
        return t * standardDeviation * Math.Sqrt(batchCount);
    }
}
