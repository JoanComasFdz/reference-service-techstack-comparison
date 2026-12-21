namespace PerformanceTester.Reporting.Comparisons;

/// <summary>The place an <paramref name="Estimate"/> took in a ranked column: 0 is the first.</summary>
internal sealed record Placing(Estimate Estimate, int Place);
