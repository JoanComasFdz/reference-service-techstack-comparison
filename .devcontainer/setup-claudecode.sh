#!/bin/bash

# Setup script for Claude Code configuration
# - Installs Claude Code CLI
# - Pre-caches plugin dependencies (Context7, Serena)
# - Installs Superpowers plugin
# - Configures ccstatusline

set -e  # Exit on error

CLAUDE_DIR="/home/node/.claude"
PLUGINS_DIR="$CLAUDE_DIR/plugins"
SUPERPOWERS_DIR="$PLUGINS_DIR/superpowers"
CCSTATUSLINE_CONFIG_DIR="/home/node/.config/ccstatusline"

echo "========================================="
echo "Setting up Claude Code..."
echo "========================================="

# =========================================
# 0. Install Claude Code CLI
# =========================================
echo ""
echo "Checking Claude Code installation..."

# Get the Claude Code version from build arg or default to latest
CLAUDE_CODE_VERSION="${CLAUDE_CODE_VERSION:-latest}"

# Check if Claude Code is already installed
if command -v claude &> /dev/null; then
    INSTALLED_VERSION=$(claude --version 2>/dev/null | head -1 || echo "unknown")
    echo "  ✓ Claude Code already installed ($INSTALLED_VERSION)"
else
    echo "  → Installing Claude Code CLI (version: $CLAUDE_CODE_VERSION)..."
    npm install -g "@anthropic-ai/claude-code@${CLAUDE_CODE_VERSION}"

    if [ $? -eq 0 ]; then
        echo "  ✓ Claude Code installed successfully!"
    else
        echo "  ✗ Failed to install Claude Code"
        echo "    You can install manually with: npm install -g @anthropic-ai/claude-code"
        exit 1
    fi
fi

# =========================================
# 0.1. Pre-install Plugin Dependencies
# =========================================
echo ""
echo "Pre-installing plugin dependencies..."

# Note: Context7 and Serena are installed as plugins via the official marketplace
# Pre-cache Serena dependencies (Python-based with uvx) for faster first-run
echo "  → Pre-caching Serena plugin dependencies..."
uvx --from git+https://github.com/oraios/serena serena --help >/dev/null 2>&1 || true
if [ $? -eq 0 ]; then
    echo "  ✓ Serena plugin dependencies cached"
else
    echo "  ⚠ Failed to pre-cache Serena (will be installed on first use)"
fi

# =========================================
# 1. Install Superpowers Plugin
# =========================================
echo ""
echo "Setting up Claude Code Superpowers plugin..."

# Create plugins directory if it doesn't exist
mkdir -p "$PLUGINS_DIR"

# Check if already installed
if [ -d "$SUPERPOWERS_DIR" ]; then
    echo "✓ Superpowers plugin already installed"
    # Update it
    cd "$SUPERPOWERS_DIR" && git pull --quiet 2>/dev/null || echo "  (could not update, but plugin is installed)"
else
    echo "Installing Superpowers plugin..."
    # Clone the plugin repository
    git clone --quiet https://github.com/obra/superpowers.git "$SUPERPOWERS_DIR" 2>/dev/null

    if [ $? -eq 0 ]; then
        echo "✓ Superpowers plugin installed successfully!"
        echo "  Skills and commands are now available in Claude Code"
    else
        echo "✗ Failed to install Superpowers plugin"
        echo "  You can install manually with:"
        echo "    /plugin marketplace add obra/superpowers-marketplace"
        echo "    /plugin install superpowers@superpowers-marketplace"
    fi
fi

# =========================================
# 2. MCP Servers (via Plugins)
# =========================================
echo ""
echo "MCP servers configuration..."
echo "  ℹ Context7 and Serena are available as plugins from the official marketplace"
echo "  ℹ Plugins are configured in settings.json and auto-installed on first use"

# =========================================
# Fix installMethod detection issue
# =========================================
# Claude Code's detection logic doesn't recognize custom NPM_CONFIG_PREFIX paths
# This causes installMethod to be set to "unknown" on first run
# We fix it post-initialization since the runtime detection works correctly
if [ -f "$CLAUDE_DIR/.claude.json" ]; then
    CURRENT_METHOD=$(jq -r '.installMethod // "missing"' "$CLAUDE_DIR/.claude.json" 2>/dev/null)
    if [ "$CURRENT_METHOD" = "unknown" ] || [ "$CURRENT_METHOD" = "missing" ]; then
        echo ""
        echo "Fixing installMethod detection..."
        jq '.installMethod = "npm-global"' "$CLAUDE_DIR/.claude.json" > "$CLAUDE_DIR/.claude.json.tmp" 2>/dev/null
        mv "$CLAUDE_DIR/.claude.json.tmp" "$CLAUDE_DIR/.claude.json"
        echo "  ✓ Set installMethod to npm-global (workaround for custom npm prefix)"
    fi
fi

# =========================================
# Configure ccstatusline
# =========================================
echo ""
echo "Configuring ccstatusline..."

# Create ccstatusline config directory
mkdir -p "$CCSTATUSLINE_CONFIG_DIR"

# Copy pre-configured settings if they exist
if [ -f "/workspace/.devcontainer/ccstatusline.settings.json" ]; then
    cp "/workspace/.devcontainer/ccstatusline.settings.json" "$CCSTATUSLINE_CONFIG_DIR/settings.json"
    echo "  ✓ Copied ccstatusline configuration"
else
    echo "  ⚠ ccstatusline config not found at /workspace/.devcontainer/ccstatusline.settings.json"
fi

# Add statusLine setting to Claude Code config
if [ -f "$CLAUDE_DIR/.claude.json" ]; then
    # Check if statusLine setting already exists
    HAS_STATUSLINE=$(jq 'has("statusLine")' "$CLAUDE_DIR/.claude.json" 2>/dev/null)
    if [ "$HAS_STATUSLINE" = "false" ]; then
        echo "  → Adding statusLine configuration to Claude Code..."
        jq '.statusLine = "npx ccstatusline@latest"' "$CLAUDE_DIR/.claude.json" > "$CLAUDE_DIR/.claude.json.tmp" 2>/dev/null
        mv "$CLAUDE_DIR/.claude.json.tmp" "$CLAUDE_DIR/.claude.json"
        echo "  ✓ ccstatusline enabled in Claude Code"
    else
        echo "  ✓ statusLine already configured in Claude Code"
    fi
else
    echo "  ℹ Claude config doesn't exist yet (will be created on first run)"
    echo "    statusLine will be configured in settings.json instead"
fi

# Add statusLine to settings.json with correct object format
# This works even on fresh installs before .claude.json exists
if [ -f "$CLAUDE_DIR/settings.json" ]; then
    HAS_STATUSLINE_SETTINGS=$(jq 'has("statusLine")' "$CLAUDE_DIR/settings.json" 2>/dev/null)
    if [ "$HAS_STATUSLINE_SETTINGS" = "false" ]; then
        echo "  → Adding statusLine to settings.json with object format..."
        jq '.statusLine = {"type": "command", "command": "npx ccstatusline@latest", "padding": 0}' "$CLAUDE_DIR/settings.json" > "$CLAUDE_DIR/settings.json.tmp" 2>/dev/null
        mv "$CLAUDE_DIR/settings.json.tmp" "$CLAUDE_DIR/settings.json"
        echo "  ✓ statusLine added to settings.json"
    else
        echo "  ✓ statusLine already configured in settings.json"
    fi
else
    # Create settings.json with statusLine on fresh install
    echo "  → Creating settings.json with statusLine configuration..."
    echo '{"statusLine": {"type": "command", "command": "npx ccstatusline@latest", "padding": 0}}' | jq '.' > "$CLAUDE_DIR/settings.json" 2>/dev/null
    echo "  ✓ settings.json created with statusLine"
fi

# Set proper ownership for ccstatusline config
chown -R node:node "$CCSTATUSLINE_CONFIG_DIR" 2>/dev/null || true

# =========================================
# Set proper ownership
# =========================================
chown -R node:node "$CLAUDE_DIR" 2>/dev/null || true

echo ""
echo "========================================="
echo "✓ Claude Code setup complete!"
echo "========================================="
echo ""
