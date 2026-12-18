# Testcontainers in the devcontainer

The performance tester's integration tests start PostgreSQL and RabbitMQ with Testcontainers (`performance-tester-dotnet/src/PerformanceTester.IntegrationTesting/ContainerManager.cs`). The devcontainer uses the host's Docker through the mounted `/var/run/docker.sock` (see `devcontainer.json`), so those containers run on the host next to the devcontainer, not inside it. Their published ports are on the host's `localhost`, which the devcontainer can't reach.

## How the tests reach the containers

- `ContainerManager` puts the test containers on the Docker network `performance-tester-testcontainers-network` (it creates the network if it is missing).
- On every start, `poststart-wrapper.sh` runs `connect-to-testcontainers-network.sh`, which joins the devcontainer to that network (creating it if needed).
- `DEVCONTAINER=true` (set in `devcontainer.json`, the `Dockerfile` and, by `postcreate-wrapper.sh`, in `~/.bashrc` and `~/.zshrc`) tells `ContainerManager` to connect through each container's IP and internal port (PostgreSQL 5432, RabbitMQ 5672, management 15672). Without it, it uses the host-mapped ports 20000, 20001 and 20002 on `localhost`.

The containers are reused between test runs and never stopped. To remove them:

```bash
docker rm -f performance-tester-postgres performance-tester-rabbitmq
docker network rm performance-tester-testcontainers-network
```

## When tests can't reach the containers

- Check the devcontainer is on the network: `docker network inspect performance-tester-testcontainers-network`. The network step is non-fatal, so a failure only shows in `/tmp/poststart.log`; rerun `bash .devcontainer/connect-to-testcontainers-network.sh`.
- Check `echo $DEVCONTAINER` prints `true`.
- "Permission denied" on the Docker socket: `poststart-wrapper.sh` runs `sudo chmod 666 /var/run/docker.sock`; run it again, or check the socket is mounted.
