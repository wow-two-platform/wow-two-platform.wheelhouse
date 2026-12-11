---
name: wheelhouse
description: Answer questions about WoD product deployments, servers, deployment targets, fleet vitals or Wheelhouse health by reading the Wheelhouse MCP tools. Use when the user asks what is deployed where, whether a target is ready, how the fleet is doing, or whether Wheelhouse itself is healthy.
---

# Wheelhouse

Read-only view of the Wheelhouse control plane through the `wheelhouse` MCP server.

- Products and their environments, repositories, release sources: `list_projects`.
- Registered servers, addresses, providers, regions: `list_servers`.
- Target IDs and their product, server, environment, sites: `list_targets`. Take every target ID from here; never guess one.
- Recent deployment outcomes: `list_deployments`.
- Current release and reconciliation state of one target: `get_deployment_state` (target from `list_targets`).
- Read-only readiness checks of one target: `check_target` (target from `list_targets`).
- Host and container vitals across the fleet: `get_vitals`.
- Wheelhouse database readiness, build version, rehearsal-rig flag: `get_health`.

Rules:

- A queued or observed state is not a successful deployment. Report success only when `list_deployments` shows a finished successful outcome.
- A failed call returns `{code, message, retryable}`. Retry once only when `retryable` is true (`OperationTimeout`, `ExternalUnavailable`); do not retry `Validation`, `NotFound`, `Conflict` or `Unexpected`.
- A JSON-RPC error on a tool call usually means the key lacks that tool's scope (`catalog:read` for `list_projects`, `deployments:read` for the rest).
- The MCP is read-only. Deploys, promotions, reconciles, secrets and inventory edits happen in the console; say so instead of attempting them.
- Never ask for, print or store the integration key.
