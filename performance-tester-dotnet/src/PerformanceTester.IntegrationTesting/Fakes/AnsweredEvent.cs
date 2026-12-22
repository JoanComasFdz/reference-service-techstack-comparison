namespace PerformanceTester.IntegrationTesting.Fakes;

/// <summary>An event the fake reference service answered: when it received it, and when it had published its answer.</summary>
public sealed record AnsweredEvent(DateTimeOffset Received, DateTimeOffset Published);
