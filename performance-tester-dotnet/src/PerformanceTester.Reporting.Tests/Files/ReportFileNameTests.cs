using PerformanceTester.Reporting.Files;

namespace PerformanceTester.Reporting.Tests.Files;

public sealed class ReportFileNameTests
{
    public sealed class Sanitize
    {
        [Theory]
        [InlineData("java21SpringBootGraalReferenceService", "java21springbootgraalreferenceservice")]
        [InlineData("dotnet9AotReferenceService.exe", "dotnet9aotreferenceservice")]
        [InlineData("python ReferenceService", "python-referenceservice")]
        [InlineData("go-reference-service.dll", "go-reference-service")]
        [InlineData("rust__service--test.jar", "rust-service-test")]
        [InlineData("  ", "")]
        public void AnyName_IsSafeForAFile(string processName, string expected)
        {
            var sanitized = ReportFileName.Sanitize(processName);
            Assert.Equal(expected, sanitized);
        }
    }
}
