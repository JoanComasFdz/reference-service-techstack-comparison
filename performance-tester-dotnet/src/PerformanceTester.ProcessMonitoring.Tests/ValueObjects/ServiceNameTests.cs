using PerformanceTester.Functional;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Tests.ValueObjects;

public sealed class ServiceNameTests
{
    public sealed class FromCommandLine
    {
        [Theory]
        [InlineData("java", new[] { "java", "-Xmx512m", "-jar", "/opt/app/java21SpringBoot-1.0.jar" }, "java21SpringBoot-1.0")]
        [InlineData("java", new[] { "java", "/opt/app/quarkus-run.jar" }, "quarkus-run")]
        [InlineData("java", new[] { "java", "-cp", "lib/*", "com.example.ReferenceServiceApplication" }, "ReferenceServiceApplication")]
        [InlineData("dotnet", new[] { "dotnet", "--roll-forward", "Major", "bin/dotnet9ReferenceService.dll" }, "dotnet9ReferenceService")]
        [InlineData("python3", new[] { "/usr/bin/python3", "-u", "main.py" }, "main")]
        [InlineData("bun", new[] { "bun", "run", "index.ts" }, "index")]
        [InlineData("node", new[] { "node", "--inspect", "server.mjs" }, "server")]
        [InlineData("goReferenceSe", new[] { "/srv/go/goReferenceService" }, "goReferenceService")]
        public void AServiceInTheArguments_IsFound(
            string baseProcessName,
            string[] commandLine,
            string expected)
        {
            var operatingSystemName = ServiceName.Parse(baseProcessName).OrThrow();
            var name = ServiceName.FromCommandLine(operatingSystemName, commandLine);
            Assert.Equal(expected, name.Value);
        }

        [Theory]
        [InlineData("java", new[] { "java", "-version" })]
        [InlineData("dotnet", new[] { "dotnet", "--info" })]
        [InlineData("python3", new[] { "python3", "-c" })]
        [InlineData("node", new[] { "node" })]
        public void NoServiceInTheArguments_ReturnsTheBaseProcessName(
            string baseProcessName,
            string[] commandLine)
        {
            var operatingSystemName = ServiceName.Parse(baseProcessName).OrThrow();
            var name = ServiceName.FromCommandLine(operatingSystemName, commandLine);
            Assert.Equal(baseProcessName, name.Value);
        }

        [Fact]
        public void CommandLineIsUnknown_ReturnsTheBaseProcessName()
        {
            var operatingSystemName = ServiceName.Parse("rustReferenceService").OrThrow();
            var name = ServiceName.FromCommandLine(operatingSystemName, []);
            Assert.Equal("rustReferenceService", name.Value);
        }

        [Fact]
        public void AMatchingArgumentHasNoName_SkipsIt()
        {
            var operatingSystemName = ServiceName.Parse("dotnet").OrThrow();
            IReadOnlyList<string> commandLine = ["dotnet", ".dll"];
            var name = ServiceName.FromCommandLine(operatingSystemName, commandLine);
            Assert.Equal("dotnet", name.Value);
        }

        [Theory]
        [InlineData("java", new[] { "java", "-jar", "/opt/my\nservice.jar" }, "my service")]
        [InlineData("go\nservice", new[] { "/srv/go\nservice" }, "go service")]
        public void ControlCharacters_BecomeSpaces(
            string baseProcessName,
            string[] commandLine,
            string expected)
        {
            var operatingSystemName = ServiceName.Parse(baseProcessName).OrThrow();
            var name = ServiceName.FromCommandLine(operatingSystemName, commandLine);
            Assert.Equal(expected, name.Value);
        }
    }

    public sealed class Parse
    {
        [Fact]
        public void OnlyControlCharacters_Fails()
        {
            var parsed = ServiceName.Parse("\n\t");
            Assert.IsType<Result<ServiceName, string>.Failure>(parsed);
        }
    }
}
