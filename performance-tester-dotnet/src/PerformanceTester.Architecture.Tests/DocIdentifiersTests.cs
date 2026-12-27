namespace PerformanceTester.Architecture.Tests;

public sealed class DocIdentifiersTests
{
    [Fact]
    public void TheTestersDocs_QuoteOnlyCodeNamesThatExist()
    {
        var docs = DocFiles.ReadUnderTester();
        var sources = SourceFiles.ReadCodeAndProjectsUnderSrc();

        var missing = DocIdentifiers.FindMissing(docs, sources);
        var listed = string.Join(Environment.NewLine, missing);
        Assert.True(
            missing.Count == 0,
            $"These documents quote a code name that no file under src/ has: fix the name, or drop it from the document:{Environment.NewLine}{listed}");
    }

    public sealed class FindMissing
    {
        [Fact]
        public void ANameTheCodeHas_IsNotListed()
        {
            IReadOnlyList<DocFile> docs = [new DocFile("docs/rules.md", "`EventConsumer.TrackEventsAsync(…)` and `ProcessId`.")];
            IReadOnlyList<string> sources = ["public sealed class EventConsumer { public Task TrackEventsAsync() => Task.CompletedTask; } record ProcessId;"];

            var missing = DocIdentifiers.FindMissing(docs, sources);
            Assert.Empty(missing);
        }

        [Fact]
        public void ANameNoCodeHas_IsListed()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("docs/rules.md", "`Result<System.TimeSpan, DurationParseError>`"),
                new DocFile("src/PerformanceTester.Reporting/how-it-works.html", "<code>BaseName</code>"),
            ];
            IReadOnlyList<string> sources = ["class Result<T, E>; static string ToBaseName() => string.Empty;"];
            IReadOnlyList<string> expected =
            [
                "docs/rules.md: DurationParseError",
                "src/PerformanceTester.Reporting/how-it-works.html: BaseName",
            ];

            var missing = DocIdentifiers.FindMissing(docs, sources);
            Assert.Equal(expected, missing);
        }

        [Fact]
        public void PlainWordsFileNamesAndPlaceholders_AreNotCodeNames()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("docs/rules.md", "`Teardown`, `INF`, `Queues/ManagementApi.cs`, `RunTests.cs`, `AddXxx()`, `XxxSystem`, never `TextIs(…)`."),
            ];
            IReadOnlyList<string> sources = [];

            var missing = DocIdentifiers.FindMissing(docs, sources);
            Assert.Empty(missing);
        }

        [Fact]
        public void TheCopiedBaseline_IsNotRead()
        {
            IReadOnlyList<DocFile> docs = [new DocFile("docs/coding-guidelines/coding-rules-csharp.md", "`SaveOrder`, never `SaveOrderAndLog`.")];
            IReadOnlyList<string> sources = [];

            var missing = DocIdentifiers.FindMissing(docs, sources);
            Assert.Empty(missing);
        }

        [Fact]
        public void TextOutsideQuotes_IsNotRead()
        {
            IReadOnlyList<DocFile> docs = [new DocFile("README.md", "The EventConsumer counts events; <b>MissingType</b> in prose.")];
            IReadOnlyList<string> sources = [];

            var missing = DocIdentifiers.FindMissing(docs, sources);
            Assert.Empty(missing);
        }
    }
}
