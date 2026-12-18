---
paths:
  - "performance-tester-dotnet/src/*Tests/**"
  - "performance-tester-dotnet/src/PerformanceTester.Cli.E2E/**"
---

How tests are built: `performance-tester-dotnet/docs/testing.md`. The rules the build doesn't check:

- Write assertions as `JoanComasFdz.AssertingThat` extensions on the object under test (`AssertingThat<EventConsumer>`, `AssertingThat<PostgreSQL>`), not on the values it returns.
- Wait on a slice's progress with `ProgressRecorder<T>` and pure query functions; no hand-written locks or `TaskCompletionSource` waiters.
- Check culture independence with `Cultures.Under` from `PerformanceTester.Testing`.
- A test project never references another test project.
- `PerformanceTester.Cli.E2E` follows `src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md`.
