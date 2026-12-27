# Java 25 Spring Boot GraalVM reference service

The [`java25springboot`](../java25springboot) service built for GraalVM Native Image: Spring Boot 4.2.1 (Java 25) with Spring Web MVC, Spring Data JPA (Hibernate) over the PostgreSQL JDBC driver, and Spring AMQP, plus GraalVM's `native-maven-plugin` (versions in `pom.xml`). The event types come from [`java25.events`](../java25.events). It runs as a native executable for benchmarks, or as a JAR on the JVM for quick runs. It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `java25springboot`:

- `StatusChangedHandler.java` registers the event classes with `@RegisterReflectionForBinding`, so Jackson can (de)serialize them in the native executable. `NativeHintsConfig.java` holds no hints; Spring's AOT processing generates the rest.
- `pom.xml` has a `native` profile that compiles the native executable during `package`.
- It has its own port, database, table (`java25springbootgraal_instrument_status`) and queue, so it can run next to the JVM service.

On startup Hibernate (`ddl-auto: update`) creates the table. It adds missing columns but doesn't change or drop existing ones.

Spring Data's `save()` runs in a transaction, so an insert sends `BEGIN`, `INSERT`, `COMMIT`; that default stays. Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask.

## Deviations

None.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java25springbootgraal_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8102` |

## Build and run

The GraalVM JDK 25 (which includes `native-image`) and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first:

```bash
(cd ../java25.events && mise exec java@25 -- mvn -q clean install)
```

Native executable (what `run-all-tests.sh --native` uses; the build takes several minutes):

```bash
mise exec java@25 -- mvn -q clean package -Pnative -DskipTests
./target/java25SpringBootGraalReferenceService
```

JAR on the JVM (what `run-all-tests.sh` uses without `--native`):

```bash
mise exec java@25 -- mvn -q clean package -DskipTests
mise exec java@25 -- java -jar target/java25SpringBootGraalReferenceService.jar
```

Port 8102, database `java25springbootgraal_db`, queue `javaSB25Graal`.
