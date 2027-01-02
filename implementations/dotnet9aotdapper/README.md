# .NET 9 Native AOT Dapper reference service

The [`dotnet9aot`](../dotnet9aot) service with Dapper 2.1.100 and Dapper.AOT 1.1.0 over Npgsql 9.0.5 instead of hand-written Npgsql commands, compiled ahead of time to a native executable: ASP.NET Core 9 minimal API (`net9.0`) and RabbitMQ.Client 7.3.1. The event types come from [`dotnet.events`](../dotnet.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `dotnet9aot`, and only there, so the two compare raw Npgsql with Dapper under Native AOT:

- `InstrumentStatusRepository.cs` reads and writes with Dapper's `QueryFirstOrDefaultAsync` and `ExecuteScalarAsync`, the same calls and SQL as [`dotnet9dapper`](../dotnet9dapper). Dapper maps with reflection, which Native AOT can't compile; Dapper.AOT's source generator (`[module: DapperAot]`, and `Dapper.AOT` in the project's `InterceptorsNamespaces`) replaces those calls with mapping code generated at compile time.
- Its own port, database, table (`dotnet9aotdapper_instrument_status`) and queue, so it can run next to `dotnet9aot`.

Everything else is `dotnet9aot`'s: source-generated JSON, `PublishAot`, `IsAotCompatible` and `InvariantGlobalization`, and the table created on startup with `CREATE TABLE IF NOT EXISTS`.

## Deviations

None.

## Configuration

Defaults are in `appsettings.json`; environment variables override them (`__` separates the levels, e.g. `Postgres__Host` for `Postgres:Host`). `.env.example` lists them.

| Variable | Default |
|---|---|
| `Postgres__Host` | `localhost` |
| `Postgres__Port` | `5432` |
| `Postgres__Database` | `dotnet9aotdapper_db` |
| `Postgres__Username` | `admin` |
| `Postgres__Password` | `admin` |
| `RabbitMQ__Host` | `localhost` |
| `RabbitMQ__Port` | `5672` |
| `RabbitMQ__Username` | `admin` |
| `RabbitMQ__Password` | `admin` |
| `RabbitMQ__VirtualHost` | `/` |
| `RabbitMQ__PrefetchCount` | `50` |
| `Kestrel__Endpoints__Http__Url` | `http://localhost:8119` |

Keep the prefetch count at 50, as in every service.

## Build and run

The .NET SDK is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Native AOT on Linux also needs `clang` and `zlib1g-dev`, which `setup-environment.sh` installs too. From this folder:

```bash
dotnet publish Dotnet9DapperReferenceServiceAoT.csproj -c Release -v quiet
./bin/Release/net9.0/linux-x64/publish/dotnet9AotDapperReferenceService
```

Port 8119, database `dotnet9aotdapper_db`, queue `dotnet9aotdapper`.
