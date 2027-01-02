# .NET 9 Native AOT reference service

The [`dotnet9`](../dotnet9) service compiled ahead of time to a native executable: ASP.NET Core 9 minimal API (`net9.0`), Npgsql 9.0.5 and RabbitMQ.Client 7.3.1. The event types come from [`dotnet.events`](../dotnet.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `dotnet9`, so that it compiles with Native AOT:

- Raw SQL through `NpgsqlDataSource` (`InstrumentStatusRepository.cs`) instead of Entity Framework Core, whose Native AOT support Microsoft marks as [experimental and not recommended for production](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries). Keep it that way.
- Source-generated JSON (`AppJsonSerializerContext.cs`), used for the HTTP response and for (de)serializing the RabbitMQ messages, instead of reflection.
- The project sets `PublishAot`, `IsAotCompatible` and `InvariantGlobalization` to `true`.
- On startup it creates the table `dotnet9aot_instrument_status` (with an index on `timestamp`) with `CREATE TABLE IF NOT EXISTS`.

## Deviations

None.

## Configuration

Defaults are in `appsettings.json`; environment variables override them (`__` separates the levels, e.g. `Postgres__Host` for `Postgres:Host`). `.env.example` lists them.

| Variable | Default |
|---|---|
| `Postgres__Host` | `localhost` |
| `Postgres__Port` | `5432` |
| `Postgres__Database` | `dotnet9aot_db` |
| `Postgres__Username` | `admin` |
| `Postgres__Password` | `admin` |
| `RabbitMQ__Host` | `localhost` |
| `RabbitMQ__Port` | `5672` |
| `RabbitMQ__Username` | `admin` |
| `RabbitMQ__Password` | `admin` |
| `RabbitMQ__VirtualHost` | `/` |
| `RabbitMQ__PrefetchCount` | `50` |
| `Kestrel__Endpoints__Http__Url` | `http://localhost:8093` |

Keep the prefetch count at 50, as in every service.

## Build and run

The .NET SDK is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Native AOT on Linux also needs `clang` and `zlib1g-dev`, which `setup-environment.sh` installs too. From this folder:

```bash
dotnet publish -c Release -v quiet
./bin/Release/net9.0/linux-x64/publish/dotnet9AotReferenceService
```

Port 8093, database `dotnet9aot_db`, queue `dotnet9aot`.
