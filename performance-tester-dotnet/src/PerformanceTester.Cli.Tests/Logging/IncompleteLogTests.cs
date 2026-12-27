using PerformanceTester.Cli.Logging;

namespace PerformanceTester.Cli.Tests.Logging;

public sealed class IncompleteLogTests
{
    public sealed class ReadReason
    {
        [Fact]
        public void ASelfLogMessageWithAStackTrace_IsItsFirstLineWithoutTheTime()
        {
            const string failure = """
                2026-12-27T00:29:48.2053412Z Caught exception while emitting to sink Serilog.Sinks.File.FileSink: System.IO.IOException: No space left on device : '/dev/full'
                   at System.IO.RandomAccess.WriteAtOffset(SafeFileHandle handle, ReadOnlySpan`1 buffer, Int64& fileOffset)
                """;

            var reason = IncompleteLog.ReadReason(failure);
            Assert.Equal("Caught exception while emitting to sink Serilog.Sinks.File.FileSink: System.IO.IOException: No space left on device : '/dev/full'", reason);
        }

        [Fact]
        public void AnExceptionMessage_IsKeptWhole()
        {
            var reason = IncompleteLog.ReadReason("No space left on device : '/dev/full'");
            Assert.Equal("No space left on device : '/dev/full'", reason);
        }

        [Fact]
        public void AMessageWithControlCharacters_HasThemReplaced()
        {
            var reason = IncompleteLog.ReadReason("disk\tfull\r\n   at Somewhere()");
            Assert.Equal("disk full", reason);
        }
    }

    public sealed class Describe
    {
        [Fact]
        public void AFailure_IsOneWarningAfterABlankLine()
        {
            IReadOnlyList<string> expected = ["", "{Yellow:[WARN] The log file couldn't be written, so the log is incomplete: No space left on device}"];

            var lines = IncompleteLog.Describe("No space left on device");
            var shown = Shown.ReadTexts(lines);
            Assert.Equal(expected, shown);
        }
    }
}
