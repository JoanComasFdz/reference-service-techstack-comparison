using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using static PerformanceTester.Functional.Result<PerformanceTester.Orchestration.ValueObjects.WorkerCount, string>;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Value object representing the number of concurrent API workers (k6 virtual users): 1 to 1,000.
/// </summary>
public sealed record WorkerCount : NonNegativeInt
{
    /// <summary>The most virtual users a test asks k6 for.</summary>
    public const int Maximum = 1000;

    private WorkerCount(int value) : base(value) { }

    public static Result<WorkerCount, string> Parse(int value)
    {
        if (value is < 1 or > Maximum)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"API workers must be between 1 and {Maximum} (got: {value})");
            return new Failure(message);
        }

        var workers = new WorkerCount(value);
        return new Success(workers);
    }
}
