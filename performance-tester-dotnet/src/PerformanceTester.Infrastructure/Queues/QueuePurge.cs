using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Queues;

/// <summary>
/// How purging one queue went.
/// </summary>
/// <param name="Queue">The queue's name.</param>
/// <param name="Error">Why it couldn't be purged, or <c>None</c> when it was.</param>
internal sealed record QueuePurge(string Queue, Option<string> Error);
