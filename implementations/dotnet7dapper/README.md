# .NET 7 Dapper reference service

The [`dotnet7`](../dotnet7) service with Dapper 2.1.100 over Npgsql 7.0.7 instead of Entity Framework Core: ASP.NET Core 7 minimal API (`net7.0`) and RabbitMQ.Client 7.2.2. The event types come from [`dotnet.events`](../dotnet.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `dotnet7`, and only there, so the two compare EF Core with Dapper:

- `InstrumentStatusRepository.cs` reads and writes with Dapper's `QueryFirstOrDefaultAsync` and `ExecuteScalarAsync` (an `INSERT … RETURNING id`) on a connection from one pooled `NpgsqlDataSource`, instead of an EF Core `DbContext`.
- On startup it creates the table `dotnet7dapper_instrument_status` (with an index on `timestamp`) with `CREATE TABLE IF NOT EXISTS`, the same table EF Core's `EnsureCreated` creates for `dotnet7`.
- Its own port, database, table and queue, so it can run next to `dotnet7`.

.NET 7 has no Native AOT variant, as `dotnet7` has none.

## Deviations

None.

## Configuration

Defaults are in `appsettings.json`; environment variables override them (`__` separates the levels, e.g. `Postgres__Host` for `Postgres:Host`). `.env.example` lists them.

| Variable | Default |
|---|---|
| `Postgres__Host` | `localhost` |
| `Postgres__Port` | `5432` |
| `Postgres__Database` | `dotnet7dapper_db` |
| `Postgres__Username` | `admin` |
| `Postgres__Password` | `admin` |
| `RabbitMQ__Host` | `localhost` |
| `RabbitMQ__Port` | `5672` |
| `RabbitMQ__Username` | `admin` |
| `RabbitMQ__Password` | `admin` |
| `RabbitMQ__PrefetchCount` | `50` |
| `Kestrel__Endpoints__Http__Url` | `http://localhost:8115` |

Keep the prefetch count at 50, as in every service.

## Build and run

The .NET SDK is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). From this folder:

```bash
dotnet build -c Release -v quiet
dotnet bin/Release/net7.0/dotnet7DapperReferenceService.dll
```

Port 8115, database `dotnet7dapper_db`, queue `dotnet7dapper`.
