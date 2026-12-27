# Rust reference service

Rust (the version `.mise.toml` pins, 2021 edition) with Actix Web 4 for HTTP, SeaORM 1 (sqlx, Tokio) for PostgreSQL and lapin 2 for RabbitMQ (`Cargo.toml`; resolved versions in `Cargo.lock`). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

On startup it creates the table `rust_instrument_status` with `CREATE TABLE IF NOT EXISTS`.

SeaORM's statement log (`sqlx_logging`, on by default at INFO) is switched off in `src/database.rs`, so SQL statements are not logged, as in the other services.

`cargo build --release` uses cargo's default release profile (`Cargo.toml` doesn't override it).

## Deviations

None.

## Configuration

Environment variables, with the defaults in `src/main.rs`. A `.env` file in this folder is loaded too (`.env.example` shows the format).

| Variable | Default |
|---|---|
| `DATABASE_URL` | `postgresql://admin:admin@localhost:5432/rust_db` |
| `RABBITMQ_URL` | `amqp://admin:admin@localhost:5672` |
| `RABBITMQ_PREFETCH_COUNT` | `50` |
| `SERVER_HOST` | `0.0.0.0` |
| `SERVER_PORT` | `8100` |
| `RUST_LOG` | `info` |

## Build and run

Rust is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh), which also installs the build packages it needs (`build-essential`, `pkg-config`, `libssl-dev`). From this folder:

```bash
cargo build --release -q
./target/release/rustReferenceService
```

Port 8100, database `rust_db`, queue `rustActix`.
