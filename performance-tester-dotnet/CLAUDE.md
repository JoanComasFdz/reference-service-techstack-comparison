## Commands

Run from `performance-tester-dotnet/`. There is no solution file here: a bare `dotnet build` or `dotnet test` fails with MSB1003. Pass `src/PerformanceTester.sln` or a project path.

- Build everything: `dotnet build src/PerformanceTester.sln`
- Test everything (Docker running): `dotnet test src/PerformanceTester.sln`
- One test project: `dotnet test src/PerformanceTester.Infrastructure.Tests`
- One test class or method: `dotnet test src/PerformanceTester.Functional.Tests --filter "FullyQualifiedName~ResultTaskLinqExtensionsTests.Query_WhenEveryStepSucceeds_ShouldSeeEveryValue"`
- See integration test logs: add `--logger "console;verbosity=detailed"`
- Formatting check, as CI runs it: `dotnet format src/PerformanceTester.sln --verify-no-changes`
- End-to-end CLI tests (Docker running, k6 installed): `dotnet test src/PerformanceTester.Cli.E2E`
- Run the CLI: `dotnet run --project src/PerformanceTester.Cli -- test --port 8094 --database go_db` or `-- compare --folder <dir>`

## Conventions

- Coding rules are `docs/coding-guidelines/CODING_GUIDELINES.md` (baseline `coding-rules-csharp.md`, plus `project-rules.md`); `.claude/rules/performance-tester-csharp.md` and `performance-tester-tests.md` hold the parts the build doesn't check.
- Use `Docker.DotNet.Enhanced`, not `Docker.DotNet` (unmaintained).
- Don't add `System.CommandLine.Hosting`; `CommandHost` builds a host per command and never starts it: nothing is a hosted service (the Orchestrator connects and disconnects the event consumer itself).
- Don't add FluentAssertions (v8 needs a paid license); tests use xUnit `Assert` and `JoanComasFdz.AssertingThat`.
- A change to a slice's behaviour or structure updates its README and `how-it-works.html` in the same PR.

## Gotchas

- `*.IntegrationTests` and `PerformanceTester.Cli.E2E` start PostgreSQL and RabbitMQ with Testcontainers and need Docker running; they don't use the docker-compose infrastructure.
- The other `*.Tests` projects and `PerformanceTester.Architecture.Tests` need no Docker. `Architecture.Tests` also fails when a README, doc or how-it-works page names a `.cs` file that doesn't exist; CI runs it on doc-only changes.
- The ApiLoadTesting and Orchestration integration tests and `Cli.E2E` need `k6` on PATH; service discovery needs `lsof` (or `ss`) on Linux.
- Integration test containers are never stopped and are reused across runs, on fixed ports 20000-20002 with named volumes (`docs/testing.md`): a port clash there is the likely failure, and data survives between runs.
