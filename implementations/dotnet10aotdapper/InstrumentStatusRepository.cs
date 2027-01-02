using Dapper;
using Npgsql;

[module: DapperAot]

namespace Dotnet10DapperReferenceServiceAoT;

// Dapper with Dapper.AOT: its source generator replaces Dapper's reflection-based
// mapping with code generated at compile time, so the same Dapper calls work under Native AOT.
public class InstrumentStatusRepository : IInstrumentStatusRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public InstrumentStatusRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<InstrumentStatus?> GetLatestAsync()
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        return await connection.QueryFirstOrDefaultAsync<InstrumentStatus>("""
            SELECT id, device_id AS DeviceId, previous_status AS PreviousStatus, current_status AS CurrentStatus, timestamp
            FROM dotnet10aotdapper_instrument_status
            ORDER BY timestamp DESC
            LIMIT 1
            """);
    }

    public async Task<int> AddAsync(InstrumentStatus status)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        return await connection.ExecuteScalarAsync<int>("""
            INSERT INTO dotnet10aotdapper_instrument_status (device_id, previous_status, current_status, timestamp)
            VALUES (@DeviceId, @PreviousStatus, @CurrentStatus, @Timestamp)
            RETURNING id
            """, status);
    }
}
