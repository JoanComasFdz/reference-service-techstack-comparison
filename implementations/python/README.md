# Python reference service

Python 3.13 with FastAPI 0.168.1 on uvicorn 0.58.0, SQLAlchemy 2 over psycopg 3 for PostgreSQL, and pika 1.5.2 for RabbitMQ (versions in `requirements.txt`). The RabbitMQ consumer runs on a background thread with a pika `BlockingConnection`. `GET /kpi` and `POST /instrument-status` are plain `def`s, so FastAPI runs them in its thread pool: SQLAlchemy's calls block, and would block the event loop in an `async def`. `POST /instrument-status` validates its body with a Pydantic model; FastAPI answers an invalid body with `422`, so an exception handler turns it into the `400` the specification asks for. It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service), with one deviation.

**Explicit commit.** A SQLAlchemy session doesn't auto-commit, so the service calls `commit()` after each insert (and `rollback()` on failure). Quarkus also writes in an explicit transaction (`@Transactional`), and Go and Spring get the same `BEGIN` / `COMMIT` from their framework's defaults ([what each service sends](../README.md#what-each-service-sends)). Reads also run in a transaction, which SQLAlchemy ends with `ROLLBACK`, its default.

On startup `create_all` creates the table `python_instrument_status` if it is missing.

## Configuration

Environment variables, with the defaults in `models.py` and `main.py` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `python_db` |
| `POSTGRES_USER` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USER` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH_COUNT` | `50` |
| `SERVER_PORT` | `8099` |

## Build and run

Python is pinned in [`.mise.toml`](../../.mise.toml); [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh) installs it and the packages in `requirements.txt` (by hand: `python -m pip install -r requirements.txt`). There is no build step. From this folder:

```bash
./pythonReferenceService
```

The wrapper script activates mise, checks the packages are installed, and starts uvicorn with the process named `pythonReferenceService` (through `setproctitle`) rather than `python`, and with its access log off, so requests are not logged, as in the other services. Don't start the service with `python3 main.py`.

Port 8099, database `python_db`, queue `pythonFastAPI`.
