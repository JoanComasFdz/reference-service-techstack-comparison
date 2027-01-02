---
name: add-implementation
description: Add a new reference-service implementation (a new language, framework, runtime or .NET/Java version) to the benchmark and wire it into its profile, the scripts and docs.
disable-model-invocation: true
---

# Add an implementation

1. Create `implementations/<name>/` implementing the spec in `README.md` ("Reference service specification") and the rules in `implementations/README.md`. Pick an unused port: `./scripts/tools/testing/run-all-tests.sh --help` lists the ones taken. Use a queue name no other service uses.
2. Read every connection setting from environment variables with defaults matching `scripts/infrastructure/docker-compose.yml`; list them in `implementations/<name>/.env.example`.
3. Add `implementations/<name>/performance-profile.yaml`: copy a sibling's, and set its `service` section (build steps, start command, the environment variables that point the service at `{{postgres.*}}`, `{{rabbitmq.*}}` and `{{port}}`). A GraalVM service also gets `performance-profile-native.yaml`, which builds the native executable. The tester creates the database.
4. Add a `test_service` call to `main` in `scripts/tools/testing/run-all-tests.sh` (service name `<x>ReferenceService`, whose lowercased prefix + `_db` is its database; port; directory; queue), and the service to `show_usage`. For a new .NET version, add it to `DOTNET_VERSIONS` and the port maps instead.
5. Add a `check_build` line to `scripts/tools/build/test-all-builds.sh`.
6. If the build leaves an artifact name not yet in `ARTIFACTS` in `scripts/tools/build/clean-binaries.sh`, add it.
7. If it needs a new tool or SDK version: pin it in `.mise.toml` (setup installs it with `mise install`), add a smoke check to `scripts/infrastructure/setup/verify-environment.sh`, and handle any non-mise install in `setup-environment.sh` / `uninstall-environment.sh`.
8. Add the service to the Implementations table in the root `README.md`, and raise the count of implementations in its intro and badge; add its `GET /kpi` to `test.http`. Its own `README.md` has a `## Deviations` section: each deviation from the rules, or None.
9. Verify: `./scripts/tools/build/test-all-builds.sh --stop-on-error`, then start the infrastructure (`mise run infra-up`) and benchmark it alone through its profile: `dotnet run --project src/PerformanceTester.Cli -- test --profile ../implementations/<name>/performance-profile.yaml --port <port> --database <name>_db --events 100 --api-duration 5s` from `performance-tester-dotnet/`.
