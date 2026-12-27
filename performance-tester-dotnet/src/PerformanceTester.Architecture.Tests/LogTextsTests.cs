namespace PerformanceTester.Architecture.Tests;

public sealed class LogTextsTests
{
    [Fact]
    public void TheTestersSources_GiveEveryLogEventItsOwnText()
    {
        var files = SourceFiles.ReadUnderSrc();

        var shared = LogTexts.FindShared(files);
        var listed = string.Join(Environment.NewLine, shared);
        Assert.True(
            shared.Count == 0,
            $"Two log events never share a text: say what is different in each (project-rules.md, Logging):{Environment.NewLine}{listed}");
    }

    public sealed class FindShared
    {
        [Fact]
        public void TwoEventsWithTheSameText_AreFoundWithBothFiles()
        {
            const string publisher = """[LoggerMessage(Level = LogLevel.Warning, Message = "Connection was already closed")]""";
            const string consumer = """
                [LoggerMessage(
                    Level = LogLevel.Warning,
                    Message = "Connection was already closed")]
                """;
            IReadOnlyList<(string Path, string Text)> files =
            [
                ("PerformanceTester.EventPublishing/A.cs", publisher),
                ("PerformanceTester.EventConsuming/B.cs", consumer),
            ];
            IReadOnlyList<string> expected =
                ["\"Connection was already closed\": PerformanceTester.EventPublishing/A.cs, PerformanceTester.EventConsuming/B.cs"];

            var shared = LogTexts.FindShared(files);
            Assert.Equal(expected, shared);
        }

        [Fact]
        public void TwoEventsWithDifferentTexts_AreNotFound()
        {
            const string publisher = """[LoggerMessage(Level = LogLevel.Warning, Message = "Publisher connection was already closed")]""";
            const string consumer = """[LoggerMessage(Level = LogLevel.Warning, Message = "Consumer connection was already closed")]""";
            IReadOnlyList<(string Path, string Text)> files =
            [
                ("PerformanceTester.EventPublishing/A.cs", publisher),
                ("PerformanceTester.EventConsuming/B.cs", consumer),
            ];

            var shared = LogTexts.FindShared(files);
            Assert.Empty(shared);
        }

        [Fact]
        public void ATextInATestProject_IsNotCounted()
        {
            const string text = """[LoggerMessage(Level = LogLevel.Information, Message = "Done")]""";
            IReadOnlyList<(string Path, string Text)> files =
            [
                ("PerformanceTester.Setup/A.cs", text),
                ("PerformanceTester.Setup.Tests/B.cs", text),
            ];

            var shared = LogTexts.FindShared(files);
            Assert.Empty(shared);
        }
    }
}
