---
name: cratis-engineering-regression-cluster
description: Use when failures recur on the same surface and may share an invariant that needs one owning gate. Not for diagnosing silent partial success (use cratis-engineering-effect-boundaries).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-regression-cluster/SKILL.md -->

# Give a recurring failure class one owning gate

## Contents

- How a cluster works
- When to use it
- Default path
- Capability catalog
- Report
- Pitfalls

## How a cluster works

A **surface** is one screen, endpoint, command, query, workflow, module or rule area. A third distinct failure on that surface is a reason to investigate, not proof of a shared cause.

Name the **failure class** by its violated property. Give it an **owning gate**: one check that finds every member that violates the property, including members added later. Prove the check catches a violation, then fix it. Never make a red check pass by weakening, skipping or deleting it; preserve the guarantee it protects.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

This skill uses no application SDK and has no language-specific references. Use the repository's existing test or analysis tools. Names in examples are illustrative.

## When to use it

| Situation | Do this |
|---|---|
| Fewer than three occurrences on the surface | Fix the instance with a regression specification. |
| Three or more with a shared failure signature | Follow the default path below. |
| Three or more without evidence of a shared signature | Gather the observation that distinguishes the possible causes, narrow the surface, or fix the proven instances separately. |
| Every occurrence is the same defect in one code path (re-reported, or a fix that was lost) | Fix that path once with a specification that fails without the fix. For fixes lost while folding pull requests, restoring commits or re-landing reverted work, use `cratis-engineering-consolidation-guard`. |
| An operation reports success after a partial failure | `cratis-engineering-effect-boundaries`. |
| An incident, outage or failed release needs a review | `cratis-engineering-post-mortem`; it hands a shared cause back here. |
| Review blockers recur inside one change | `cratis-engineering-review-rounds`. |

## Default path

1. **Count distinct failures (read-only).** Start with the current failure even if unfiled. Search issues, commits and relevant pull requests, including their reviews and inline findings, using [history and proof](references/history-and-proof.md). Group records of the same failure, including any that match the current one; record separate recurrences only when the behavior demonstrably failed again. Partition capped queries before drawing a negative conclusion. Done: distinct occurrences with evidence and any search gaps. Only take the fewer-than-three exit after checking all relevant sources; missing evidence means the count is a lower bound, not proof that no cluster exists.
2. **Compare signatures.** For each occurrence record what happened, what was promised, where they first diverged and what should have caught it. Inspect the landed change, not just its title or file list. If the cause is unknown, name competing explanations and an observation that would distinguish them. For example, if the table shows archived shipments, compare the query result with the rendered rows to distinguish filtering failure from stale rendering. Done: the same property fails at the same kind of boundary, or the report names what remains unproven. Narrow the surface or fix instances separately if a common class is not established.
3. **Name the class** as the guarantee the owning gate must enforce: for example, every shipment-list filter changes the rendered rows according to its contract. Check the sentence against the earlier occurrences and that it describes how to recognize the next one.
4. **Choose the earliest reliable executable check** from Gate kinds below. If only judgment can distinguish violations, take the Judgment-only review branch instead of the automated proof and registration steps.
5. **Prove the executable check.** Run it on the broken case before fixing it. Use an isolated historical replay or a planted violation if needed (see Proof options below). Done: a failure for the intended class and member, not setup failure; the check reports coverage and cannot pass on an unexpectedly empty selection.
6. **Register and fix.** Record the class, gate and where it runs in the repository's gate inventory, or use the class in the check name and failure message. Fix the instance and run the check alongside the normal gates. For a CI gate, cover every pull request (including a completed not-applicable result if out of scope) and ask the repository owner about making it required; see `cratis-engineering-ci-gates`. Done: a green run paired with the red evidence, and required-check status verified or reported as unconfirmed.
7. **Close the loop.** Prepare the earlier occurrence links, class and enforcement evidence for the PR review. Post only if the action and target are authorized and the writer owns that update; otherwise hand the links and proposed text to the owning writer. Keep reviewer text out of descriptions published as release notes. Done: the authorized update or the handoff is recorded.

## Capability catalog

### Gate kinds

Earliest first. Write the gate with the tool the repository already runs for that kind.

| Kind | Runs at | Choose when |
|---|---|---|
| Analyzer or type constraint | Build and editor | The class is visible in code structure: a forbidden call, a missing attribute or registration, a wrong type at a boundary. |
| Lint rule | Lint step and editor | The class is a source pattern the repository's linter can match. |
| Specification suite over every member | Specification run | The class is behavior and its members can be listed: every filter, every endpoint, every command. |
| Verification script or CI check | Locally and in CI | The class spans files, configuration, generated output or repository structure. |
| Local hook | Commit or push | Only as an early mirror of a CI check: hooks can be skipped, so the CI check stays the owner. |
| Review checklist entry | Review | Only judgment can catch the class; the report says so. |

Every executable gate:

- Takes its members from where they are defined (registrations, routes, discovered types, files), not from a hand-kept list, so the next member is covered without editing the gate. When a hand-kept list is unavoidable, add a check that fails when a member is missing from it.
- Reports how many subjects it checked and fails when that count is zero or below the expected floor.
- Names the class and the offending member in its failure message.
- Records a reason for every exemption, with a check that fails when the exemption is no longer needed (the `guards-and-fuses` rule, installed with every profile).
- Runs with the repository's normal gates, never as a separate command someone must remember. Where the managed Cratis quality gate runs locally, an override cannot add a gate, so put the check inside what it already runs (build, specification run, lint) or wire the script into CI (see `cratis-engineering-ci-gates`).

### Proof options

| Option | Choose when |
|---|---|
| Current instance | It still reproduces: run the new check before and after the fix. |
| Historical replay | The fix is already present: identify the complete landed change, reverse only the causal fix in an isolated worktree, then restore it; see Replaying the fix in the history and proof reference. |
| Planted violation | History cannot be replayed precisely, or a scanner needs a durable self-test: demonstrate the same boundary failure with a known-bad fixture and show the compliant fixture passes. Label it planted proof, not historical replay. |
| Ratchet | Existing violations cannot all be fixed in scope: record only reviewed debt in a checked-in baseline keyed by stable diagnostic/member identity, not a global total. Discover the whole population, reject new keys and increases per key, and require the baseline to shrink in the same change when violations disappear. Prevent suppression from hiding regressions. Prove the check rejects an addition even when another violation was removed. |

### Judgment-only review

Put the class and a concrete question in the owning review checklist; name who applies it and at what review step. Have the reviewer use it on a known-bad change and a corrected counterpart: record what evidence warrants flagging the first and accepting the second. Review the current correction the same way, then close the loop as above. If the reviewer did not exercise both cases, report the demonstration as pending. No executable red/green result, subject count, automated failure message or required CI gate is implied.

### Registration and communication

| Operation | Choose when |
|---|---|
| Inventory row or named check | Register once where the repository records enforcement; keep judgment-only ownership in the review checklist. |
| Required-check inspection | Use `gh pr checks <pr-url> --required` to see required checks reported on a PR; the repository owner controls the setting. |
| PR comment | The owning writer may use `gh pr comment <pr-url> --body-file <file>` when authorized for that PR. |
| Earlier issue comment | Only when it adds useful disposition and the owning writer is authorized for that issue: `gh issue comment <issue-url> --body-file <file>`. |
| Handoff | Without posting authority or ownership, give the owning writer the exact target URLs and proposed text. |

## Report

State the surface, distinct occurrences and search gaps, class and owner. For automation, give exact runs and outcomes, coverage count, proof type, any baseline debt and required-check status. For judgment, give the checklist location, reviewer and what the demonstration caught or cleared; say it is not automated. Mark missing proof explicitly and record any authorized update or proposed handoff.

## Pitfalls

- **A fourth instance specification.** Copying the third fix's specification for the new symptom covers the symptom, not the class.
- **A prose rule instead of a gate.** Rules nobody enforces were already in place for the earlier instances; text costs context and catches nothing.
- **A class named after the symptom.** If the next instance would not be recognized by the sentence, the class is still too narrow.
- **A gate that never ran red.** Without the failing run, nothing shows it can catch the class.
- **A gate over a hand-kept list.** It covers today's members; the next member is added without being added to the list.
- **A loose surface.** Three unrelated bugs in one large module are not a cluster; narrow the surface until the occurrences share a cause.
- **Counting records.** An issue, its fix and its pull request are one occurrence; counting them separately invents a cluster.
