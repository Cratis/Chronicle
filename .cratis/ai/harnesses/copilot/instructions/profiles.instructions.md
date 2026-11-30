---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/profiles.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Profiles

In `.cratis/ai.json`, use the narrowest `profiles` and `languages` that cover the repository. Start with `cratis/application` for a product built on Cratis or `cratis/engineering` for a Cratis library or tool. Use `cratis ai profiles list --all` for other IDs. In `profile-catalog.json`, `availableTargets` lists a profile's skills; `composes` includes other profiles transitively. The selection is a union. A composed profile must match a configured language or be language-agnostic; direct selections and omitted `languages` bypass that filter.

| Rule frontmatter | Profile condition |
|---|---|
| No `profile` | None. |
| `profile: framework` | Selection or composition includes `cratis/engineering` or a child. |
| `profile: application` | Selection or composition includes `cratis/application` or a child. The mixed `cratis/v2/application` profile alone is not a match. |
| `profile: cratis/<id>` | The repository directly selects that ID or a child; composition alone does not count. |

An installed rule must also pass language selection: unscoped or language-neutral `applyTo` is universal; language globs must match a configured language or select documentation through `cratis/documentation` for Markdown. Harnesses use `applyTo` or `paths` to scope loading by file.

Opt into `cratis/codescene` or `cratis/playwright` explicitly. `cratis ai install` registers selected MCP declarations in managed harnesses. Install `cs-mcp` separately for CodeScene and authenticate when required. Pi starts deferred servers through `cratis_enable_mcp`; `mcpServers.<id>.eager: true` starts them with the session. Set `mcpServers.<id>.enabled: false` to opt out. Report missing tools; exploratory browser checks are not substitutes for repository tests.

Change the canonical catalog or asset, not a consumer's managed copy or generated adapter. Keep linked skills reachable in every profile that installs their caller; the full plugin tree does not prove profile reachability.
