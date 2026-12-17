namespace PerformanceTester.ApiLoadTesting.Reading;

/// <summary>
/// What <see cref="OutputReader.Decide"/> returns: the state for the next line, and the actions to carry out now.
/// </summary>
internal sealed record ReadingStep(ReadingState Next, IReadOnlyList<ReadingAction> Actions);
