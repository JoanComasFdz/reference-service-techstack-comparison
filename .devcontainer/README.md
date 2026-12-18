# Devcontainer

A development container for this repository: open the folder in VS Code and run **Dev Containers: Reopen in Container**. The workspace is mounted at `/workspace`; the user is `node`, the shell zsh with oh-my-zsh.

## What's inside

Everything the benchmark needs is in the image, so `./scripts/tools/build/test-all-builds.sh` and `./scripts/tools/testing/run-all-tests.sh` work as soon as the container opens:

- every tool `.mise.toml` lists, at its versions (Maven, Go, Rust, the .NET SDKs 7 to 11, Bun, Python with the Python service's packages, k6), on `PATH` through mise's shims;
- the GraalVM JDKs 21 and 25 with `native-image` (`scripts/infrastructure/setup/install-graalvm.sh`), used as `mise exec java@21 -- ...`;
- clang and zlib1g-dev for .NET Native AOT and native-image;
- Node, `uv`, the Docker CLI with Compose, `gh`, `delta`, `jq`, `lsof`, fzf;
- Claude Code, with ccstatusline as its status line.

The image is built for the host's architecture: on an Apple silicon Mac (Docker Desktop) every toolchain is the arm64 build, GraalVM's `linux-aarch64` included, and the .NET Native AOT services are published for `linux-arm64`. Docker Desktop runs the containers in its virtual machine on macOS as on Windows, so the networks and ports below behave the same, and the tester's system metrics are that machine's.

`scripts/infrastructure/setup/verify-environment.sh` checks the toolchains. `setup-environment.sh` isn't needed in the container.

When the container is created, `post-create.sh` installs the Claude Code plugins `.claude/settings.json` enables, pulls the PostgreSQL and RabbitMQ images, and builds the claude-devtools image. Its log is `/tmp/postcreate.log`.

The 19 service ports (8090–8110, as `run-all-tests.sh --help` lists them) are forwarded to your machine. `CONTEXT7_API_KEY` is taken from your machine's environment, if set, for the Context7 plugin.

## Docker

The container uses your machine's Docker (the `docker-outside-of-docker` feature); it doesn't run its own. Containers it starts run next to it on your machine, so their published ports are on your machine's `localhost`, not the devcontainer's. It reaches them by joining their Docker networks instead. On every start, `post-start.sh` (log: `/tmp/poststart.log`):

- joins `performance-infra`, the network of `scripts/infrastructure/docker-compose.yml`, so PostgreSQL and RabbitMQ are `performancetest-postgres:5432` and `performancetest-rabbitmq:5672`. The scripts (`run-all-tests.sh`) switch to these names inside a container; a service you start by hand needs its host variables set to them;
- joins `performance-tester-testcontainers-network`, the network of the tester's integration tests (below);
- starts claude-devtools, a web view of Claude Code's session logs, at <http://localhost:3456>.

Each step is allowed to fail without stopping the container: check the log if something can't be reached. To join a network again: `bash .devcontainer/connect-network.sh <network>`.

## Integration tests (Testcontainers)

The tester's integration tests start PostgreSQL and RabbitMQ with Testcontainers (`performance-tester-dotnet/src/PerformanceTester.IntegrationTesting/ContainerManager.cs`), on the network `performance-tester-testcontainers-network`. `DEVCONTAINER=true`, set in `devcontainer.json`, tells `ContainerManager` to connect through each container's IP and internal port (5432, 5672, 15672) instead of the host ports 20000–20002 it uses elsewhere.

The containers are reused between runs and never stopped. To remove them:

```bash
docker rm -f performance-tester-postgres performance-tester-rabbitmq
docker network rm performance-tester-testcontainers-network
```

If the tests can't reach them:

- Check that the devcontainer is on the network (`docker network inspect performance-tester-testcontainers-network`), or join it again: `bash .devcontainer/connect-network.sh performance-tester-testcontainers-network`.
- Check that `echo $DEVCONTAINER` prints `true`.
- On "permission denied" for the Docker socket, read `/tmp/vscr-docker-from-docker.log` (the feature's socket setup); as a last resort, `sudo chmod 666 /var/run/docker-host.sock`.

## Changing the container

A change to the `Dockerfile`, `devcontainer.json`, `.mise.toml`, `install-graalvm.sh` or a script here takes effect after **Dev Containers: Rebuild Container**. Until then, a tool version changed in `.mise.toml` is installed on first use. The versions of what isn't in `.mise.toml` (mise itself, Claude Code, ccstatusline, uv, delta, npm) are `ARG`s and tags in the `Dockerfile`; those of the features and of gh and the Docker CLI are in `devcontainer.json`; claude-devtools' is in `claude-devtools.sh`.
