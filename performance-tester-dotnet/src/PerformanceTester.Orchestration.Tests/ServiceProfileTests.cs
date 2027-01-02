using System.Text.Json;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;

namespace PerformanceTester.Orchestration.Tests;

public sealed class ServiceProfileTests
{
    private const string MinimalProfile = """
        {
          "events": {
            "exchange": "orders",
            "publish": { "routingKey": "order.placed", "body": { "orderId": "{{id}}", "line": "{{seq}}" } },
            "replies": { "routingKey": "order.priced" }
          },
          "api": {
            "read": { "method": "GET", "path": "/orders/1", "expectedStatus": 200 },
            "write": { "method": "PUT", "path": "/orders", "body": "id={{id}}", "expectedStatus": 204 }
          }
        }
        """;

    private static readonly DateTimeOffset Now = new(2027, 1, 2, 4, 50, 35, TimeSpan.Zero);

    private static IReadOnlyList<string> ParseErrors(string json) => ServiceProfile.Parse(json).Match(
        success => throw new Xunit.Sdk.XunitException("Expected the profile to be rejected"),
        failure => failure.Error);

    public sealed class Parse
    {
        [Fact]
        public void AValidProfile_HasEveryField()
        {
            var profile = ServiceProfile.Parse(MinimalProfile).OrThrow();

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
            var profile = ServiceProfile.Parse(MinimalProfile).OrThrow();
            var values = new PayloadValues(7, "abc", Now);

            var body = profile.Published.Body.Render(values);
            Assert.Equal("""{"orderId":"abc","line":"7"}""", body);
        }

        [Fact]
        public void AStringBody_IsSentAsItIs()
        {
            var profile = ServiceProfile.Parse(MinimalProfile).OrThrow();
            var values = new PayloadValues(0, "abc", Now);

            var body = profile.Write.Body.Match(some => some.Value.Render(values), none => "none");
            Assert.Equal("id=abc", body);
        }

        [Fact]
        public void AnEndpointWithoutABodyOrAnIntegerField_HasNeither()
        {
            var profile = ServiceProfile.Parse(MinimalProfile).OrThrow();

            var hasBody = profile.Read.Body.Match(some => true, none => false);
            var hasField = profile.Read.IntegerField.Match(some => true, none => false);
            Assert.False(hasBody);
            Assert.False(hasField);
        }

        [Fact]
        public void TextThatIsNotJson_IsRejected()
        {
            var errors = ParseErrors("{ not json");

            var error = Assert.Single(errors);
            Assert.StartsWith("The profile is not valid JSON: ", error);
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
            var json = MinimalProfile
                .Replace("\"exchange\": \"orders\",", "")
                .Replace("\"expectedStatus\": 204", "\"expectedStatus\": 2040")
                .Replace("\"path\": \"/orders/1\"", "\"path\": \"orders\"")
                .Replace("\"method\": \"PUT\"", "\"method\": \"TRACE\"")
                .Replace("{{seq}}", "{{sequence}}");

            var errors = ParseErrors(json);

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
            var json = MinimalProfile.Replace("\"replies\": {", "\"reply\": {}, \"replies\": {");

            string[] expected = ["events.reply: Unknown field (known: exchange, publish, replies)"];

            var errors = ParseErrors(json);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void AFieldOfTheWrongKind_IsRejected()
        {
            var json = MinimalProfile.Replace("\"expectedStatus\": 200", "\"expectedStatus\": \"200\"");

            string[] expected = ["api.read.expectedStatus: Must be a whole number"];

            var errors = ParseErrors(json);
            Assert.Equal(expected, errors);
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
