# End-to-end test code rules

The rules for `PerformanceTester.Cli.E2E`, on top of the [testing rules](../../docs/coding-guidelines/testing-rules.md). A scenario reads like what a user does in a terminal and what they see, in the CLI's own words. Everything that isn't the scenario lives in `Infrastructure/`.

Run them with `dotnet test src/PerformanceTester.Cli.E2E` (Docker running, k6 installed).

## The scope: everything the CLI did

**The scope of an E2E test is exactly everything the system under test did: the CLI, from the moment the command is typed until the prompt is back.** This is the design rule every other rule here serves.

- **Nothing the CLI did is out of scope.** Its setup, its measured phases, its own work between and after them (reading the service's CPU time, counting the stored rows, stopping the monitors, writing the reports) and its teardown are all part of what a scenario checks.
- **A scenario is never narrowed to leave a part of the run out.** When the CLI does something its output doesn't account for, such as a sample taken after the run it reports has ended, the CLI is fixed, not the scenario: the run's total runtime ends when the monitors stop for that reason.
- **Nothing the CLI didn't do is in scope.** The reference service, the containers and the terminal are the world BaseE2E gives the scenario (rule b): a scenario sets them up, and checks only what the CLI showed, wrote and returned. Where the CLI shows what it did to that world, the scenario checks it against what the world counted (the requests shown against the ones the reference service served).
- **What the CLI shows is checked whole.** A run that succeeds shows no `[ERROR]` and no `[WARN]` the scenario didn't expect, and a run that fails shows only its one error. The coarse CPU time warning is the one `[WARN]` a scenario always lets through: whether it shows depends on how much CPU the machine gives the service, not on the scenario.
- **Two exceptions.** The log file isn't checked: log lines are never tested (the [baseline](../../docs/coding-guidelines/coding-rules-csharp.md), *Core and shell*). Teardown only closes connections, which the CLI doesn't show: a scenario checks it through how the CLI ends, its exit code and its last lines, after a cancelled run too.

## Example

```csharp
namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>A full test run against a reference service: what it shows, what it writes, what it monitors.</summary>
public sealed class RunTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserGetsTheServiceMeasuredAndItsReports_AfterATestRun()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var configuration = Terminal.PerformanceTester.ConfigurationTable.Read();
        var results = Terminal.PerformanceTester.ResultsTable.Read();
        var messages = Terminal.PerformanceTester.Messages.Read();
        var folder = ResultsFolder.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        var inactivityTimeout = new Option.InactivityTimeout(TimeSpan.FromMinutes(2));
        Asserting.That(configuration).ShowsTheSettings(
            events, apiDuration, port, database, resultsFolder, warmupEvents, warmupApiCalls, inactivityTimeout);
        Asserting.That(results)
            .ShowsAThroughputForEveryPhase()
            .ShowsEveryApiCallSucceeded()
            .ShowsTheRequestsTheServiceServed(ReferenceService, warmupApiCalls);
        Asserting.That(messages)
            .ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}")
            .ShowsNoOtherWarning()
            .ShowsNoError();
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }
}
```

## a. Test shape

- A class is `public sealed class <Topic>Tests(ITestOutputHelper output) : BaseE2E(output)`, in a folder of its own under its domain folder (rule g).
- A scenario is one `[Fact]`, `public async Task`, without parameters. Its name is `Achievement_Situation`, as [Chapter 4](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter4/02-readable-tests.md#the-subject-changes-with-the-level) names a product test: what the user achieves, then the situation, each in PascalCase with one underscore between, without `Should`, `When` or `Given`: `UserIsToldTheRunFailed_OnAPortNoServiceListensOn`.
- The body is `// Given` once (or none, when BaseE2E already sets up everything it needs), then a `// When` and a `// Then` for each round, in order. It reads into variables, then asserts on them: no `Asserting.That(await …)`, and no assertion before the first `// Then`.
- It calls only `Terminal`, `ReferenceService`, `ResultsFolder` and `Asserting.That`: no `Process`, `File`, `Directory`, `Console`, `Environment`, `HttpClient`, RabbitMQ `ConnectionFactory`, `Assert.*`, `Task.Delay` or `Thread.Sleep`.
- The options of a `RunAsync` or the expected values of an assertion may share one continuation line, so the call reads like the command typed: the one exception to wrapping all or nothing ([project-rules.md](../../docs/coding-guidelines/project-rules.md#exceptions-to-the-baseline)).
- Strings appear only for text the CLI composes around names and numbers (an `[ERROR]` line, a path in an `[OK]` line: rule e), and for a value a Given exports.
- `Infrastructure/ScenarioShapeTests.cs` checks rules a and g on every scenario's source, without containers or the CLI.

## b. BaseE2E

`Infrastructure/BaseE2E.cs` owns everything that isn't the scenario. A scenario never repeats any of it.

- **The infrastructure:** the RabbitMQ and PostgreSQL test containers of `PerformanceTester.IntegrationTesting` (started once per run, shared with every test project), a RabbitMQ vhost of the scenario's own (the CLI purges every queue of its vhost), and the reference service's database.
- **The terminal:** its environment exports the `PERFTEST_` variables that point the CLI at those containers, that vhost and those containers' names. Its current folder is a fresh temporary folder, where the CLI writes its logs.
- **The CLI:** the one this solution builds (a `ProjectReference` builds it first), run with the `dotnet` that runs the tests.
- **The reference service** (`FakeReferenceService`, shared with the integration tests in `PerformanceTester.IntegrationTesting/Fakes/`): a fake, created per scenario on a free port, started or set up by the scenario's Given.
- **The results folder** (`Disk/ResultsFolder`): inside the current folder, nested in folders that don't exist yet.
- **After the scenario:** the CLI killed if it still runs, the reference service stopped, the vhost and the folder deleted.

## c. Terminal

`Infrastructure/Shell/` models the terminal as the user uses it: its environment, and the CLI in it.

- **`Terminal`**: the shell. `Export(variable, value)` is `export NAME=value`. It changes the shell, not a process, so it isn't async.
- **`Terminal.PerformanceTester`**: the CLI. One class per part of its output the user reads: `Help`, `ConfigurationTable`, `ResultsTable`, `Messages` (the `[OK]`, `[WARN]` and `[ERROR]` lines) and `Exit` (the exit code).
- Acting on the CLI and waiting for it are async, with an `Async` suffix; reading what it showed isn't, because by then the output is in memory:
  - **Act:** `RunAsync(command, options…)` types the command and presses Enter.
  - **Act:** `PressCtrlC()` sends Ctrl+C. It only sends a signal, so it isn't async, as `Export` isn't.
  - **Wait:** `WaitUntilFinishedAsync()` waits until the prompt is back; `WaitUntilTheApiTestRunsAsync()` until the progress shows the read API test.
  - **Read:** `Read()` returns an immutable record snapshot of that part: vocabulary values (rule e) where it shows one kind of thing (an option, a command, an exit status), the shown text where it composes a line.
- Snapshots don't wait: a scenario waits until the CLI has finished before it reads, and a read before that throws.
- Parsing the output is private to the part that shows it (`OutputLines`, with the progress line's cursor movements removed). A scenario never sees a raw line.

## d. Assertions

- Each snapshot record has its own static `<Type>Assertions` class next to it (`ExitSnapshotAssertions.cs` next to `ExitSnapshot.cs`), with extension methods on `AssertingThat<T>` in the CLI's language: `ListsTheCommands(…)`, `ShowsTheSettings(…)`, `ExitedWith(…)`, `HasTheReportsOfOneTestRun()`; never `TextIs(…)`.
- "Must not be there" has its own assertion: `ShowsNoError()`, `ShowsNoOtherWarning(…)`, `HasNoReports()`, `IsNotShown()`.
- They return the `AssertingThat<T>` for chaining and use xUnit's `Assert` inside. Their message says what the user sees against what was expected: "The CLI exited with 3, but 0 was expected."

## e. Vocabulary

- `Infrastructure/Vocabulary/` holds one Dunet union per kind of thing a scenario names (`Command`, `Option`, `EnvironmentVariable`, `Container`, `ReportFile`, `ExitStatus`), one file each. Each has one function from a case to what the CLI shows (`ToShownText`; `ToName` and `ToShownValue` for an option), the only place those strings live; where a snapshot reads the thing back, its `Read` is the reverse of that function. `Duration` is a static class: how the CLI writes a duration (`30s`, `5m`, `2h`) and reads it back.
- An option carries its value (`new Option.Events(50)`): what the user types, what the help lists as its default and what the configuration table shows are the same case.
- The name of a thing a scenario acts on or checks is a vocabulary case. A text the CLI composes (an `[ERROR]` line, a path) is the string itself.
- Every union has an `Unlisted` case: what the CLI shows, or a user types, that no case names. A failing assertion then names it as the CLI shows it, and a scenario can type what the CLI must reject (`new Option.Unlisted("--api-duration", "banana")`).
- A case is added when a scenario needs it; no up-front lists.

## f. Isolation

A scenario never depends on another scenario or on what ran before it: everything it needs comes from BaseE2E (its own vhost, current folder, results folder, and reference service on its own port) and from its own steps. Scenarios run one at a time (`xunit.runner.json`), and CI runs them in a step of their own after every other test assembly: a test run measures CPU and throughput, which tests running alongside would skew. `dotnet test` on the whole solution runs assemblies in parallel, so run `dotnet test src/PerformanceTester.Cli.E2E` by itself when the numbers matter.

## g. Adding a test

1. Write the scenario's sentence and its Given, When and Then in plain words.
2. Pick its domain folder under `Scenarios/`, the command or concern it is about: `Usage`, `Configuration`, `TestCommand`, `CompareCommand`.
3. Put it in its topic's class, `<Topic>Tests.cs`, in a folder named after the class without `Tests` (`Scenarios/TestCommand/Run/RunTests.cs`). The namespace is the domain folder's (`PerformanceTester.Cli.E2E.Scenarios.TestCommand`).
4. Write the scenario (rules a–f).
5. Grow `Infrastructure/` only by what this scenario needs: the members, vocabulary cases and assertions it calls.
6. Run `dotnet test src/PerformanceTester.Cli.E2E`.
