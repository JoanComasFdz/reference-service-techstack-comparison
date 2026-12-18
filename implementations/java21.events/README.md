# Java 21 events library

The CloudEvents 1.0 event types shared by the Java 21 services ([`java21springboot`](../java21springboot), [`java21springbootgraal`](../java21springbootgraal), [`java21quarkusgraal`](../java21quarkusgraal)): `CloudEvent` (with the `privacyrelevant` and `kind` extensions), `InstrumentStatusChangedEvent` and `InstrumentStatusKpiUpdatedEvent`. Plain POJOs, with no framework dependency; Jackson annotations are an optional dependency.

Maven coordinates: `com.joancomasfdz.java21.events:java21-events:1.0.0`.

## Build

The services resolve the library from the local Maven repository, so install it before building any of them, with the same JDK (from this folder):

```bash
mise exec java@21 -- mvn -q clean install
```

`run-all-tests.sh` does this before it builds the Java 21 services.
