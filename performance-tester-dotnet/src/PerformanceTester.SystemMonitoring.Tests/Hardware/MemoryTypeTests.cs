using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Tests.Hardware;

public sealed class MemoryTypeTests
{
    public sealed class FromSmbios
    {
        [Theory]
        [InlineData(20, "DDR")]
        [InlineData(21, "DDR2")]
        [InlineData(24, "DDR3")]
        [InlineData(26, "DDR4")]
        [InlineData(34, "DDR5")]
        public void AKnownCode_IsNamed(long code, string expected)
        {
            var type = MemoryType.FromSmbios(code);
            var some = Assert.IsType<Option<string>.Some>(type);
            Assert.Equal(expected, some.Value);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(35)]
        public void AnUnknownCode_IsNone(long code)
        {
            var type = MemoryType.FromSmbios(code);
            Assert.IsType<Option<string>.None>(type);
        }
    }
}
