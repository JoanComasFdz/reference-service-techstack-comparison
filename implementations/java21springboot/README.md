# Java 21 Spring Boot reference service

Spring Boot 3.5.16 on the JVM (Java 21): Spring Web, Spring Data JPA (Hibernate) with the PostgreSQL JDBC driver, and Spring AMQP (versions in `pom.xml`). The event types come from [`java21.events`](../java21.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service) without deviation. The listener acknowledges each message manually after the row is stored.

On startup Hibernate (`ddl-auto: update`) creates the table `java21springboot_instrument_status`. It adds missing columns but doesn't change or drop existing ones.

The queue is named `javaSB`, the same as [`java25springboot`](../java25springboot)'s: don't run both at the same time.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java21springboot_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8097` |

## Build and run

The GraalVM JDK 21 and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first. From this folder:

```bash
(cd ../java21.events && mise exec java@21 -- mvn -q clean install)
mise exec java@21 -- mvn -q clean package -DskipTests
mise exec java@21 -- java -jar target/java21SpringBootReferenceService.jar
```

Port 8097, database `java21springboot_db`, queue `javaSB`.
