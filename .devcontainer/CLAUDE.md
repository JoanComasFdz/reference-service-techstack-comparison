## Gotchas

- `postcreate-wrapper.sh` runs once, when the container is created; `poststart-wrapper.sh` runs on every start. Their logs: `/tmp/postcreate.log`, `/tmp/poststart.log`.
- A script change takes effect only after `Dev Containers: Rebuild Container`; test changes that way.
- The container uses the host's Docker through the mounted `/var/run/docker.sock` (not Docker-in-Docker): containers it starts are siblings on the host, and their published ports are not on this container's `localhost`. It reaches PostgreSQL and RabbitMQ by container name once `connect-to-infrastructure-network.sh` has joined the `performance-infra` network.
- The image installs the .NET SDKs and `install-k6.sh` installs k6, so `devcontainer.json` sets `MISE_DISABLE_TOOLS=dotnet,k6`. Bump k6 in both `install-k6.sh` and `.mise.toml`.
