---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/cratis-folder-is-configuration.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# `.cratis/` is configuration

- Keep only tool settings, manifests and the installed AI corpus here, because tools own and rewrite this folder. Source, generated code, docs, tests, migrations and artifacts go in project-owned folders; plans, handoffs and scratch go in `.ai-work/`. If a request names `.cratis/` for a deliverable, use the project location and say so.
- Reuse the configured or existing Screenplay model root; otherwise put a new model in a root `Screenplay/` folder, the Screenplay MCP server's default. Every `.play` file under a root compiles together, so keep unrelated models out. Read a legacy model in `.cratis/screenplay/` in place; offer to relocate it before changing it and never move it unasked (`cratis-screenplay-onboard-workspace` where installed).
- Keep environment and connection descriptors apart from models. `.cratis/environments/<name>.yaml` is committed and holds plain values and encrypted or referenced secrets, never a plaintext secret. `.cratis/local/` is per-user state, such as the environment `cratis env select` chooses: never commit it or copy it into shared configuration (`cratis-platform-configure-environment`, profile `cratis/application`).
