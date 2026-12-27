# Java 25 Spring Boot reference service

Spring Boot 4.2.1 on the JVM (Java 25): Spring Web MVC, Spring Data JPA (Hibernate) with the PostgreSQL JDBC driver, and Spring AMQP (versions in `pom.xml`). The event types come from [`java25.events`](../java25.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service). The listener acknowledges each message manually after the row is stored.

On startup Hibernate (`ddl-auto: update`) creates the table `java25springboot_instrument_status`. It adds missing columns but doesn't change or drop existing ones.

Spring Data's `save()` runs in a transaction, so an insert sends `BEGIN`, `INSERT`, `COMMIT`; that default stays. Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask. On the JVM it runs on the GraalVM CE JDK, whose top-tier JIT compiler is Graal, not HotSpot's C2 ([runtimes and memory](../README.md#runtimes-and-memory)).

## Deviations

None.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java25springboot_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8101` |

## Build and run

The GraalVM JDK 25 and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first. From this folder:

```bash
(cd ../java25.events && mise exec java@25 -- mvn -q clean install)
mise exec java@25 -- mvn -q clean package -DskipTests
mise exec java@25 -- java -jar target/java25SpringBootReferenceService.jar
```

Port 8101, database `java25springboot_db`, queue `javaSB25`.
