# Java 25 events library

The CloudEvents 1.0 event types shared by the Java 25 services ([`java25springboot`](../java25springboot), [`java25springbootgraal`](../java25springbootgraal), [`java25quarkusgraal`](../java25quarkusgraal)): `CloudEvent` (with the `privacyrelevant` and `kind` extensions), `InstrumentStatusChangedEvent` and `InstrumentStatusKpiUpdatedEvent`. Plain POJOs, with no framework dependency; Jackson annotations are an optional dependency.

Maven coordinates: `com.joancomasfdz.java25.events:java25-events:1.0.0`.

## Build

The services resolve the library from the local Maven repository, so install it before building any of them, with the same JDK (from this folder):

```bash
mise exec java@25 -- mvn -q clean install
```

`run-all-tests.sh` does this before it builds the Java 25 services.
