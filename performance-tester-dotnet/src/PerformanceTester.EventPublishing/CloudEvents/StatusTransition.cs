namespace PerformanceTester.EventPublishing.CloudEvents;

/// <summary>
/// A change of an instrument's status, from <paramref name="Previous"/> to <paramref name="Current"/>.
/// </summary>
internal sealed record StatusTransition(InstrumentStatus Previous, InstrumentStatus Current);
