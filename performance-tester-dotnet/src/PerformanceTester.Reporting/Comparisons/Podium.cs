namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The place of each measured value of a ranked column, best first. Values whose gap to their place's best value is
/// within the noise of both share that place (<see cref="Medals"/>).
/// </summary>
internal sealed record Podium(IReadOnlyList<Placing> Placings);
