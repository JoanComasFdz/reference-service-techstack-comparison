using System.Text.Json.Serialization;
using Dotnet.Events;

namespace Dotnet11DapperReferenceServiceAoT;

[JsonSerializable(typeof(List<InstrumentStatus>))]
[JsonSerializable(typeof(InstrumentStatus))]
[JsonSerializable(typeof(CreatedInstrumentStatus))]
[JsonSerializable(typeof(CloudEvent))]
[JsonSerializable(typeof(InstrumentStatusChangedEvent))]
[JsonSerializable(typeof(InstrumentStatusKpiUpdatedEvent))]
[JsonSerializable(typeof(Dictionary<string, object>))]
internal partial class AppJsonSerializerContext : JsonSerializerContext
{
}
