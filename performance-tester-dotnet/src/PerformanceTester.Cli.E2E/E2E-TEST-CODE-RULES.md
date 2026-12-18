# End-to-end test code rules (binding)

These rules are binding for `PerformanceTester.Cli.E2E`. They are baconreader-morphe-patches'
[E2E-TEST-CODE-RULES.md](https://github.com/JoanComasFdz/baconreader-morphe-patches/blob/main/tests/BaconReader.E2E/E2E-TEST-CODE-RULES.md),
translated from Appium and an Android app on a phone to a CLI in a terminal, without its Gherkin parts: a scenario
is a sentence for its name and `// Given`, `// When`, `// Then` blocks for its body.

The aim: a scenario reads like what a user does in a terminal and what they see, in the CLI's own words, and
everything that isn't the scenario lives in `Infrastructure/`.

## A full example

```csharp
namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>A full test run against a reference service: what it shows, what it writes, what it monitors.</summary>
public sealed class RunTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task ATestRunMeasuresTheReferenceServiceAndWritesItsReports()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(test, port, database, events, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var configuration = await Terminal.PerformanceTester.ConfigurationTable.ReadAsync();
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(configuration).ShowsTheSettings(events);
        Asserting.That(messages).ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}");
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }
}
```

## a. Test shape

- A class is `public sealed class <Topic>Tests(ITestOutputHelper output) : BaseE2E(output)`, in a folder of its own
  under its domain folder (rule g).
- A scenario is one `[Fact]`, `public async Task`, no parameters. Its **name** is the scenario as a sentence in
  PascalCase, what a user would say happened: `ATestRunFailsWhenNoServiceListensOnItsPort`.
- The body is `// Given` once (or none, when BaseE2E already set up everything it needs), then a `// When` and a
  `// Then` for each round, in order. It calls only `Terminal`, `ReferenceService`, `ResultsFolder` and
  `Asserting.That`: no `Process`, no files or folders, no RabbitMQ or HTTP, no `Assert.*`, no delays.
- Strings appear only for text the CLI composes around names and numbers (an `[ERROR]` line, a path in an `[OK]`
  line: rule e), and for what a Given exports.
- `ScenarioShapeTests` (no containers, no CLI) fails a scenario that breaks any of this.

## b. BaseE2E

`Infrastructure/BaseE2E.cs` owns everything that isn't the scenario:
- **the infrastructure:** the RabbitMQ and PostgreSQL test containers of `PerformanceTester.IntegrationTesting`
  (started once per run, shared with every test project), a RabbitMQ vhost of the scenario's own (the CLI purges
  every queue of its vhost), and the reference service's database;
- **the terminal:** its environment exports the `PERFTEST_` variables that point the CLI at those containers, that
  vhost and those containers' names; its current folder is a fresh temporary folder, where
  the CLI writes its logs;
- **the CLI:** the one this solution builds (a `ProjectReference` builds it first), run with the `dotnet` that runs
  the tests;
- **the reference service** (`Fakes/ReferenceService`): created per scenario on a free port, started or set up by
  the scenario's Given;
- **the results folder** (`Disk/ResultsFolder`): inside the current folder, nested in folders that don't exist yet;
- after the scenario: the CLI killed if it still runs, the reference service stopped, the vhost and the folder
  deleted.

A scenario never repeats any of that.

## c. Terminal

`Infrastructure/Shell/` models the terminal as the user uses it: its environment, and the CLI in it.
- **`Terminal`**: the shell. `Export(variable, value)` is `export NAME=value`; it changes the shell, not a process,
  so it is the one member that isn't async.
- **`Terminal.PerformanceTester`**: the CLI. One class per part of its output the user reads:
  `Help`, `ConfigurationTable`, `ResultsTable`, `Messages` (the `[OK]`, `[WARN]`, `[ERROR]` lines and the log's
  errors) and `Exit` (the exit code).
- every member that touches the CLI is async with an `Async` suffix:
  - **Act**: `RunAsync(command, options…)`, typing the command and pressing Enter;
  - **Wait**: `WaitUntilFinishedAsync()`, until the prompt is back;
  - **Read**: `ReadAsync()` returns an immutable record snapshot of that part: vocabulary values (rule e) where it
    shows one kind of thing (an option, a command, an exit status), the shown text where it composes a line.
- Snapshots don't wait: a scenario waits until the CLI finished before it reads, and a read before that throws.
- Reading the output is private to the part that shows it (`OutputLines`, the cursor movements of the progress line
  removed). A scenario never sees a raw line.

## d. Assertions

- Each snapshot record has its own static `<Type>Assertions` class next to it (`ExitSnapshotAssertions.cs` next to
  `ExitSnapshot.cs`), with extension methods on `AssertingThat<T>` in the CLI's language: `ListsTheCommands(…)`,
  `ShowsTheSettings(…)`, `ExitedWith(…)`, `HasTheReportsOfOneTestRun()`; never `TextIs(…)`.
- A "must not be there" has its own assertion: `ShowsNoLoggedError()`, `HasNoReports()`.
- They return the `AssertingThat<T>` for chaining, use xunit's `Assert` inside, and their message says what the user
  sees against what was expected: "The CLI exited with 3, but 0 was expected."
- Read and assert on separate lines.

## e. Vocabulary

- `Infrastructure/Vocabulary/` holds one Dunet union per kind of thing a scenario names (a command, an option, an
  environment variable, a container, a report file, an exit status), one file per kind, each with one function from
  a case to what the CLI shows (`ToShownText`, and `ToName`/`ToShownValue` for an option): the only place those
  strings live. The reverse (`Read`) comes from it.
- An option carries its value (`new Option.Events(50)`): what the user types, what the help lists as its default, and
  what the configuration table shows are the same case.
- A **name** of a thing a scenario acts on or checks is a vocabulary case. A **text the CLI composes** (an `[ERROR]`
  line, a path) is the string itself.
- Every union has an `Unlisted` case: what the CLI shows (or a user types) that no case names, so a failing
  assertion names it as the CLI shows it, and a scenario can type what the CLI must reject
  (`new Option.Unlisted("--api-duration", "banana")`).
- A case is added when a scenario needs it; no up-front lists.

## f. Isolation

A scenario never depends on another scenario or on what ran before it: everything it needs comes from BaseE2E (its
own vhost, current folder, results folder and reference service on its own port) and its own steps. Scenarios run
one after another (`xunit.runner.json`): each full test run measures CPU and throughput, which other scenarios
running at the same time would skew.

## g. Adding a test

1. Write the scenario's sentence and its Given, When and Then in plain words first.
2. Find its **domain folder** under `Scenarios/`: the command or concern it is about (`Usage`, `Configuration`,
   `TestCommand`, `CompareCommand`).
3. Its **class** is its topic's, `<Topic>Tests.cs`, in a folder of its own named for the class without `Tests`
   (`Scenarios/TestCommand/Run/RunTests.cs`). Its namespace stays the domain folder's
   (`PerformanceTester.Cli.E2E.Scenarios.TestCommand`).
4. Write the scenario (rules a–f).
5. Grow `Infrastructure/` only by what this scenario needs: the members, vocabulary cases and assertions it calls.
6. `dotnet test src/PerformanceTester.Cli.E2E` (Docker running, k6 installed).
