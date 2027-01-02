using System.Text.Json;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;

namespace PerformanceTester.Orchestration.Tests;

public sealed class ServiceProfileTests
{
    private const string MinimalProfile = """
        events:
          exchange: orders
          publish:
            routingKey: order.placed
            body:
              orderId: "{{id}}"
              line: "{{seq}}"
          replies:
            routingKey: order.priced
        api:
          read:
            method: GET
            path: /orders/1
            expectedStatus: 200
          write:
            method: PUT
            path: /orders
            body: id={{id}}
            expectedStatus: 204
        """;

    private const string JsonProfile = """
        {
          "events": {
            "exchange": "orders",
            "publish": { "routingKey": "order.placed", "body": { "orderId": "{{id}}" } },
            "replies": { "routingKey": "order.priced" }
          },
          "api": {
            "read": { "method": "GET", "path": "/orders/1", "expectedStatus": 200 },
            "write": { "method": "PUT", "path": "/orders", "expectedStatus": 204 }
          }
        }
        """;

    private static readonly string ProfileFolder = Path.GetTempPath();

    private static readonly DateTimeOffset Now = new(2027, 1, 2, 4, 50, 35, TimeSpan.Zero);

    private static IReadOnlyList<string> ParseErrors(string yaml) => ServiceProfile.Parse(yaml, ProfileFolder).Match(
        success => throw new Xunit.Sdk.XunitException("Expected the profile to be rejected"),
        failure => failure.Error);

    public sealed class Parse
    {
        [Fact]
        public void AValidProfile_HasEveryField()
        {
            var profile = ServiceProfile.Parse(MinimalProfile, ProfileFolder).OrThrow();

            Assert.Equal("orders", profile.Exchange.Value);
            Assert.Equal("order.placed", profile.Published.RoutingKey.Value);
            Assert.Equal("order.priced", profile.Replies.Value);
            Assert.Equal(HttpMethod.Get, profile.Read.Method);
            Assert.Equal("/orders/1", profile.Read.Path.Value);
            Assert.Equal(200, profile.Read.Status.Value);
            Assert.Equal(HttpMethod.Put, profile.Write.Method);
            Assert.Equal(204, profile.Write.Status.Value);
        }

        [Fact]
        public void AnObjectBody_IsSentCompactedWithItsPlaceholdersFilledIn()
        {
            var profile = ServiceProfile.Parse(MinimalProfile, ProfileFolder).OrThrow();
            var values = new PayloadValues(7, "abc", Now);

            var body = profile.Published.Body.Render(values);
            Assert.Equal("""{"orderId":"abc","line":"7"}""", body);
        }

        [Fact]
        public void AStringBody_IsSentAsItIs()
        {
            var profile = ServiceProfile.Parse(MinimalProfile, ProfileFolder).OrThrow();
            var values = new PayloadValues(0, "abc", Now);

            var body = profile.Write.Body.Match(some => some.Value.Render(values), none => "none");
            Assert.Equal("id=abc", body);
        }

        [Fact]
        public void AnEndpointWithoutABodyOrAnIntegerField_HasNeither()
        {
            var profile = ServiceProfile.Parse(MinimalProfile, ProfileFolder).OrThrow();

            var hasBody = profile.Read.Body.Match(some => true, none => false);
            var hasField = profile.Read.IntegerField.Match(some => true, none => false);
            Assert.False(hasBody);
            Assert.False(hasField);
        }

        [Fact]
        public void AJsonProfile_IsReadAsYaml()
        {
            var profile = ServiceProfile.Parse(JsonProfile, ProfileFolder).OrThrow();
            var values = new PayloadValues(7, "abc", Now);

            var body = profile.Published.Body.Render(values);
            Assert.Equal("""{"orderId":"abc"}""", body);
        }

        [Fact]
        public void ABlockScalarBody_IsSentAsItIs()
        {
            var yaml = MinimalProfile.Replace("    body: id={{id}}", "    body: |\n      id={{id}}\n      seq={{seq}}");
            var profile = ServiceProfile.Parse(yaml, ProfileFolder).OrThrow();
            var values = new PayloadValues(3, "abc", Now);

            var body = profile.Write.Body.Match(some => some.Value.Render(values), none => "none");
            Assert.Equal("id=abc\nseq=3\n", body);
        }

        [Fact]
        public void ABodyReusedThroughAnAnchor_IsSentTheSameForBoth()
        {
            var yaml = MinimalProfile
                .Replace("    body:\n      orderId", "    body: &order\n      orderId")
                .Replace("    body: id={{id}}", "    body: *order");
            var profile = ServiceProfile.Parse(yaml, ProfileFolder).OrThrow();
            var values = new PayloadValues(7, "abc", Now);

            var published = profile.Published.Body.Render(values);
            var written = profile.Write.Body.Match(some => some.Value.Render(values), none => "none");
            Assert.Equal(published, written);
        }

        [Fact]
        public void PlainScalars_TakeTheirTypeAndQuotedOnesAreStrings()
        {
            var yaml = MinimalProfile
                .Replace("line: \"{{seq}}\"", "count: 3\n      ratio: 0.5\n      done: true\n      none: ~\n      code: \"3\"");
            var profile = ServiceProfile.Parse(yaml, ProfileFolder).OrThrow();
            var values = new PayloadValues(0, "abc", Now);

            var body = profile.Published.Body.Render(values);
            Assert.Equal("""{"orderId":"abc","count":3,"ratio":0.5,"done":true,"none":null,"code":"3"}""", body);
        }

        [Fact]
        public void TextThatIsNotYaml_IsRejected()
        {
            var errors = ParseErrors("events: [unclosed");

            var error = Assert.Single(errors);
            Assert.StartsWith("The profile is not valid YAML: ", error);
        }

        [Fact]
        public void AFieldGivenTwice_IsRejected()
        {
            var yaml = MinimalProfile.Replace("  exchange: orders\n", "  exchange: orders\n  exchange: payments\n");

            var errors = ParseErrors(yaml);

            var error = Assert.Single(errors);
            Assert.StartsWith("The profile is not valid YAML: ", error);
        }

        [Fact]
        public void SeveralYamlDocuments_AreRejected()
        {
            string[] expected = ["The profile must be one YAML document (found: 2)"];

            var errors = ParseErrors("a: 1\n---\nb: 2\n");
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void AKeyThatIsNotAName_IsRejectedWithWhereItIs()
        {
            var yaml = MinimalProfile.Replace("    routingKey: order.priced", "    routingKey: order.priced\n    [a, b]: c");
            string[] expected = ["events.replies: A key must be a name"];

            var errors = ParseErrors(yaml);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void ARootThatIsNotAnObject_IsRejected()
        {
            string[] expected = ["The profile: Must be an object"];

            var errors = ParseErrors("[]");
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void SeveralMistakes_AreAllListedWithWhereTheyAre()
        {
            var yaml = MinimalProfile
                .Replace("  exchange: orders\n", "")
                .Replace("expectedStatus: 204", "expectedStatus: 2040")
                .Replace("path: /orders/1", "path: orders")
                .Replace("method: PUT", "method: TRACE")
                .Replace("{{seq}}", "{{sequence}}");

            var errors = ParseErrors(yaml);

            Assert.Equal(5, errors.Count);
            Assert.Contains("events.exchange: Missing", errors);
            Assert.Contains("api.read.path: API path must start with / and have no spaces (got: 'orders')", errors);
            Assert.Contains("api.write.method: Method must be one of GET, POST, PUT, PATCH, DELETE (got: 'TRACE')", errors);
            Assert.Contains("api.write.expectedStatus: Expected status must be between 100 and 599 (got: 2040)", errors);
            Assert.Contains(errors, error => error.StartsWith("events.publish.body: ", StringComparison.Ordinal) && error.Contains("sequence", StringComparison.Ordinal));
        }

        [Fact]
        public void AnUnknownField_IsRejectedWithTheKnownOnes()
        {
            var yaml = MinimalProfile.Replace("  replies:\n", "  reply: {}\n  replies:\n");

            string[] expected = ["events.reply: Unknown field (known: exchange, publish, replies)"];

            var errors = ParseErrors(yaml);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void AFieldOfTheWrongKind_IsRejected()
        {
            var yaml = MinimalProfile.Replace("expectedStatus: 200", "expectedStatus: \"200\"");

            string[] expected = ["api.read.expectedStatus: Must be a whole number"];

            var errors = ParseErrors(yaml);
            Assert.Equal(expected, errors);
        }

        private const string ServiceSection = """
            service:
              build:
                - command: go
                  arguments: [build, -o, orders, .]
                  folder: src
              start:
                command: ./orders
              environment:
                DB_HOST: "{{postgres.host}}"
                SERVER_PORT: "{{port}}"
              readyLine: listening
              seed: seed/orders.sql
            """;

        private static string WithService(string section) => MinimalProfile + "\n" + section;

        private static ServiceSetup ParseSetup(string yaml)
        {
            var profile = ServiceProfile.Parse(yaml, ProfileFolder).OrThrow();
            return profile.Service.Match(
                some => some.Value,
                none => throw new Xunit.Sdk.XunitException("Expected the profile to have a service"));
        }

        [Fact]
        public void AProfileWithoutAService_HasNone()
        {
            var profile = ServiceProfile.Parse(MinimalProfile, ProfileFolder).OrThrow();

            var hasService = profile.Service.Match(some => true, none => false);
            Assert.False(hasService);
        }

        [Fact]
        public void AService_HasItsFoldersAndFilesRelativeToTheProfile()
        {
            var yaml = WithService(ServiceSection);
            string[] expectedArguments = ["build", "-o", "orders", "."];
            var expectedBuildFolder = Path.Combine(ProfileFolder, "src");
            var expectedStartFolder = Path.GetFullPath(ProfileFolder);
            var expectedSeed = Path.Combine(ProfileFolder, "seed", "orders.sql");

            var setup = ParseSetup(yaml);

            var build = Assert.Single(setup.Build);
            Assert.Equal("go", build.Command.Value);
            Assert.Equal(expectedArguments, build.Arguments);
            Assert.Equal(expectedBuildFolder, build.Folder.Value);
            Assert.Equal("./orders", setup.Start.Command.Value);
            Assert.Equal(expectedStartFolder, setup.Start.Folder.Value);
            var seed = setup.Seed.Match(some => some.Value.Value, none => "none");
            Assert.Equal(expectedSeed, seed);
        }

        [Fact]
        public void AService_HasItsEnvironmentReadyLineAndTheDefaultStartTimeout()
        {
            var yaml = WithService(ServiceSection);
            string[] expectedNames = ["DB_HOST", "SERVER_PORT"];
            string[] expectedTemplates = ["{{postgres.host}}", "{{port}}"];

            var setup = ParseSetup(yaml);

            var names = setup.Environment.Select(setting => setting.Name.Value);
            Assert.Equal(expectedNames, names);
            var templates = setup.Environment.Select(setting => setting.Value.Template);
            Assert.Equal(expectedTemplates, templates);
            var readyLine = setup.ReadyLine.Match(some => some.Value.Value, none => "none");
            Assert.Equal("listening", readyLine);
            Assert.Equal(TimeSpan.FromSeconds(60), setup.StartTimeout.Value);
        }

        [Fact]
        public void AServiceWithOnlyAStartCommand_HasNoBuildEnvironmentReadyLineOrSeed()
        {
            var yaml = WithService("service:\n  start:\n    command: orders\n");

            var setup = ParseSetup(yaml);

            Assert.Empty(setup.Build);
            Assert.Empty(setup.Start.Arguments);
            Assert.Empty(setup.Environment);
            var hasReadyLine = setup.ReadyLine.Match(some => true, none => false);
            var hasSeed = setup.Seed.Match(some => true, none => false);
            Assert.False(hasReadyLine);
            Assert.False(hasSeed);
        }

        [Fact]
        public void SeveralMistakesInAService_AreAllListedWithWhereTheyAre()
        {
            var yaml = WithService("""
                service:
                  build:
                    - command: ""
                    - make
                  environment:
                    1DB: x
                    DB_HOST: "{{postgres.hots}}"
                    PORT: 8094
                  startTimeout: 0s
                  ports: 8094
                """);

            var errors = ParseErrors(yaml);

            Assert.Equal(8, errors.Count);
            Assert.Contains(errors, error => error.StartsWith("service.ports: Unknown field (known: build, start, ", StringComparison.Ordinal));
            Assert.Contains("service.start: Missing", errors);
            Assert.Contains(errors, error => error.StartsWith("service.build[0].command: ", StringComparison.Ordinal));
            Assert.Contains("service.build[1]: Must be an object", errors);
            Assert.Contains(errors, error => error.StartsWith("service.environment.1DB: ", StringComparison.Ordinal));
            Assert.Contains(errors, error => error.StartsWith("service.environment.DB_HOST: Unknown placeholder {{postgres.hots}}", StringComparison.Ordinal));
            Assert.Contains("service.environment.PORT: Must be a string", errors);
            Assert.Contains(errors, error => error.StartsWith("service.startTimeout: ", StringComparison.Ordinal));
        }

        [Fact]
        public void EveryImplementationsProfile_IsValid()
        {
            var profiles = ImplementationProfiles.Find();

            var invalid = profiles.SelectMany(FindMistakes).ToList();
            Assert.NotEmpty(profiles);
            Assert.Empty(invalid);
        }

        private static IEnumerable<string> FindMistakes(string path)
        {
            var yaml = File.ReadAllText(path);
            var folder = Path.GetDirectoryName(path) ?? path;
            var parsed = ServiceProfile.Parse(yaml, folder);
            var errors = parsed.Match(success => [], failure => failure.Error);
            return errors.Select(error => $"{path}: {error}");
        }
    }

    public sealed class Reference
    {
        [Fact]
        public void TheReferenceProfile_SendsAndWaitsForTheReferenceServicesEvents()
        {
            var profile = ServiceProfile.Reference;

            Assert.Equal("referenceservice.comparison", profile.Exchange.Value);
            Assert.Equal("instrument.status.changed", profile.Published.RoutingKey.Value);
            Assert.Equal("instrumentstatus.kpi.updated", profile.Replies.Value);
        }

        [Fact]
        public void TheReferenceProfile_CallsTheReferenceServicesApis()
        {
            var profile = ServiceProfile.Reference;

            Assert.Equal(HttpMethod.Get, profile.Read.Method);
            Assert.Equal("/kpi", profile.Read.Path.Value);
            Assert.Equal(200, profile.Read.Status.Value);
            Assert.Equal(HttpMethod.Post, profile.Write.Method);
            Assert.Equal("/instrument-status", profile.Write.Path.Value);
            Assert.Equal(201, profile.Write.Status.Value);
            var integerField = profile.Write.IntegerField.Match(some => some.Value.Value, none => "none");
            Assert.Equal("id", integerField);
        }

        [Fact]
        public void TheReferenceEvent_IsAStatusChangeCloudEvent()
        {
            var values = new PayloadValues(1, "abc", Now);

            var body = ServiceProfile.Reference.Published.Body.Render(values);

            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            var data = root.GetProperty("data");
            Assert.Equal("1.0", root.GetProperty("specversion").GetString());
            Assert.Equal("abc", root.GetProperty("id").GetString());
            Assert.Equal("instrument.status.changed", root.GetProperty("type").GetString());
            Assert.Equal("2027-01-02T04:50:35.0000000+00:00", root.GetProperty("time").GetString());
            Assert.Equal("DEVICE-002", data.GetProperty("deviceId").GetString());
            Assert.Equal("RUNNING", data.GetProperty("previousStatus").GetString());
            Assert.Equal("IDLE", data.GetProperty("currentStatus").GetString());
        }

        [Fact]
        public void TheReferenceEvents_AlwaysChangeTheStatus()
        {
            var sequences = Enumerable.Range(0, 12);

            var changes = sequences.Select(RenderStatusChange).ToList();

            Assert.All(changes, change => Assert.NotEqual(change.Previous, change.Current));
        }

        private static (string Previous, string Current) RenderStatusChange(int sequence)
        {
            var values = new PayloadValues(sequence, "abc", Now);
            var body = ServiceProfile.Reference.Published.Body.Render(values);
            using var json = JsonDocument.Parse(body);
            var data = json.RootElement.GetProperty("data");
            var previous = data.GetProperty("previousStatus").GetString()!;
            var current = data.GetProperty("currentStatus").GetString()!;
            return (previous, current);
        }
    }
}
