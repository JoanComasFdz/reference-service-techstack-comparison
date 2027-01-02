using System.Text.Json.Serialization;

namespace Dotnet11DapperReferenceServiceAoT;

/// <summary>
/// The answer to POST /instrument-status: the id of the stored row.
/// </summary>
public sealed record CreatedInstrumentStatus([property: JsonPropertyName("id")] int Id);
