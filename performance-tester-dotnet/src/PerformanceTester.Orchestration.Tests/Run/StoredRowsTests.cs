using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Tests.Run;

public sealed class StoredRowsTests
{
    public sealed class Subtract
    {
        [Theory]
        [InlineData(1200, 0, 1200)]
        [InlineData(1200, 200, 1000)]
        [InlineData(150, 200, 0)]
        public void CountedRows_LeaveOutTheSeededOnes(int counted, int seeded, int expected)
        {
            var countedRows = RowCount.Parse(counted).OrThrow();
            var seededRows = RowCount.Parse(seeded).OrThrow();

            var stored = StoredRows.Subtract(countedRows, seededRows);
            Assert.Equal(expected, stored.Value);
        }
    }
}
