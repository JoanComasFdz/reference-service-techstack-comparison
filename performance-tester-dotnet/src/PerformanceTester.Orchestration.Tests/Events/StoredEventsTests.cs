using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Events;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Tests.Events;

public sealed class StoredEventsTests
{
    // Test values: both are non-negative, so they parse.
    private static readonly EventCount Hundred = EventCount.Parse(100).OrThrow();

    public sealed class IsComplete
    {
        [Fact]
        public void ThereIsOneRowPerEvent_IsTrue()
        {
            var stored = RowCount.Parse(100).OrThrow();

            var complete = StoredEvents.IsComplete(stored, Hundred);
            Assert.True(complete);
        }

        [Theory]
        [InlineData(99)]
        [InlineData(101)]
        public void RowsAreMissingOrDuplicated_IsFalse(int rows)
        {
            var stored = RowCount.Parse(rows).OrThrow();

            var complete = StoredEvents.IsComplete(stored, Hundred);
            Assert.False(complete);
        }
    }
}
