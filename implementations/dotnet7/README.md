# .NET 7 reference service

ASP.NET Core 7 minimal API (`net7.0`) with Entity Framework Core (Npgsql.EntityFrameworkCore.PostgreSQL 7.0.18) and RabbitMQ.Client 7.2.2. The event types come from [`dotnet.events`](../dotnet.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

There is no `dotnet7aot`: ASP.NET Core supports Native AOT only from .NET 8. .NET 7 is out of support (since May 2024) and is here for the version comparison; the project sets `CheckEolTargetFramework` to `false` to silence the end-of-life warning. RabbitMQ.Client stays at 7.2.2: 7.3 and later depend on System.Diagnostics.DiagnosticSource 9, which doesn't support .NET 7 (the build warns).

On startup it creates the table `dotnet7_instrument_status` (with an index on `timestamp`) through `EnsureCreated` if it is missing.

## Deviations

None.

## Configuration

Defaults are in `appsettings.json`; environment variables override them (`__` separates the levels, e.g. `Postgres__Host` for `Postgres:Host`). `.env.example` lists them.

| Variable | Default |
|---|---|
| `Postgres__Host` | `localhost` |
| `Postgres__Port` | `5432` |
| `Postgres__Database` | `dotnet7_db` |
| `Postgres__Username` | `admin` |
| `Postgres__Password` | `admin` |
| `RabbitMQ__Host` | `localhost` |
| `RabbitMQ__Port` | `5672` |
| `RabbitMQ__Username` | `admin` |
| `RabbitMQ__Password` | `admin` |
| `RabbitMQ__PrefetchCount` | `50` |
| `Kestrel__Endpoints__Http__Url` | `http://localhost:8110` |

Keep the prefetch count at 50, as in every service.

## Build and run

The .NET SDK is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). From this folder:

```bash
dotnet build -c Release -v quiet
dotnet bin/Release/net7.0/dotnet7ReferenceService.dll
```

Port 8110, database `dotnet7_db`, queue `dotnet7`.
