# Java 25 Quarkus reference service

Quarkus 3.40.2 (Java 25): Quarkus REST with Jackson, Hibernate ORM with Panache over the PostgreSQL JDBC driver, and SmallRye Reactive Messaging for RabbitMQ (versions in `pom.xml`). The event types come from [`java25.events`](../java25.events). It runs as a GraalVM native executable for benchmarks, or as a JAR on the JVM for quick runs. It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service), with one deviation.

**`@Transactional` handler.** The message handler (`StatusChangedHandler.java`) is `@Transactional`: Hibernate ORM in Quarkus writes only inside a transaction (Panache's `persist` fails without one). It is also `@Blocking`, so the database write runs on a worker thread.

- `ReflectionConfiguration.java` registers the event classes for reflection, so Jackson can deserialize them in the native executable.
- On startup Hibernate (`quarkus.hibernate-orm.database.generation=update`) creates the table `java25quarkusgraal_instrument_status`.
- The database is `java25quarkus_db`, not `java25quarkusgraal_db`.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.properties` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java25quarkus_db` |
| `POSTGRES_USER` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USER` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |

The HTTP port (8103) and the prefetch count (50) are set in `application.properties`.

## Build and run

The GraalVM JDK 25 (which includes `native-image`) and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first:

```bash
(cd ../java25.events && mise exec java@25 -- mvn -q clean install)
```

Native executable (what `run-all-tests.sh --native` uses; the build takes several minutes):

```bash
mise exec java@25 -- mvn -q clean package -Pnative -DskipTests
./target/java25QuarkusReferenceService-runner
```

JAR on the JVM (what `run-all-tests.sh` uses without `--native`):

```bash
mise exec java@25 -- mvn -q clean package -DskipTests
mise exec java@25 -- java -jar target/java25QuarkusReferenceService.jar
```

The build produces an uber-jar, which `pom.xml` renames from `-runner.jar` to `java25QuarkusReferenceService.jar`.

Port 8103, database `java25quarkus_db`, queue `javaQuarkusGraal25`.
