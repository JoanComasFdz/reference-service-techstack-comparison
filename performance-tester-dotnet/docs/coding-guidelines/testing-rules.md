# Testing rules

How tests in performance-tester-dotnet are written. How they are built and run (containers, golden files, naming) is in [testing.md](../testing.md); the end-to-end scenarios add the [E2E rules](../../src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md).

- **Test code follows the same rules as production code:** the [baseline](coding-rules-csharp.md), [architecture.md](architecture.md) and [project-rules.md](project-rules.md), with the exceptions stated there.
- **A test's name is `Situation_Outcome`,** as [Chapter 4](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter4/02-readable-tests.md#a-test-name-states-a-fact) names it: a function's tests in a nested class named after the function, a component's tests by what its caller sees, an E2E scenario as `Achievement_Situation`. Examples in [testing.md](../testing.md#naming).
- **Pure code gets unit tests:** values in, values out, no fakes.
- **Shell code gets integration tests** against real PostgreSQL and RabbitMQ (Testcontainers). Never a mock.
- **In a test that spans more than one class (integration and E2E), assertions are `JoanComasFdz.AssertingThat` extensions on the object under test** (`AssertingThat<EventConsumer>`, `AssertingThat<PostgreSQL>`), not on the values it returns. A unit test uses xUnit's `Assert`. No FluentAssertions.
- **A slice's progress is observed through `ProgressRecorder<T>`** (`PerformanceTester.IntegrationTesting`): pass `recorder.Report` as the callback, then `await recorder.WaitUntilAsync(condition)`. No hand-written locks or `TaskCompletionSource` waiters.
- **Wait conditions are pure queries over what was received,** in a static class in the test project (`ProcessMonitorProgressQueries.CountSamples(received) >= 5`). Assertions on progress use the same queries.
- **Culture independence is checked with `Cultures.Under`** (`PerformanceTester.Testing`), never a hand-written `try`/`finally` around `CultureInfo.CurrentCulture`.
- **A test project references production projects and the shared test helpers, never another test project;** a test that needs another slice registers it in its own host. (checked)
- **Tests mirror the folders of the code they test.** (checked)
