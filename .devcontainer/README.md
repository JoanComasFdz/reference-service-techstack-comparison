# Devcontainer

A development container for this repository: open the folder in VS Code and run **Dev Containers: Reopen in Container**. The workspace is mounted at `/workspace`; the user is `node`, the shell zsh.

## What's inside

The image (`Dockerfile`, Node 26 on Debian 13) has:

- the .NET SDKs 7 to 11, for the .NET services and the performance tester;
- Node, Python 3 with `uv`, the Docker CLI with Compose, `gh`, `delta`, `jq`, `lsof`.

When the container is created, `postcreate-wrapper.sh` installs k6 and Claude Code (with its plugins and status line), pulls the PostgreSQL and RabbitMQ images, and builds the claude-devtools image. Its log is `/tmp/postcreate.log`.

Java, Go, Rust and Bun are not in the image. Install them with mise, inside the container:

```bash
./scripts/infrastructure/setup/setup-environment.sh
```

`MISE_DISABLE_TOOLS=dotnet,k6` (in `devcontainer.json`) makes mise skip what the image already has.

The 19 service ports (8090–8110, as `run-all-tests.sh --help` lists them) are forwarded to your machine. `CONTEXT7_API_KEY` is taken from your machine's environment, if set, for the Context7 plugin.

## Docker

The container uses your machine's Docker through the mounted `/var/run/docker.sock`; it doesn't run its own. Containers it starts run next to it on your machine, so their published ports are on your machine's `localhost`, not the devcontainer's. It reaches them by joining their Docker networks instead. On every start, `poststart-wrapper.sh` (log: `/tmp/poststart.log`):

- joins `performance-infra`, the network of `scripts/infrastructure/docker-compose.yml`, so PostgreSQL and RabbitMQ are `performancetest-postgres:5432` and `performancetest-rabbitmq:5672`. The scripts (`run-all-tests.sh`) switch to these names inside a container; a service you start by hand needs its host variables set to them;
- joins `performance-tester-testcontainers-network`, the network of the tester's integration tests (below);
- starts claude-devtools, a web view of Claude Code's session logs, at <http://localhost:3456>.

Each step is allowed to fail without stopping the container: check the log if something can't be reached.

## Integration tests (Testcontainers)

The tester's integration tests start PostgreSQL and RabbitMQ with Testcontainers (`performance-tester-dotnet/src/PerformanceTester.IntegrationTesting/ContainerManager.cs`), on the network `performance-tester-testcontainers-network`. `DEVCONTAINER=true`, set in the image, `devcontainer.json` and the shell profiles, tells `ContainerManager` to connect through each container's IP and internal port (5432, 5672, 15672) instead of the host ports 20000–20002 it uses elsewhere.

The containers are reused between runs and never stopped. To remove them:

```bash
docker rm -f performance-tester-postgres performance-tester-rabbitmq
docker network rm performance-tester-testcontainers-network
```

If the tests can't reach them:

- Check that the devcontainer is on the network (`docker network inspect performance-tester-testcontainers-network`), or join it again: `bash .devcontainer/connect-to-testcontainers-network.sh`.
- Check that `echo $DEVCONTAINER` prints `true`.
- On "permission denied" for the Docker socket, run `sudo chmod 666 /var/run/docker.sock` (the start script does this; Docker Desktop on Windows needs it).

## Changing the container

A change to the `Dockerfile`, `devcontainer.json` or a script takes effect after **Dev Containers: Rebuild Container**. Keep k6's version the same in `install-k6.sh` and `.mise.toml`.
