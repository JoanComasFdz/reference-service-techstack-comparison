using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class ValidationTests
{
    private static readonly Result<int, string> One = new Result<int, string>.Success(1);

    private static readonly Result<int, string> Two = new Result<int, string>.Success(2);

    private static readonly Result<int, string> Three = new Result<int, string>.Success(3);

    private static readonly Result<int, string> FirstFailure = new Result<int, string>.Failure("first");

    private static readonly Result<int, string> SecondFailure = new Result<int, string>.Failure("second");

    public sealed class Combine
    {
        [Fact]
        public void EveryResultSucceeds_BuildsFromTheirValues()
        {
            var combined = Validation.Combine(One, Two, Three, (a, b, c) => (a * 100) + (b * 10) + c);

            Assert.Equal(123, combined.SuccessValue);
        }

        [Fact]
        public void SeveralResultsFail_ListsEveryFailureInOrder()
        {
            IReadOnlyList<string> expected = ["first", "second"];

            var combined = Validation.Combine(FirstFailure, Two, SecondFailure, (a, b, c) => a + b + c);

            Assert.Equal(expected, combined.FailureError);
        }

        [Fact]
        public void AResultFails_DoesNotBuild()
        {
            var built = false;
            int Build(int a, int b)
            {
                built = true;
                return a + b;
            }

            var combined = Validation.Combine(One, FirstFailure, Build);

            Assert.True(combined.IsFailure);
            Assert.False(built);
        }
    }

    public sealed class All
    {
        [Fact]
        public void EveryResultSucceeds_ListsTheirValuesInOrder()
        {
            IReadOnlyList<Result<int, string>> results = [One, Two, Three];
            IReadOnlyList<int> expected = [1, 2, 3];

            var all = Validation.All(results);

            Assert.Equal(expected, all.SuccessValue);
        }

        [Fact]
        public void SeveralResultsFail_ListsEveryFailureInOrder()
        {
            IReadOnlyList<Result<int, string>> results = [FirstFailure, Two, SecondFailure];
            IReadOnlyList<string> expected = ["first", "second"];

            var all = Validation.All(results);

            Assert.Equal(expected, all.FailureError);
        }

        [Fact]
        public void NoResults_SucceedsWithNoValues()
        {
            IReadOnlyList<Result<int, string>> results = [];

            var all = Validation.All(results);

            Assert.Empty(all.SuccessValue);
        }
    }

    public sealed class Flatten
    {
        [Fact]
        public void SeveralGroups_JoinsTheirFailuresInOrder()
        {
            IReadOnlyList<string> first = ["a", "b"];
            IReadOnlyList<string> second = ["c"];
            IReadOnlyList<IReadOnlyList<string>> groups = [first, second];
            IReadOnlyList<string> expected = ["a", "b", "c"];

            var flattened = Validation.Flatten(groups);

            Assert.Equal(expected, flattened);
        }
    }
}
