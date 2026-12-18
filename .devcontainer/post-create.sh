#!/bin/bash
# Runs once, when the container is created (postCreateCommand), as node in /workspace. Log: /tmp/postcreate.log.
# Only what the image can't hold: the steps that need the host's Docker or the ~/.claude volume, or run after the
# features (common-utils writes ~/.zshrc). A failed step is reported and the others still run.

exec > >(tee -a /tmp/postcreate.log) 2>&1
cd /workspace || exit 1
source .devcontainer/lib.sh

# Images of scripts/infrastructure/docker-compose.yml and of the tester's Testcontainers (ContainerManager.cs)
pull_images() {
    docker compose -f scripts/infrastructure/docker-compose.yml pull || return 1
    grep -oE '"(postgres|rabbitmq):[^"]+"' performance-tester-dotnet/src/PerformanceTester.IntegrationTesting/ContainerManager.cs \
        | tr -d '"' | xargs -rn1 docker pull
}

# The plugins .claude/settings.json enables, into the ~/.claude volume (the settings file itself is unchanged)
install_claude_plugins() {
    jq -r '.enabledPlugins // {} | keys[]' .claude/settings.json | xargs -rn1 claude plugin install --scope project
}

# ccstatusline (installed in the image) as Claude Code's status line, unless another one is set
configure_status_line() {
    local settings="$CLAUDE_CONFIG_DIR/settings.json"
    [[ -f "$settings" ]] || echo '{}' > "$settings"
    jq 'if (.statusLine.command // "ccstatusline") | test("ccstatusline")
        then .statusLine = {"type": "command", "command": "ccstatusline", "padding": 0} else . end' \
        "$settings" > "$settings.tmp" && mv "$settings.tmp" "$settings"
}

# fzf's key bindings (Ctrl-R history search), after oh-my-zsh's in ~/.zshrc
enable_fzf() {
    grep -qF 'fzf --zsh' ~/.zshrc 2>/dev/null || echo 'source <(fzf --zsh)' >> ~/.zshrc
}

step "Marking /workspace as a safe git directory" git config --global --add safe.directory /workspace
step "Enabling fzf in zsh" enable_fzf
step "Installing the Claude Code plugins" install_claude_plugins
step "Configuring the Claude Code status line" configure_status_line
step "Pulling the PostgreSQL and RabbitMQ images" pull_images
step "Building the claude-devtools image" bash .devcontainer/claude-devtools.sh build
finish
