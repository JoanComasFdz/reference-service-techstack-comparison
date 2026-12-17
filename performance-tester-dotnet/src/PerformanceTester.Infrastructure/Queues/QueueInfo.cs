namespace PerformanceTester.Infrastructure.Queues;

/// <summary>
/// A queue as the Management API lists it; only the field the cleaner needs.
/// </summary>
/// <param name="Name">The queue's name.</param>
internal sealed record QueueInfo(string Name);
