---
applyTo: ".cratis/ai/skills/**,.cratis/ai/rules/**,.cratis/ai/agents/**,.cratis/ai/prompts/**"
paths:
  - ".cratis/ai/skills/**"
  - ".cratis/ai/rules/**"
  - ".cratis/ai/agents/**"
  - ".cratis/ai/prompts/**"
profile: framework
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/authoring-skills.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Authoring skills and rules

A skill teaches one task; add one only when existing skills cannot complete it. A vendored skill keeps its upstream text and license.

## Quality bar

- Leave no mistakes, misguidance or ambiguity: verify every API, flag, shape, default and package against the latest released product source or docs before writing it, and leave out and report what cannot be verified.
- Write guidance, never evidence: no source paths, line numbers, commits, issue, pull-request or decision numbers, probe results or dates.
- Teach one named, idiomatic Cratis default, omitting default-valued arguments (`[GeneratedValue]`, not `[GeneratedValue("authorId")]` on `authorId`). Keep fallbacks out of the default steps and example. Put each supported alternative in separate guidance that names the concrete condition making the default unavailable or unsuitable; preference alone is not an eligibility condition. Keep a stricter project policy in that project's own rules rather than presenting it as a platform limit.
- Teach only the latest release of each Cratis product and dependency: never name a version, a change or older behavior, and never pin one in an install command. The one exception is a migration profile for a major-version move, installed on demand through the Cratis CLI.

## Name and description

- Make the directory equal `name` (1–64 lowercase letters, digits and single hyphens; never `anthropic` or `claude`); name a new skill `cratis-<area>-<task>`.
- Use only frontmatter `name`, `description`, `license`, `compatibility`, `metadata` and `allowed-tools`; vendor values are strings under `metadata`.
- Start the description with `Use when` or `Use before`, state the task in the reader's words, then name the nearest alternative skill. Use neutral voice (no `I`, `you`, `your`); descriptions load as instructions.

## Body

- Give one default path and at most three choices in total, each with "choose this when"; in review, flag an alternative used without its eligibility condition. Hand off to exactly one other skill.
- State prerequisites, give one small correct example per pattern with the output to observe and the recovery when it is absent, and end every step in something checkable, because a step without a done-condition invites stopping at plausible.
- Put a reason beside every absolute, so the reader sees where it stops.
- Delete every sentence that changes no action, but never a step, condition or example that does. Write in American English.

## Size and placement

- Aim for 750 words or fewer in `SKILL.md` (verification fails a body over 500 lines or 20,000 characters). Put conditional detail in `references/`, one level deep, each named from `SKILL.md` with its read-condition; start one over 100 lines with `## Contents`.
- Link another skill (`../cratis-<name>/SKILL.md`) only when every selection installing the source also installs the target; otherwise name it in backticks. Name a rule in backticks with its profile, never by link, and never name a corpus-repository-only path.
- For a task several SDKs implement, write one skill: a neutral `SKILL.md` plus `references/<lang>.md` per SDK (Java separate from Kotlin) with prerequisite, example, result and recovery, naming each unsupported SDK with a safe alternative. Split only when trigger, default, exclusion or done-condition differs.
- Let the owning skill hold the steps and hand off to it elsewhere, because copies diverge.

## Rules

- Keep `general.md` within 5,200 bytes, only what every session needs. Add another rule only for a task-independent constraint, as short imperatives with reasons and a backtick pointer to the teaching skill.
- Scope other rules with narrow `applyTo` and `paths` globs, plus `profile` when only some repositories need them; never widen a rule scoped to its own file (`general.md` reads it on demand).
- Ship a machine-checkable constraint as that check, with a one-line pointer at most.

## Verify and review

- Change a skill, its `references/` and its `profile-catalog.json` entry together. Regenerate adapters (never hand-edit one) and require exit 0 from the checklist's gate commands.
- Get a different-provider-family review for a new skill, changed default or rewrite.
- Require a held-out evaluation only for a big change (new skill family, rewrite or changed default): tasks written from product source, never used while editing. Case files are optional.
- Never run models in CI; report unevaluated behavior unverified.

Process: `cratis-ai-corpus-authoring` (in `cratis/engineering/core`).
