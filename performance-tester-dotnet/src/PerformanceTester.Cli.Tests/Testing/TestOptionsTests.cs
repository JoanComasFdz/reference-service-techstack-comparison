using PerformanceTester.Cli.Configuration;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Tests.Testing;

public sealed class TestOptionsTests
{
    private static readonly string ProfileFolder = Path.GetTempPath();

    private static readonly Result<AppConfiguration, IReadOnlyList<string>> Configuration = new Result<AppConfiguration, IReadOnlyList<string>>.Success(Settings.App);

    public sealed class Parse
    {
        [Fact]
        public void EveryOptionIsAtItsDefault_DescribesTheDefaultRun()
        {
            var request = TestOptions.Parse(Configuration, Settings.Defaults).OrThrow();
            Assert.Equal(10000, request.Test.EventCount.Value);
            Assert.Equal(TimeSpan.FromSeconds(30), request.Test.Api.Duration);
            Assert.Equal(8080, request.Test.ServicePort.Value);
            Assert.Equal("./test-results", request.Test.ResultsFolder.Value);
            Assert.Equal(TimeSpan.FromMinutes(2), request.Test.InactivityTimeout.Value);
            Assert.Equal(Settings.App, request.Configuration);
        }

        [Fact]
        public void NoContainerOptionIsTyped_MonitorsTheConfiguredContainers()
        {
            var request = TestOptions.Parse(Configuration, Settings.Defaults).OrThrow();
            Assert.Equal(Settings.App.Containers, request.Test.Containers);
        }

        [Fact]
        public void AContainerOptionIsTyped_MonitorsThatContainer()
        {
            var container = new Functional.Option<string>.Some("other-postgres");
            var typed = Settings.Defaults with { PostgresContainer = container };

            var request = TestOptions.Parse(Configuration, typed).OrThrow();
            Assert.Equal("other-postgres", request.Test.Containers.Postgres);
        }

        [Fact]
        public void AnOptionIsInvalid_FailsWithItsReason()
        {
            var typed = Settings.Defaults with { Port = 70000 };
            IReadOnlyList<string> expected = ["Port must be between 1 and 65535 (got: 70000)"];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void NoProfileIsNamed_RunsWithTheReferenceProfile()
        {
            var request = TestOptions.Parse(Configuration, Settings.Defaults).OrThrow();
            Assert.Equal(ServiceProfile.Reference, request.Test.Profile);
        }

        [Fact]
        public void AProfileIsNamed_RunsWithIt()
        {
            var text = """
                events:
                  exchange: orders
                  publish:
                    routingKey: order.placed
                    body:
                      id: "{{id}}"
                  replies:
                    routingKey: order.priced
                api:
                  read:
                    method: GET
                    path: /orders
                    expectedStatus: 200
                  write:
                    method: POST
                    path: /orders
                    expectedStatus: 201
                """;
            var file = new ProfileFile(text, ProfileFolder);
            var read = new Result<ProfileFile, string>.Success(file);
            var profile = new Functional.Option<Result<ProfileFile, string>>.Some(read);
            var typed = Settings.Defaults with { Profile = profile };

            var request = TestOptions.Parse(Configuration, typed).OrThrow();
            Assert.Equal("orders", request.Test.Profile.Exchange.Value);
            Assert.Equal("/orders", request.Test.Profile.Read.Path.Value);
        }

        [Fact]
        public void TheProfileIsInvalidAndAnotherOptionIsInvalid_FailsWithBothPrefixed()
        {
            var file = new ProfileFile("[]", ProfileFolder);
            var read = new Result<ProfileFile, string>.Success(file);
            var profile = new Functional.Option<Result<ProfileFile, string>>.Some(read);
            var typed = Settings.Defaults with { Profile = profile, Port = 0 };
            IReadOnlyList<string> expected =
            [
                "Port must be between 1 and 65535 (got: 0)",
                "Profile error: The profile: Must be an object",
            ];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void AMistakeThatSpansLines_IsShownOnOne()
        {
            var file = new ProfileFile("events:\n  exchange: orders\n\tbad: tab", ProfileFolder);
            var read = new Result<ProfileFile, string>.Success(file);
            var profile = new Functional.Option<Result<ProfileFile, string>>.Some(read);
            var typed = Settings.Defaults with { Profile = profile };

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            var error = Assert.Single(errors);
            Assert.StartsWith("Profile error: The profile is not valid YAML: ", error);
            Assert.DoesNotContain('\n', error);
        }

        [Fact]
        public void TheProfileCantBeRead_FailsWithWhy()
        {
            var read = new Result<ProfileFile, string>.Failure("Could not read the profile missing.json: not found");
            var profile = new Functional.Option<Result<ProfileFile, string>>.Some(read);
            var typed = Settings.Defaults with { Profile = profile };
            IReadOnlyList<string> expected = ["Profile error: Could not read the profile missing.json: not found"];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void NoDatabaseIsTyped_FailsSayingItIsRequired()
        {
            var notTyped = new Functional.Option<string>.None();
            var typed = Settings.Defaults with { Database = notTyped };
            IReadOnlyList<string> expected = ["--database is required: the PostgreSQL database of the service under test (for example go_db)"];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void NoDatabaseIsTypedAndAnotherOptionIsInvalid_FailsWithBoth()
        {
            var notTyped = new Functional.Option<string>.None();
            var typed = Settings.Defaults with { Database = notTyped, Port = 0 };
            IReadOnlyList<string> expected =
            [
                "Port must be between 1 and 65535 (got: 0)",
                "--database is required: the PostgreSQL database of the service under test (for example go_db)",
            ];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void SeveralOptionsAreInvalid_FailsWithEveryOne()
        {
            var typed = Settings.Defaults with
            {
                Events = -1,
                Port = 0,
                ApiDuration = "banana",
                ApiWorkers = 0,
                MaxApiFailures = -1,
                WarmupEvents = -1,
                WarmupApiCalls = -1,
                WarmupInactivityTimeout = "soon",
                RabbitMqContainer = new Functional.Option<string>.Some(" "),
            };
            IReadOnlyList<string> expected =
            [
                "Event count cannot be negative (got: -1)",
                "Port must be between 1 and 65535 (got: 0)",
                "Invalid API duration format: 'banana'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)",
                "Virtual users must be between 1 and 1000 (got: 0)",
                "Consecutive failure limit cannot be negative (got: -1)",
                "Warmup event count must be between 0 and 100000 (got: -1)",
                "Warmup API call count must be between 0 and 200000 (got: -1)",
                "Invalid inactivity timeout format: 'soon'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)",
                "RabbitMQ container name cannot be empty",
            ];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void TheConfigurationAndAnOptionAreInvalid_FailsWithTheConfigurationFirst()
        {
            IReadOnlyList<string> reasons = ["Host cannot be empty", "Port must be a number (got: 'abc')"];
            Result<AppConfiguration, IReadOnlyList<string>> invalid = new Result<AppConfiguration, IReadOnlyList<string>>.Failure(reasons);
            var typed = Settings.Defaults with { Events = -1 };
            IReadOnlyList<string> expected =
            [
                "Configuration error: Host cannot be empty",
                "Configuration error: Port must be a number (got: 'abc')",
                "Event count cannot be negative (got: -1)",
            ];

            var request = TestOptions.Parse(invalid, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void TheApiDurationIsZero_FailsBeforeAnythingRuns()
        {
            var typed = Settings.Defaults with { ApiDuration = "0s" };
            IReadOnlyList<string> expected = ["Invalid API duration: '0s' is too short"];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void TheApiDurationIsTooLong_FailsInsteadOfOverflowing()
        {
            var typed = Settings.Defaults with { ApiDuration = "999999999h" };
            IReadOnlyList<string> expected = ["Invalid API duration: '999999999h' is too long"];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Theory]
        [InlineData(0, 200, 10, "Virtual users must be between 1 and 1000 (got: 0)")]
        [InlineData(1001, 200, 10, "Virtual users must be between 1 and 1000 (got: 1001)")]
        [InlineData(1, 100001, 10, "Warmup event count must be between 0 and 100000 (got: 100001)")]
        [InlineData(1, -1, 10, "Warmup event count must be between 0 and 100000 (got: -1)")]
        [InlineData(1, 200, 200001, "Warmup API call count must be between 0 and 200000 (got: 200001)")]
        public void ACountIsOutsideTheRangeTheHelpStates_FailsWithTheRange(
            int apiWorkers,
            int warmupEvents,
            int warmupApiCalls,
            string reason)
        {
            var typed = Settings.Defaults with { ApiWorkers = apiWorkers, WarmupEvents = warmupEvents, WarmupApiCalls = warmupApiCalls };
            IReadOnlyList<string> expected = [reason];

            var request = TestOptions.Parse(Configuration, typed);
            var errors = Results.ReadError(request);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void TheCountsAreAtTheUpperEndOfTheirRange_AcceptsThem()
        {
            var typed = Settings.Defaults with { ApiWorkers = 1000, WarmupEvents = 100000, WarmupApiCalls = 200000 };

            var request = TestOptions.Parse(Configuration, typed).OrThrow();
            Assert.Equal(1000, request.Test.Api.Workers);
            Assert.Equal(100000, request.Test.WarmupEventCount.Value);
            Assert.Equal(200000, request.Test.WarmupApiCallCount.Value);
        }

        [Theory]
        [InlineData(false, WarmupMode.UntilSteady)]
        [InlineData(true, WarmupMode.Fixed)]
        public void WarmupModeTyped_StopsOnceSteadyUnlessFixed(bool warmupFixed, WarmupMode expected)
        {
            var typed = Settings.Defaults with { WarmupFixed = warmupFixed };

            var request = TestOptions.Parse(Configuration, typed).OrThrow();
            Assert.Equal(expected, request.Test.WarmupMode);
        }
    }
}
