## Gotchas

- `post-create.sh` runs once, when the container is created; `post-start.sh` runs on every start. Their logs: `/tmp/postcreate.log`, `/tmp/poststart.log`.
- The image installs the toolchains from `.mise.toml` and `install-graalvm.sh` (copied in through `Dockerfile.dockerignore`): pin versions there, not in the `Dockerfile`. A new file the `Dockerfile` copies needs a line in `Dockerfile.dockerignore`.
- The features in `devcontainer.json` are installed after the `Dockerfile`'s steps: the `Dockerfile` can't use zsh, `gh` or the Docker CLI, and changes to `~/.zshrc` go in `post-create.sh`.
- A change here takes effect only after `Dev Containers: Rebuild Container`; test changes that way.
- The container uses the host's Docker (`docker-outside-of-docker`, not Docker-in-Docker): containers it starts are siblings on the host, and their published ports are not on this container's `localhost`. It reaches PostgreSQL and RabbitMQ by container name once `post-start.sh` has joined the `performance-infra` network.
