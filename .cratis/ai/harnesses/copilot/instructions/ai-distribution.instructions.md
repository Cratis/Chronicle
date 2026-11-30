---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/ai-distribution.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Shared AI distribution

Author shared corpus changes in `Cratis/AI`. Never copy one consumer's `.cratis/ai` or native assistant folders into another repository. Keep consumer settings, private skills and repository knowledge local. Generalize and remove private facts before proposing shared changes; the engineering audience does not imply confidential distribution. Do not hand-edit installed managed files or generated adapters.

- Use `cratis ai install` or `cratis ai update` for managed installs. The CLI takes the canonical repository's default branch unless `--source` or `CRATIS_AI_SOURCE` selects a local source. `.cratis/ai.manifest.json` records ownership, file hashes and adapter links. Use `cratis ai status` to check drift and `--dry-run` before install, update or uninstall. Update requires `--force` to overwrite modified managed files. Canary changes; roll back using a known-good local source.
- Standalone `@cratis/pi` yields to a managed install. Native marketplaces expose skills, not a managed corpus. `Cratis/AI.Distribution` is a public evaluation channel, not a supported install channel. Update or roll back through the channel that installed the capability.
- `mcp-servers.json` declares launch capabilities, not permission. The installer configures supported harness adapters, preserves unrelated entries, and reports conflicts or unsupported combinations. Uninstall preserves changed owned MCP entries even with `--force`. Set `mcpServers.<id>.enabled: false` in `.cratis/ai.json` to opt out.
- Pi's `cratis-mcp` extension handles Screenplay separately and loads stdio servers for explicitly selected profiles, including `cratis/codescene` and `cratis/playwright`. The CLI may report Screenplay-only registration for Pi; that does not describe the extension's runtime support. Once authorized, call `cratis_enable_mcp` with `server: codescene` or `server: playwright`; tools appear on the next step. For approved startup at session launch, set `mcpServers.<id>.eager: true`. Browser and CodeScene restrictions still apply. Screenplay model roots remain consumer-owned; writes require a reviewed proposal and user authority.
- Audit with status, then check links and hook wiring without running unknown commands. Compare installed paths with the selected source, profiles, languages and harnesses. Report missing, stale, modified and dangling paths separately. Do not remove user-owned or legacy adapters as a side effect of a canary.
- An installed role prompt does not prove delegation. Pi and OpenCode adapters are role prompts; provision a loader separately with approval and verify dispatch, handoff and required isolation on disposable work. Add `cratis/review` for its skills when needed. Report `single-provider` when independent provider review is requested but unavailable.
- When maintaining the compatibility inventory, compare against official published releases and identify affected skills. Report unverifiable, intentional older verification pins and uncovered SDKs separately from current rows.
