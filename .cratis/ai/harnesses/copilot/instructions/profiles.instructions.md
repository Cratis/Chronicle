---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/profiles.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Profiles

Select `profiles` and `languages` in `.cratis/ai.json` that cover exactly what the repository writes, because every installed rule and skill costs each session context. Take IDs from `cratis ai profiles list`; never guess them.

- **Base.** `cratis/application` for a product built on Cratis; `cratis/engineering` for a Cratis library or tool. Narrow an application through `languages`, not `cratis/application/<lang>` profiles, which omit the skills for running and diagnosing it.
- **List every language written**, frontend included (`csharp,typescript`), because a composed profile for an unlisted language is dropped silently.
- **Add per tool.** `cratis/stage` to render or run a model, `cratis/studio` to work in Studio through its MCP server, `cratis/direct` to start new work as Cratis Direct stories, `cratis/chronicle/mcp` to inspect a running store, `cratis/screenplay` to model where the selection lacks it. `cratis/modeling/screenplay-stage` installs only modeling, Screenplay authoring and the Stage sandbox; `cratis/stage` adds render; `cratis/screenplay` adds handoff and the extended Screenplay skills. A selected profile is not model-first opt-in. **Only during an upgrade:** the matching `cratis/migrate/<product>-<from>-to-<to>` profile; reinstall without it once the upgrade is merged.
- **Select explicitly.** `cratis/application` composes neither `cratis/arc/typescript` nor `cratis/arc/go`, which a TypeScript or Go backend needs; no profile composes `cratis/codescene`, `cratis/playwright` or `cratis/orchestration`. `cratis/application` composes `cratis/application/python`, which carries the Arc and Chronicle Python skills; `cratis/language/<lang>` alone adds conventions, not SDK skills.

When changing the catalog or rule frontmatter (`cratis-ai-corpus-authoring`, profile `cratis/engineering/core`):

- A composed profile installs only when a configured language or `language-agnostic` matches it; direct selections and omitted `languages` skip that filter.
- Rule `profile: application` or `framework` needs `cratis/application` or `cratis/engineering` (or a child) in the resolved selection, so `cratis/v2/application` alone drops it; `profile: cratis/<id>` needs that ID or a child selected directly. A language `applyTo` also needs that language configured (Markdown: `cratis/documentation`).
