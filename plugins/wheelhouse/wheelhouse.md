# Wheelhouse plugin

A Claude Code plugin that connects to Wheelhouse's read-only MCP endpoint (contract:
`engineering/deployment/mcp.md`) and ships a `wheelhouse` skill that maps questions to the eight tools.

## Install

```
/plugin marketplace add wod-platform/wod-platform.wheelhouse
/plugin install wheelhouse@wheelhouse
```

Claude Code asks for two settings at install:

- **Wheelhouse MCP URL** -- the console's `/mcp` address on the tailnet, `https://<wheelhouse-host>/mcp`.
- **Integration key** -- created in the console under Settings -> Integration keys with `catalog:read` and
  `deployments:read`. It is stored in Claude Code's credential store, not in `settings.json`.

## Rotate the key

Create a new key in the console, then run `/plugin`, pick `wheelhouse` and choose configure to enter it. Revoke the
old key in the console.

## Updates

Bump `version` in `.claude-plugin/plugin.json` for every release. Users run `/plugin marketplace update wheelhouse`
or enable auto-update for the marketplace.

## Reach

Works in the Claude Code CLI, the desktop Code tab and IDE extensions on devices that are on the tailnet. The claude.ai
web, mobile and desktop chat connectors run from Anthropic's cloud and cannot reach a tailnet-only host.
