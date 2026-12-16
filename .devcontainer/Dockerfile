# Node.js 26 LTS on Debian 13 (trixie). Node 20 reached end of life in April 2026.
FROM node:26-trixie

ARG TZ
ENV TZ="$TZ"

# Upgrade npm to latest stable version
RUN npm install -g npm@latest

# Install basic development tools
RUN apt-get update && apt-get install -y --no-install-recommends \
  less \
  git \
  procps \
  sudo \
  fzf \
  zsh \
  man-db \
  unzip \
  gnupg2 \
  gh \
  iproute2 \
  iputils-ping \
  dnsutils \
  jq \
  lsof \
  nano \
  vim \
  netcat-openbsd \
  python3 \
  python3-pip \
  python3-venv \
  curl \
  && apt-get clean && rm -rf /var/lib/apt/lists/*

# Install Docker CLI from official Docker repository (newer than Debian's docker.io)
# This ensures compatibility with recent Docker Desktop versions
RUN install -m 0755 -d /etc/apt/keyrings && \
    curl -fsSL https://download.docker.com/linux/debian/gpg -o /etc/apt/keyrings/docker.asc && \
    chmod a+r /etc/apt/keyrings/docker.asc && \
    echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/debian $(. /etc/os-release && echo "$VERSION_CODENAME") stable" > /etc/apt/sources.list.d/docker.list && \
    apt-get update && \
    apt-get install -y --no-install-recommends docker-ce-cli docker-compose-plugin && \
    apt-get clean && rm -rf /var/lib/apt/lists/*

# Install uv (Python package manager with uvx for running Python tools)
# Using official distroless image for reliability and reproducibility
COPY --from=ghcr.io/astral-sh/uv:latest /uv /uvx /usr/local/bin/

# Install .NET SDKs: one per benchmarked .NET version (implementations/dotnet<v>*); 11 also builds
# performance-tester-dotnet. All go into one /usr/share/dotnet root so one `dotnet` host sees them all. Installed with Microsoft's
# dotnet-install script rather than its apt repository, which is per Debian release; the base image already has
# .NET's native dependencies (ICU, OpenSSL).
ENV DOTNET_ROOT=/usr/share/dotnet
RUN wget https://dot.net/v1/dotnet-install.sh -O /tmp/dotnet-install.sh && \
  for channel in 11.0 10.0 9.0 8.0 7.0; do \
    bash /tmp/dotnet-install.sh --channel "$channel" --install-dir "$DOTNET_ROOT" || exit 1; \
  done && \
  ln -s "$DOTNET_ROOT/dotnet" /usr/bin/dotnet && \
  rm /tmp/dotnet-install.sh

# Ensure default node user has access to /usr/local/share
RUN mkdir -p /usr/local/share/npm-global && \
  chown -R node:node /usr/local/share

ARG USERNAME=node

# Persist bash history.
RUN SNIPPET="export PROMPT_COMMAND='history -a' && export HISTFILE=/commandhistory/.bash_history" \
  && mkdir /commandhistory \
  && touch /commandhistory/.bash_history \
  && chown -R $USERNAME /commandhistory

# Set `DEVCONTAINER` environment variable to help with orientation
ENV DEVCONTAINER=true

# Create workspace and config directories and set permissions
RUN mkdir -p /workspace /home/node/.claude && \
  chown -R node:node /workspace /home/node/.claude

WORKDIR /workspace

ARG GIT_DELTA_VERSION=0.23.0
RUN ARCH=$(dpkg --print-architecture) && \
  wget "https://github.com/dandavison/delta/releases/download/${GIT_DELTA_VERSION}/git-delta_${GIT_DELTA_VERSION}_${ARCH}.deb" && \
  sudo dpkg -i "git-delta_${GIT_DELTA_VERSION}_${ARCH}.deb" && \
  rm "git-delta_${GIT_DELTA_VERSION}_${ARCH}.deb"

# Set up non-root user
USER node

# Install global packages
ENV NPM_CONFIG_PREFIX=/usr/local/share/npm-global
ENV PATH=$PATH:/usr/local/share/npm-global/bin

# Set the default shell to zsh rather than sh
ENV SHELL=/bin/zsh

# Set the default editor and visual
ENV EDITOR=nano
ENV VISUAL=nano

# Default powerline10k theme
ARG ZSH_IN_DOCKER_VERSION=1.2.1
RUN sh -c "$(wget -O- https://github.com/deluan/zsh-in-docker/releases/download/v${ZSH_IN_DOCKER_VERSION}/zsh-in-docker.sh)" -- \
  -p git \
  -p fzf \
  -a 'source <(fzf --zsh)' \
  -a "export PROMPT_COMMAND='history -a' && export HISTFILE=/commandhistory/.bash_history" \
  -x

# Configure sudoers for Docker-in-Docker
USER root
RUN echo "node ALL=(root) NOPASSWD: /usr/bin/pkill *" > /etc/sudoers.d/node-devcontainer && \
  echo "node ALL=(root) NOPASSWD: /bin/chmod 666 /var/run/docker.sock" >> /etc/sudoers.d/node-devcontainer && \
  echo "node ALL=(root) NOPASSWD: /usr/bin/apt-get *" >> /etc/sudoers.d/node-devcontainer && \
  echo "node ALL=(root) NOPASSWD: /usr/bin/snap *" >> /etc/sudoers.d/node-devcontainer && \
  chmod 0440 /etc/sudoers.d/node-devcontainer

# Configure docker group (GID 1001) to match WSL2 Docker Desktop socket ownership
RUN groupmod -g 1001 docker 2>/dev/null || groupadd -g 1001 docker && \
    usermod -aG docker node

USER node
