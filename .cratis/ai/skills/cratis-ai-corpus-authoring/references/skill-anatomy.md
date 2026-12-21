<!-- cratis-ai-managed: skills/cratis-ai-corpus-authoring/references/skill-anatomy.md -->
# From inventory to installed guidance

## Capability inventory

Build rows from the released surface, not from headings in an existing skill. Inventory every public operation, attribute, option, mode, configuration key, join, nested-data form, persistence behavior, diagnostic and test recipe, separately for each SDK. Group rows by the decision a reader makes. In working notes use:

| Reader need | Conventional behavior | Supported alternative and condition | SDK support or boundary | Evidence | Installed destination |
|---|---|---|---|---|---|
| Keep related state current | What updates automatically | When an explicit relationship is required | Filled per SDK | Signature at the release tag and observed result | `SKILL.md` catalog line plus each native reference section |

The example row is a research question, not a claim about an API; replace every cell. Publish the decision and its usable form, never the evidence column. Mark an unknown for verification instead of publishing it as unsupported, and omit and report anything you cannot verify. Every supported row becomes one catalog line in `SKILL.md`, including non-default capabilities that are not part of the default path.

## Main file template

```markdown
---
name: cratis-area-task
description: Use when [request in the reader's words]. Not for [nearest other task] (use [sibling]).
---

# [Complete the task]

[What the mechanism is and the problem it solves.]

Use it when [need]; use [alternative] when [different need].

[Runtime behavior a consumer must know: what happens, when, and what is observable.]

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. Inspect [input]; proceed when [condition].
2. Apply [one change]; expect [result]. If absent, inspect [specific cause].
3. Verify [reader-visible outcome]; stop when [done-condition].

## Capability catalog

- **[Operation]:** [what it does]; use when [condition].
- **[Attribute]:** [what it declares]; use when [condition].
- **[Option]:** [what it changes]; set it only when [condition], otherwise the default applies.
```

Replace every placeholder; directory and name must match. Keep the main file language-neutral: no host-language code, imports, type signatures or per-language bullets, even when only one SDK implements the task. Use the description for selection and the body for rationale and profile-aware handoffs. Give each catalog line what it does and when to choose it, and condition every off-path alternative. Refer to native sections by name ("see Joins in your language reference"), never by link or anchor. Use the routing line verbatim, instead of links or per-language bullets, when the skill has language references; a skill without SDK code omits it.

Link each neutral reference (including `react-<topic>.md`) from the main body with a Markdown link and the condition for reading it, one level deep. Above about 100 lines, open any file with its title, a blank line, then `## Contents` as plain bullets equal to the H2 headings in order (optionally with indented H3 bullets), with no links or anchors.

## Language reference template

Each supported SDK gets `references/<language>.md`; Java and Kotlin are separate. The routing line maps only the languages whose reference ships, and a skill with no language reference has no routing line; the verifier refuses both mismatches. When one grows too long, split it into `references/<language>-<topic>.md` files and link those only from that language's `references/<language>.md`, because the install filter keeps or drops them together. Any other reference name is neutral and ships for every language. Never link a language reference from `SKILL.md` or a neutral reference, because a filtered install may omit it. React has a distinct client task in neutral `react-<topic>.md` references; selecting React also installs the TypeScript references.

```markdown
# [Task] in [SDK]

## Prerequisites
[Package, registration, project shape and input the example needs.]

## Default path
[One minimal native example, including required imports and wiring.]
[Run or invoke it; expect a specific observable change.]

## When the result is absent
[Inspect a concrete signal; tell misconfiguration from unsupported use.]

## Capability catalog
[For each catalog line this SDK supports: need → native form → effect, with a
small example per pattern and how a non-default mode changes behavior.]

## Not supported in this SDK
[Not supported in this SDK: X. Do Y instead.]
```

State each gap in the reference of the SDK that has it, with the safe alternative, never in `SKILL.md`. Two exceptions stay neutral and short in `SKILL.md`: a capability only C# has, and a language with no SDK for the task, stated as its boundary and alternative (for example, a language with no SDK for that product: call the owning service through its HTTP API).

Never translate syntax from another SDK on resemblance alone. Keep migration knowledge in a separately selected migration profile, not in normal guidance. A consumer's installed API takes precedence over a snippet.
