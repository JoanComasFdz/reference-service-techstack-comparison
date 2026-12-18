# .NET 10 Native AOT reference service

The [`dotnet10`](../dotnet10) service compiled ahead of time to a native executable: ASP.NET Core 10 minimal API (`net10.0`), Npgsql 10.0.4 and RabbitMQ.Client 7.3.1. The event types come from [`dotnet10.events`](../dotnet10.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `dotnet10`, so that it compiles with Native AOT:

- Raw SQL through `NpgsqlDataSource` (`InstrumentStatusRepository.cs`) instead of Entity Framework Core, which has limited AOT support. Keep it that way.
- Source-generated JSON (`AppJsonSerializerContext.cs`), used for the HTTP response and for (de)serializing the RabbitMQ messages, instead of reflection.
- The project sets `PublishAot`, `IsAotCompatible` and `InvariantGlobalization` to `true`.
- On startup it creates the table `dotnet10aot_instrument_status` (with an index on `timestamp`) with `CREATE TABLE IF NOT EXISTS`.

## Configuration

Defaults are in `appsettings.json`; environment variables override them (`__` separates the levels, e.g. `Postgres__Host` for `Postgres:Host`). `.env.example` lists them.

| Variable | Default |
|---|---|
| `Postgres__Host` | `localhost` |
| `Postgres__Port` | `5432` |
| `Postgres__Database` | `dotnet10aot_db` |
| `Postgres__Username` | `admin` |
| `Postgres__Password` | `admin` |
| `RabbitMQ__Host` | `localhost` |
| `RabbitMQ__Port` | `5672` |
| `RabbitMQ__Username` | `admin` |
| `RabbitMQ__Password` | `admin` |
| `RabbitMQ__VirtualHost` | `/` |
| `Kestrel__Endpoints__Http__Url` | `http://localhost:8105` |

`RabbitMQ__VirtualHost` is read by the code but not listed in `.env.example`.

The prefetch count, `RabbitMQ:PrefetchCount` (50), is set in `appsettings.json`; don't change it.

## Build and run

The .NET SDK is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Native AOT on Linux also needs `clang` and `zlib1g-dev`. From this folder:

```bash
dotnet publish -c Release -v quiet
./bin/Release/net10.0/linux-x64/publish/dotnet10AotReferenceService
```

Port 8105, database `dotnet10aot_db`, queue `dotnet10aot`.
