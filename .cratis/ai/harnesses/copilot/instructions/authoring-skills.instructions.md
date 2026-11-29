---
applyTo: ".cratis/ai/skills/**,.cratis/ai/rules/**,.cratis/ai/agents/**,.cratis/ai/prompts/**"
paths:
  - ".cratis/ai/skills/**"
  - ".cratis/ai/rules/**"
  - ".cratis/ai/agents/**"
  - ".cratis/ai/prompts/**"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/authoring-skills.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Authoring skills and instructions

## 1. What a skill is

Trigger (when to use / when not) · the how (steps, patterns, one minimal correct example each) · choosing (use X when…, not Y) · pitfalls (with the diagnostic code you'll see) · verification (command + what a pass looks like). Timeless: describe current behavior without saying it is current.

Write for the class of task, not the run the skill came from. Keep that run as evaluation evidence, but strip its repository, file names and one-off examples; a skill fitted to its origin fails on the next task.

A code-breaking prerequisite belongs in one `Requires` line with the version-check command and the fallback. This is a compatibility gate, not a release history. Use American English in authored text.

## 2. Frontmatter and routing

Use portable fields: `name`, `description`, `license`, `compatibility`, `metadata`, `allowed-tools`. Keep extension metadata under `metadata` so other harnesses can load the skill.

- Match `name` to the directory: 1–64 lowercase letters, digits and single hyphens; no edge hyphen or reserved `anthropic`/`claude` words. These constraints keep discovery portable.
- Write only invocation conditions in the description, starting with `Use when…` or `Use before…`. Include concrete words from the user's request so the router can distinguish neighbors. Keep capabilities, outputs, API lists and how-to instructions in the body. Add `Not for…` or a sibling pointer only when it clarifies a real near-miss; an isolated skill may use a positive trigger alone.
- Use neutral imperative or third-person phrasing, not `I`/`you`/`your`; descriptions enter instruction context, where shifting voice obscures who acts. Quoted command text and inline code are not the author's voice.
- Aim for one positive sentence and, where useful, one boundary sentence, normally below 300 characters within the hard 1–1024 limit. No tag-like text, versions or research-process vocabulary: the listing is for routing, not evidence.

An anchored `Use when` or `Use before` lead and neutral voice are required even with `SKILL_AUTHORING_MODE=warn`. A summary followed by a trigger is invalid. Meta-language findings follow that switch; brevity is guidance, not a truncation rule. Structural checks cannot prove semantic routing: review every description against its body and nearest sibling.

For example: `Use when an existing Arc query needs server-side paging. Not for creating a read model.` An isolated skill can say `Use before leaving a GitHub review comment.` Do not replace a capability summary with a disguised summary such as “Use when a skill that builds, validates and publishes artifacts is needed.”

The overlap lint warns when positive trigger token sets have Jaccard similarity (intersection / union) **>= 0.4**, compared before rounding. It lowercases ASCII word tokens, deduplicates them and removes routing boilerplate and common function words. Only the explicit `Use when` (or equivalent) clause counts, stopping at negative routing; empty triggers never match. The warning stays advisory even in strict mode: shared vocabulary is a review signal, not proof of competing scope. Sharpen the trigger and add a sibling pointer rather than padding it with unrelated words.

## 3. Budget and progressive disclosure

Target at most 400 body lines and 16,000 characters; the hard limits remain 500 lines and 20,000 characters. A warning starts above the 16,000-character target, so a body that outgrows it is split before it nears the hard limit; characters only approximate tokens.

Keep decision rules, the core workflow and pre-action traps in `SKILL.md`. Move conditional detail to `references/`, with a direct `Read references/x.md when…` pointer for every file, including assets and scripts. `LICENSE`, `NOTICE` and `verification.json` are exempt as licensing/verifier metadata; existing reasoned asset exceptions fail when stale. Direct pointers prevent partial nested reads from hiding required context. References over 100 lines open with generated `## Contents`; a single fenced example with an early introduction is exempt because it has no sections to navigate. Use forward-slash paths for portability.

## 4. Timeless text

Describe behavior, syntax and diagnostics without dates or relative-time claims. Remove release/probe results, issue/PR/decision numbers, source-line citations, commit hashes, bundled versions and research-only pages; these age without helping the next task. No provenance, contradictions or release-baseline pages, nor verified-source headings in skills. Preserve a diagnostic's identifier, not the investigation history.

Before removing a version, decide what it marks; deleting it blindly turns a true statement into a false one:

- **History** (when something was verified, probed or shipped): remove it.
- **The release that introduced a behavior**: keep it as a `Requires` line naming that release, confirmed in the product's release tags, never the version something happened to be checked at.
- **A behavior that changed, or a defect fixed, in a release**: keep a `Requires` line that also says what older releases do, or remove it only when no supported user can run an older release.

Keep pins in `product-sync.json` and compatibility documentation under `Documentation/`, not repeated prose. Track product-documentation conflicts in the product's issues. A minimum-construct table is useful only when it is short and contains actual code-breaking prerequisites.

## 5. Instruction style

Give one default and the condition for choosing an alternative, rather than an equal-options menu. Put the reason beside an absolute so the agent can recognize its boundary; volume and ALL-CAPS add no evidence. Prefer concrete, checkable directions over vague quality requests. Use the terms in [glossary.md](./glossary.instructions.md); define an unfamiliar term on first use to avoid competing meanings. Prefer a compact term the model already knows (*tracer bullet*, *red/green*, *vertical slice*) to explaining the concept; a new Cratis term is defined once in `glossary.md`.

Give every workflow step an observable done-condition (a file exists, a command passes, a named check returns a value). A step without one invites premature completion: the agent stops when the step looks plausible, not when it is done.

Prune by behavior, not length. For each sentence ask whether deleting it would change what the agent does; if not, it is a no-op and the whole sentence goes, rather than trimming its words. Explanations of what the model already knows are the usual no-ops. Never shorten by cutting steps, conditions or examples that change behavior, and settle disagreements by running the skill or its evaluations, not by argument. Show one minimal correct example per pattern and an exact verification command with the observable pass condition.

## 6. One source of truth

Link the owning rule instead of copying it into skills, agents or prompts; copies diverge on the next edit. A pointer may state when to read that rule, but does not redefine it. Resolve contradictions at their source rather than relying on a harness's precedence behavior.

## 7. MCP tools

Name the server once, then its protocol tool: for example, the `screenplay` MCP server's `propose-ast` tool. Resolve the harness-native invocation name from the connected client's tool listing instead of assuming one naming scheme works in every harness. For servers the corpus does not register, resolve the user's configured alias; a fixed prefix can address the wrong server.

## 8. Deterministic scripts

Put repeatable mechanical operations in `scripts/` when a script can eliminate repeated reasoning. Say explicitly to execute it (or, when needed, read it as reference), with prerequisites, inputs, errors and the pass signal. Handle known errors in the script and preserve the command's exit status; apparent success after an unperformed check is not verification. Keep judgment in prose.

## 9. Evaluations

Give new skills both trigger and output evaluation inputs. Existing unevaluated skills are a shrinking baseline, not permission to exempt new ones. Each evaluation set has 16–20 unique trigger queries: 8–10 positive (`shouldTrigger: true`) and 8–10 negative (`shouldTrigger: false`), plus 3–5 output tasks with 3–5 nonempty assertions each. Make negatives tricky near-misses and name the sibling that should win in their notes; that note quality is review guidance, not a shape check. Compare with-skill outputs to a without-skill baseline to show what the instructions improve.

When changing a description, run trigger evaluations before and after when authorized to spend model usage. Keep results untracked in `.ai-work/skill-evaluations/` and summarize them for reviewers, not in the skill. CI validates inputs without calling models; missing model runs remain explicitly unverified.

## 10. Review checklist

- The description contains only invocation conditions, starts with `Use when` or `Use before`, and distinguishes real near-misses where useful; voice is neutral with no capability summary or meta/history claims.
- Body has headroom; every reference, asset and script is directly named; long references have Contents.
- Text is timeless; no research-only pages or verified-source headings remain.
- Defaults, escape conditions, adjacent reasons, glossary terms and correct examples are clear.
- Every workflow step has an observable done-condition; no sentence fails the no-op test; examples fit the class of task, not the run the skill came from.
- Rules are linked, not duplicated; MCP server and native naming are resolved.
- Mechanical steps use scripts where warranted; verification names the command and pass condition.
- Evaluation inputs cover positive and near-miss routing and baseline output behavior; report any runs not performed.
- Always-on content meets the budget below. Apply the same timelessness and clarity review to rules, agents and prompts.

## 11. Always-on content

Keep `general.md` to facts needed in every session, at most 200 lines. Warn above 24,000 bytes and above 91,000 combined bytes for rules without `paths`; line length alone can hide context bloat. Review globally applied Copilot instructions above 4,000 characters. These budgets leave room for source and task context, rather than promising a token count. The corpus verification caps the rule bytes each harness loads at session start and fails above a cap: displace or demote text to an on-demand skill, or raise the cap in a reviewed change.

Every proposed rule names its enforcement: analyzer-enforceable, CI-enforceable or judgment-shaped. The first two ship as the analyzer, lint or CI check, with at most a one-line pointer in prose; only judgment-shaped rules are written out, because prose does not enforce itself and costs context in every session that loads it.

Use path-scoped rules for file-specific invariants and skills for particular operations. Hooks and CI enforce mechanical constraints; natural-language rules do not replace permission controls.

## Sources

- https://agentskills.io/specification
- https://www.aihero.dev/skills-writing-for-agents
- https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices
- https://github.com/anthropics/skills/blob/main/skills/skill-creator/SKILL.md
- https://code.claude.com/docs/en/memory
- https://learn.chatgpt.com/docs/agent-configuration/agents-md
- https://developers.openai.com/cookbook/examples/skills_in_api
- https://docs.github.com/en/copilot/tutorials/customize-code-review
- https://cursor.com/docs/context/rules
