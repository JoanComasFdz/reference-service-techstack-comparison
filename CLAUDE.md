<!-- Guidelines: docs/ai/claude-md-guidelines.md; .claude/rules/claude-md.md loads them whenever a CLAUDE.md is opened. -->
## Commands

- Tools are pinned in `.mise.toml`. In a shell where mise isn't activated, run them through it, `mise exec -- <tool> ...` (for example `mise exec -- dotnet --version`), or `eval "$(mise activate bash)"` once.
- Start PostgreSQL and RabbitMQ: `mise run infra-up`; stop: `mise run infra-down`.
- Check every implementation compiles: `./scripts/tools/build/test-all-builds.sh` (`--verbose`, `--stop-on-error`).
- Build and benchmark every service from its `implementations/<service>/performance-profile.yaml` (the tester creates the database, builds, starts, seeds and stops the service), quick run: `./scripts/tools/testing/run-all-tests.sh --events 100 --duration 5s`. Add `--native` for GraalVM native executables (each takes minutes to build). Results go to `performance-tester-dotnet/test-results/` unless `--results-folder`.
- List every service with its port: `./scripts/tools/testing/run-all-tests.sh --help`
- Benchmark one service, from `performance-tester-dotnet/`: `dotnet run --project src/PerformanceTester.Cli -- test --profile ../implementations/go/performance-profile.yaml --port 8094 --database go_db --events 1000 --api-duration 30s` (without `--profile`, it measures a service already running). It exits 0 when measured, 4 when an API test was aborted (reports saved, API numbers partial), 3 when a phase failed (all codes: `performance-tester-dotnet/src/PerformanceTester.Cli/README.md`).
- Compare results: `dotnet run --project src/PerformanceTester.Cli -- compare --folder <results folder>` (from `performance-tester-dotnet/`; writes `test-report-<timestamp>-summary.md` into that folder).
- Remove build artifacts: `./scripts/tools/build/clean-binaries.sh`
- Query a service by hand: `curl http://localhost:8094/kpi` (404 until it has stored an event).

## Conventions

- The services must stay comparable: a change to one service's behaviour or configuration applies to all of them, or is recorded as a deviation in that service's README.
- Name every branch after the change it carries (for example `claude/fix-throughput-window`), not with a generic or random name such as `claude/project-thread-ytm7kz`.
- Open every PR against `main` unless the user names another base. A branch created from another branch (to build on unmerged work) still gets its PR against `main`.
- When a branch or PR needs changes from `main` (or another branch) or has merge conflicts, rebase it onto that branch and force-push with `--force-with-lease`; do not merge the other branch into it.
- When a task needs several PRs, stack the ones that change the same files: create each branch from the previous one, and state the merge order in every PR. After one is merged, rebase the next onto `main`. PRs that share no files each start from `main`. Changes too small to review on their own go together in one PR.
- After opening a PR, watch it until it is merged or closed: fix failing CI and resolve merge conflicts (by rebasing, as above) as soon as they appear.

## Gotchas

- The tester's `test` command requires `--database`: `run-all-tests.sh` names it after the service, `<service name without ReferenceService, lowercased>_db` (Quarkus: `java21quarkus_db`, not `java21quarkusgraal_db`).
- Run Maven through the matching JDK, `mise exec java@21 -- mvn ...` or `java@25`: the `java` on PATH is not GraalVM, and a Java 21 service built with Java 25 fails ("Java 25 (69) is not supported by Byte Buddy").
- A Java service needs its events library installed first, with the same JDK: `mise exec java@21 -- mvn -q clean install` in `implementations/java21.events` (and `java25.events` for Java 25). The .NET events libraries build through their `ProjectReference`.
- `run.sh`, `setup-environment.sh` and `uninstall-environment.sh` install or remove tools and edit `~/.bashrc` / `~/.zshrc`; ask before running them.
- `run-all-tests.sh` deletes and recreates the RabbitMQ vhost `/` (every queue and exchange) when it starts.
