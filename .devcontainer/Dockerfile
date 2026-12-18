# Node.js 26 on Debian 13 (trixie). Built with the repository root as context (devcontainer.json); Dockerfile.dockerignore
# lists the few files it copies. The features in devcontainer.json (zsh, gh, Docker CLI) are added on top of this image.
FROM node:26-trixie

# System packages: clang and zlib1g-dev for .NET Native AOT and GraalVM native-image, pkg-config and libssl-dev for the
# Rust crates, jq / lsof / netcat for the scripts, fzf for the shell. The base image has gcc, make, git, curl and python3.
RUN apt-get update && apt-get install -y --no-install-recommends \
      clang zlib1g-dev pkg-config libssl-dev \
      jq lsof netcat-openbsd fzf dnsutils iputils-ping \
  && apt-get clean && rm -rf /var/lib/apt/lists/*

# npm, uv (for Claude Code's Serena plugin) and delta (git diffs), pinned
RUN npm install -g npm@12.2.3
COPY --from=ghcr.io/astral-sh/uv:0.14.0 /uv /uvx /usr/local/bin/
ARG GIT_DELTA_VERSION=0.23.0
RUN deb="git-delta_${GIT_DELTA_VERSION}_$(dpkg --print-architecture).deb" \
  && curl -fsSLO "https://github.com/dandavison/delta/releases/download/${GIT_DELTA_VERSION}/${deb}" \
  && dpkg -i "$deb" && rm "$deb"

# Docker group GID 1001, the GID of the Docker socket on WSL2 with Docker Desktop
RUN (groupmod -g 1001 docker 2>/dev/null || groupadd -g 1001 docker) && usermod -aG docker node

# Directories node owns: the global npm prefix, the shell history volume, the workspace and the Claude config volume
RUN mkdir -p /usr/local/share/npm-global /commandhistory /workspace /home/node/.claude \
  && touch /commandhistory/.bash_history \
  && chown -R node:node /usr/local/share/npm-global /commandhistory /workspace /home/node/.claude

USER node
WORKDIR /workspace

# mise's shims put every tool of .mise.toml on PATH, for shells, scripts and VS Code extensions alike. The .NET SDKs'
# shared root (where mise installs them) comes first, so the C# extension finds the real dotnet rather than a shim.
ENV NPM_CONFIG_PREFIX=/usr/local/share/npm-global
ENV DOTNET_ROOT=/home/node/.local/share/mise/dotnet-root
ENV PATH=$DOTNET_ROOT:/home/node/.local/share/mise/shims:/home/node/.local/bin:/usr/local/share/npm-global/bin:$PATH

# mise, at the path setup-environment.sh installs it to. Its own version is pinned here: .mise.toml can't pin mise.
ARG MISE_VERSION=2026.11.16
RUN mkdir -p ~/.local/bin \
  && arch=$(dpkg --print-architecture | sed 's/amd64/x64/') \
  && curl -fsSL "https://github.com/jdx/mise/releases/download/v${MISE_VERSION}/mise-v${MISE_VERSION}-linux-${arch}" \
       -o ~/.local/bin/mise \
  && chmod +x ~/.local/bin/mise

# GraalVM JDKs 21 and 25 with native-image, by the repository's own script (it holds their versions).
# Before the .mise.toml layer, so a change to .mise.toml doesn't download them again.
COPY --chown=node:node scripts/common.sh /tmp/repo/scripts/
COPY --chown=node:node scripts/infrastructure/setup/install-graalvm.sh /tmp/repo/scripts/infrastructure/setup/
RUN bash /tmp/repo/scripts/infrastructure/setup/install-graalvm.sh && rm -rf /tmp/repo

# Every tool .mise.toml lists, at its versions. The file is copied as mise's global config, so the tools also
# resolve outside /workspace; inside it, the workspace's .mise.toml applies (a version changed there and not yet
# rebuilt is installed on first use).
COPY --chown=node:node .mise.toml /home/node/.config/mise/config.toml
# The .NET SDKs one at a time: mise installs them all into one root, and in parallel some installs fail.
RUN MISE_JOBS=1 mise install dotnet && mise install && rm -rf ~/.cache/mise

# The Python reference service's packages, into mise's Python
COPY implementations/python/requirements.txt /tmp/requirements.txt
RUN mise exec python -- python -m pip install -q --no-cache-dir -r /tmp/requirements.txt

# Claude Code and its status line, last: they change most often. npm 12 runs no install scripts unless allowed, and
# Claude Code's fetches its native binary.
ARG CLAUDE_CODE_VERSION=2.1.352
ARG CCSTATUSLINE_VERSION=2.2.34
RUN npm install -g --allow-scripts=@anthropic-ai/claude-code \
      "@anthropic-ai/claude-code@${CLAUDE_CODE_VERSION}" "ccstatusline@${CCSTATUSLINE_VERSION}" \
  && npm cache clean --force
COPY --chown=node:node .devcontainer/ccstatusline.settings.json /home/node/.config/ccstatusline/settings.json
