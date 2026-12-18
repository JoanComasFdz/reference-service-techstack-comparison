---
paths:
  - "performance-tester-dotnet/src/*Tests/**"
  - "performance-tester-dotnet/src/PerformanceTester.Cli.E2E/**"
---

- Write assertions as `JoanComasFdz.AssertingThat` extensions on the slice's class (`AssertingThat<EventConsumer>`), not on the values it returns, including for `Result` failures and exceptions. Pattern: `performance-tester-dotnet/docs/02.INTEGRATION_TEST_DESIGN.md`, "Assertion Pattern: Extending Infrastructure vs Extending Values".
- Wait on a slice's progress with `ProgressRecorder<T>` and pure query functions; no hand-written locks or `TaskCompletionSource` waiters.
- Check culture independence with `Cultures.Under` from `PerformanceTester.Testing`.
- `PerformanceTester.Cli.E2E` follows `src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md`.
