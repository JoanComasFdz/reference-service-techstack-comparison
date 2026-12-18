# .NET 10 reference service

ASP.NET Core 10 minimal API (`net10.0`) with Entity Framework Core (Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4) and RabbitMQ.Client 7.3.1. The event types come from [`dotnet10.events`](../dotnet10.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service) without deviation.

The Native AOT variant of this service is [`dotnet10aot`](../dotnet10aot).

On startup it creates the table `dotnet10_instrument_status` (with an index on `timestamp`) through `EnsureCreated` if it is missing.

## Configuration

Defaults are in `appsettings.json`; environment variables override them (`__` separates the levels, e.g. `Postgres__Host` for `Postgres:Host`). `.env.example` lists them.

| Variable | Default |
|---|---|
| `Postgres__Host` | `localhost` |
| `Postgres__Port` | `5432` |
| `Postgres__Database` | `dotnet10_db` |
| `Postgres__Username` | `admin` |
| `Postgres__Password` | `admin` |
| `RabbitMQ__Host` | `localhost` |
| `RabbitMQ__Port` | `5672` |
| `RabbitMQ__Username` | `admin` |
| `RabbitMQ__Password` | `admin` |
| `Kestrel__Endpoints__Http__Url` | `http://localhost:8104` |

The prefetch count, `RabbitMQ:PrefetchCount` (50), is set in `appsettings.json`; don't change it.

## Build and run

The .NET SDK is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). From this folder:

```bash
dotnet build -c Release -v quiet
dotnet bin/Release/net10.0/dotnet10ReferenceService.dll
```

Port 8104, database `dotnet10_db`, queue `dotnet10`.
