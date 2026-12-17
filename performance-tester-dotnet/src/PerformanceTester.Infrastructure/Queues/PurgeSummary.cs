using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Queues;

/// <summary>
/// Whether purging every queue succeeded.
/// </summary>
internal static class PurgeSummary
{
    /// <summary>
    /// Success when every queue in <paramref name="purges"/> was purged (or there were none); otherwise a failure
    /// naming each queue that wasn't, with its reason.
    /// </summary>
    public static Result<Unit, string> Of(IReadOnlyList<QueuePurge> purges)
    {
        var failed = purges
            .SelectMany(purge => purge.Error.Match<IEnumerable<string>>(
                some => [$"{purge.Queue} ({some.Value})"],
                none => []))
            .ToList();
        return failed.Count == 0
            ? new Result<Unit, string>.Success(Unit.Value)
            : new Result<Unit, string>.Failure(
                $"Failed to purge {failed.Count} of {purges.Count} queues: {string.Join(", ", failed)}");
    }
}
