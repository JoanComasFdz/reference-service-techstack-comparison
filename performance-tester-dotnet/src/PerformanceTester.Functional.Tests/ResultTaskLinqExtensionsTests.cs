using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class ResultTaskLinqExtensionsTests
{
    private static Task<Result<int, string>> SucceedAsync(int value)
    {
        Result<int, string> success = new Result<int, string>.Success(value);
        return Task.FromResult(success);
    }

    private static Task<Result<int, string>> FailAsync(string error)
    {
        Result<int, string> failure = new Result<int, string>.Failure(error);
        return Task.FromResult(failure);
    }

    public sealed class SelectMany
    {
        [Fact]
        public async Task QueryWhereEveryStepSucceeds_SeesEveryValue()
        {
            var query = from first in SucceedAsync(2)
                        from second in SucceedAsync(first * 10)
                        from third in SucceedAsync(second + 1)
                        select (first, second, third);

            var result = await query;
            var success = Assert.IsType<Result<(int, int, int), string>.Success>(result);
            Assert.Equal((2, 20, 21), success.Value);
        }

        [Fact]
        public async Task QueryWhereAStepFails_StopsThereWithItsError()
        {
            var calledAfterFailure = false;
            Task<Result<int, string>> Later(int value)
            {
                calledAfterFailure = true;
                return SucceedAsync(value);
            }

            var query = from first in SucceedAsync(1)
                        from second in FailAsync("second failed")
                        from third in Later(second)
                        select third;

            var result = await query;
            var failure = Assert.IsType<Result<int, string>.Failure>(result);
            Assert.Equal("second failed", failure.Error);
            Assert.False(calledAfterFailure);
        }
    }

    public sealed class Select
    {
        [Fact]
        public async Task Failure_DoesNotProject()
        {
            var result = await FailAsync("boom").Select(value => value * 2);
            var failure = Assert.IsType<Result<int, string>.Failure>(result);
            Assert.Equal("boom", failure.Error);
        }
    }
}
