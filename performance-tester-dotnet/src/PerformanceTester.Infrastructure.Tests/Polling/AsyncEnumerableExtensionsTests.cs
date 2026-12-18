using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Polling;

namespace PerformanceTester.Infrastructure.Tests.Polling;

public sealed class AsyncEnumerableExtensionsTests
{
    private static async IAsyncEnumerable<T> ToAsync<T>(IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            yield return item;
            await Task.Yield();
        }
    }

    [Fact]
    public async Task Take_YieldsAtMostCountElements()
    {
        int[] numbers = [1, 2, 3, 4, 5];
        int[] expected = [1, 2, 3];

        var taken = new List<int>();
        var source = ToAsync(numbers);
        await foreach (var x in AsyncEnumerableExtensions.Take(source, 3))
        {
            taken.Add(x);
        }

        Assert.Equal(expected, taken);
    }

    [Fact]
    public async Task Take_WhenCountIsZero_YieldsNothing()
    {
        int[] numbers = [1, 2, 3];
        var taken = new List<int>();
        var source = ToAsync(numbers);
        await foreach (var x in AsyncEnumerableExtensions.Take(source, 0))
        {
            taken.Add(x);
        }

        Assert.Empty(taken);
    }

    [Fact]
    public async Task SelectAwait_ProjectsEachElementInOrder()
    {
        int[] numbers = [1, 2, 3];
        string[] expected = ["n1", "n2", "n3"];

        var projected = new List<string>();
        var source = ToAsync(numbers);
        await foreach (var s in source.SelectAwait(x => Task.FromResult($"n{x}")))
        {
            projected.Add(s);
        }

        Assert.Equal(expected, projected);
    }

    [Fact]
    public async Task FirstSuccessOrLastAsync_WhenSuccessExists_ReturnsFirstSuccessAndStops()
    {
        var pulled = 0;

        async IAsyncEnumerable<Result<int, string>> Source()
        {
            pulled++;
            yield return new Result<int, string>.Failure("f1");
            await Task.Yield();
            pulled++;
            yield return new Result<int, string>.Success(99);
            await Task.Yield();
            pulled++;
            yield return new Result<int, string>.Failure("f3");
        }

        var result = await Source().FirstSuccessOrLastAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(99, result.SuccessValue);
        Assert.Equal(2, pulled); // third element never produced (short-circuit on success)
    }

    [Fact]
    public async Task FirstSuccessOrLastAsync_WhenAllFail_ReturnsLastFailure()
    {
        Result<int, string>[] failures =
        [
            new Result<int, string>.Failure("f1"),
            new Result<int, string>.Failure("f2"),
            new Result<int, string>.Failure("f3"),
        ];
        var source = ToAsync(failures);

        var result = await source.FirstSuccessOrLastAsync();

        Assert.True(result.IsFailure);
        Assert.Equal("f3", result.FailureError);
    }

    [Fact]
    public async Task FirstSuccessOrLastAsync_WhenEmpty_Throws()
    {
        Result<int, string>[] none = [];
        var empty = ToAsync(none);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await empty.FirstSuccessOrLastAsync());
    }
}
