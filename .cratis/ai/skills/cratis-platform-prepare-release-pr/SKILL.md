---
name: cratis-platform-prepare-release-pr
description: Use when a finished change to a Cratis library, tool or AI corpus needs a pull request title, release note and release intent, when a merged change appears unreleased, when a pull request build should publish a prerelease, or for product release rules (Go v0.x labels, a fix for an older major line, Studio, MCP artifacts). Not for implementing changes (use cratis-platform-contribute-change), repairing releases or writing upgrade guides (use cratis-release-notes), or coordinating repositories (use cratis-engineering-release-trains).
---
<!-- cratis-ai-managed: skills/cratis-platform-prepare-release-pr/SKILL.md -->

# Prepare a platform release pull request

## Contents

- How a merge becomes a release
- Default path
- Choosing the label
- Writing the title and note
- Why a merged change has not been released
- Capability catalog
- Authority and hand-off

Release preparation is a repository workflow, not an SDK operation; use the same procedure for every language.

## How a merge becomes a release

Read the repository's Publish workflow before inferring release behavior. The trigger may be a push or a closed pull request, with branch and path filters. Some workflows offer manual dispatch. Inspect checks, aggregation and compatibility gates before the Release step, and artifact and deployment gates after it.

- **Single-PR release:** When the workflow neither aggregates nor sets a positive `release-window`, the action ordinarily uses the triggering merged PR's label to bump the latest stable release and its description for the notes. A later release may contain that merge without including its notes.
- **Windowed batching:** A positive `release-window` collects PRs merged into the default branch along first-parent history since the latest stable release tag, up to the run's target. A PR can enter the batch without triggering its own run. Dependabot, `no-release` and net-reverted PRs are omitted from the notes and bump; an unlabeled PR stays with a warning. The highest pending bump wins. Once the oldest included merge reaches the window, the next eligible scheduled or merge run can release the batch. See the catalog for hotfix and manual alternatives.
- **Repository-managed aggregation:** A workflow can collect pending PRs and pass a computed version and notes without a `release-window`. Use the [product release checks](references/product-release-checks.md) for Studio's aggregation and hold, Go root-module workflows, and product-specific publication evidence.

The Release action's main step decides whether to publish and what to publish. Its success-only post step attempts to create `Release <tag>` from that decision; the workflow builds or publishes artifacts separately. The post step strips HTML comments from the notes, requests GitHub-generated notes if empty, and attempts eligible issue closures after release creation. Later PR edits do not update a published release.

## Default path

1. Identify the actual Publish trigger, filters, release mode, label inputs and gates. Compare the diff against the current target branch (for example, `git diff --stat origin/main...HEAD`). Confirm how the diff can reach Publish; if a releasable change cannot start or join a release, report the mismatch instead of hiding it with `no-release`.
2. Name the consumer and observable impact: a public API, wire or persisted shape, event schema, CLI behavior, generated code, MCP tool, runtime default, or installed AI guidance or hooks.
3. Choose exactly one intent label (see Choosing the label).
4. Draft the title and write the note to `pr-body.md` in the git-ignored `.ai-work` folder (see Writing the title and note).
5. Check the exact body and label from the repository root: `node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file <body-file> --label <label> --strict`. Only exit `0` passes. Review the title separately; the checker does not validate it.
6. Hand off the title, note, label rationale and check result (see Authority and hand-off).

Illustrative `patch` PR titled “Reject requests without a destination”:

```markdown
## Fixed

- Requests without a destination now return a validation error instead of appearing to succeed.
```

## Choosing the label

Choose by what a consumer observes after upgrading, not by which folder changed.

| Label | The consumer, after upgrading... |
| --- | --- |
| `major` | must change something. Examples: a removed or renamed public type or member, a changed wire, persisted or event shape, a changed result, a removed CLI option. Exception: the v0.x Go modules (Fundamentals.Go, Arc.Go and Chronicle.Go) use `minor` for a breaking API change |
| `minor` | can adopt something new, and nothing existing changes. In the v0.x Go modules (Fundamentals.Go, Arc.Go and Chronicle.Go) it also covers a breaking API change, which the note must describe |
| `patch` | gets a fix or an internal change, with identical contracts |
| `no-release` | cannot observe any change. Examples: documentation, CI, repository automation, specs and tests, tooling that ships no artifact |

- The PR policy rejects missing or conflicting intent (including `no-release` beside a bump). `no-release` still requires all required checks. Ask when the consumer impact is unclear rather than burning a version.
- `major` requires explicit human approval of the release and a human merge. The action applies a label's bump to the highest stable GitHub release. With no stable release, it uses the highest version tag, else `0.0.0`; if the lookup fails, it uses `0.0.0`. In automatic releases, `no-release` leaves out that PR's own bump and notes, but its merge can still publish other pending PRs. For the Go modules (v0.x labels, major ceiling, nested modules) or a fix for an older major line, such as Components 3, see the [product release checks](references/product-release-checks.md).
- AI corpus: use `patch` for corrections, `minor` for new guidance, and `no-release` for tests, evaluations or CI that do not ship. For hooks, tell consumers to run `cratis ai update`.
- Dependabot is exempt from the hosted policy check and omitted from action-driven release notes and bumps; use `no-release` for non-shipping maintenance.

## Writing the title and note

Title the PR with the change a consumer can recognize at a glance. Use a short, specific action phrase and follow the repository's title convention if it has one. For automatic releases, the title does not set release intent; the workflow takes it from labels or explicit inputs. A Fundamentals.Go nested-module release PR is the exception (see the [product release checks](references/product-release-checks.md)). Never add a CI skip token to a PR title: it can carry into the merge commit and suppress verification on `main`.

Write what changed for the upgrader, not how the change was built. The full body contract is in `cratis-commits-and-pull-requests`.

- **Shape.** Start with an optional summary, then use the standard sections of the pull request contract in `cratis-commits-and-pull-requests`.
- **Bullets.** Write one bullet per change a consumer can see. Say what they can now do or what now happens. Under `major`, every `Changed` or `Removed` bullet also says what to do instead.
- **Issue references.** Once the release is created, the action attempts to close eligible open issues referenced outside inline code, fenced code and HTML comments. Closure failures do not fail the release. Follow the contract's issue-reference and keyword rules.
- **Links.** Use absolute `https://` links; relative links break on the release page. Anchors and `mailto:` links are fine.
- **Never in the body.** Test plans, verification results, reviewer notes, delivery instructions, authorship, agent transcripts and leftover template placeholders. The policy check rejects them. The one exception is the trailing `agent-trace` marker where the repository requires it (see `cratis-commits-and-pull-requests`).
- **Windowed batching.** When the action merges multiple bodies, unknown `##` headings are dropped and standard sections keep bullets, continuations and `###` subheadings. Put every change in a standard section.
- **Strictness depends on the label.** The policy check validates the body strictly once the pull request carries `major`, `minor` or `patch`. Before that, and under `no-release`, problems are warnings. The local checker still fails a `no-release` body on them, except for a missing change list.

## Why a merged change has not been released

1. **Find the eligible run.** Check the trigger and filters for the merge, then any subsequent aggregate or recheck run. No run, a skipped job, a deferred check and a compatibility hold are different outcomes. If Release ran, read its decision in the **Release** table or main-step log, then check the post-step log and publish jobs for their outcomes.
2. **Verify coverage independently.** Find the actual published release/tag and check whether it contains the merge (`git merge-base --is-ancestor <merge-sha> <published-tag>` with current tags). Check the diff if the change may have been reverted or excluded from the build. Verify the matching artifact in its destination registry, and deployment/smoke when the claim is about production. A green run, `reason=release`, tag ancestry and a PR's presence in release notes each answer different questions; none alone proves a consumer can use the change.
3. **Diagnose the reason.** In single-PR mode a skipped trigger or `no-label` can omit the PR's own notes and bump; do not declare the code lost without checking later releases. In an aggregate flow, look for it in the pending range or later coverage. If a release should exist and the evidence shows a failure, use `cratis-release-notes`.

For a positive `release-window`, check **Pull requests** and the main-step log. Read **Explanation** when present; only the window-wait explanation gives the oldest pending merge and window expiry in UTC. If it is absent, use the log and pending list; derive the expiry from the oldest included merge's timestamp and the configured window when needed. Check the next eligible run after expiry, allowing for delayed or skipped schedules. `nothing-pending` means the collector found no eligible PRs in the range, not that this particular change shipped. If waiting is unacceptable and the workflow supports a manual batch, request authorization only after reviewing the entire set, including explicit human approval for any `major`. Do not change the window, relabel other PRs or dispatch just to clear the queue.

A label-derived decision checks for an existing release at its target before selecting a bump; batching can also find no pending PRs on rerun. A real explicit `version` bypasses that decision-time guard, so do not assume reruns leave artifacts untouched. The post step separately checks for duplicate releases or a tag claimed by another target.

## Capability catalog

### Release intent labels

- `major`: breaking consumer change; requires explicit human approval and a human merge. The v0.x Go modules use `minor` instead.
- `minor`: backward-compatible addition; use for new opt-in capabilities. In the v0.x Go modules, also a breaking API change, described in the note.
- `patch`: compatible fix or improvement; use when existing contracts stay intact.
- `no-release`: in automatic releases, no version or notes for this PR, even if its merge is an ancestor of a later release.
- `hotfix`: in windowed batching, add beside a bump to skip the wait for the entire pending set; a pending `major` gives `error` on the hotfix's merge run and `batched` on other non-manual runs.

### Note body

- `## Summary` or one lead paragraph: optional overview for a cohesive change; combined into `## Summary` when the action merges multiple bodies.
- `## Added`: new capabilities consumers can use.
- `## Changed`: altered behavior or contracts, with migration guidance for breaking changes.
- `## Fixed`: corrected behavior consumers can observe.
- `## Removed`: eliminated behavior or APIs, with replacements for breaking changes.
- `## Security`: security-relevant fixes or changes consumers need to understand.
- `## Deprecated`: capabilities still available but discouraged; explain the replacement.
- `###` subheadings: group bullets within a standard section; kept when merging bodies.
- `(#n)`: eligible same-repository reference outside inline or fenced code and HTML comments; after creating the release, the action comments and closes best-effort, skipping closed issues and PRs.
- HTML comments: authoring-only content; stripped before publication.
- Link reference definitions (`[label]: url`): reusable URL labels; when merging bodies, the first definition for each label wins.
- Empty published body: GitHub generates notes.
- Windowed note merge: one included PR supplies its body; for several, the action combines standard sections after filtering revert chains. If there is no standard section content, the decision is `error`.

### Release step inputs

- `version`: leave unset for label-derived decisions; supply a real semantic version only for an intentional override or workflow-managed aggregation. On `workflow_dispatch`, empty or `0.0.0` with a positive window bypasses the wait for an eligible batch; outside batching, `0.0.0` selects no release.
- `release-notes`: override the body only with an explicit version; omit for GitHub-generated notes.
- `release-window`: positive minutes from the oldest pending merge, for repositories that want action-managed batching.
- `hotfix-labels`: comma-separated aliases for urgency, when customizing window bypass labels.
- `major-labels`: comma-separated aliases for a breaking bump, when using custom labels.
- `minor-labels`: comma-separated aliases for a compatible addition, when using custom labels.
- `patch-labels`: comma-separated aliases for a compatible fix, when using custom labels.
- `no-release-labels`: comma-separated aliases for omitting a PR, when using custom labels. Align the policy with any custom intent names; the standard local checker recognizes the conventional four.
- `tag-prefix`: text prefixed to the version; set for repositories with nonstandard tag naming.
- `close-resolved-issues`: set `false` to opt out of automatic closure; otherwise grant `issues: write` to enable it.
- `github-token`: supply a different token only when the workflow token cannot perform the authorized GitHub API calls.
- `defer-release`: set `true` so the post step creates nothing; pass the `release-decision` output unchanged to `Cratis/release-action/finalize`.

### Release step outputs

- `should-publish`: requested publish decision; use to gate artifact jobs alongside the workflow's other checks.
- `version`: selected semantic version; use to name artifacts.
- `tag`: selected prefixed tag; use to look up the actual release and its commit.
- `previous-version`: predecessor when one was used to calculate the version; otherwise empty.
- `prerelease`: marks PR artifacts that do not create a GitHub release, or a forced prerelease that requests a GitHub prerelease.
- `isolated-for-pull-request`: marks a prerelease unique to a PR rather than shared on a named channel.
- `pull-requests`: comma-separated included PR numbers in a batch decision; empty for no pending work and absent in single-PR mode.
- `reason`: decision code; interpret with the logs and evidence below, not as proof of publication.
- `released-version`, `released-tag`: for `already-released`, the published release at this commit; resume failed publishers at that version.
- `release-decision`: set only with `defer-release`; the payload for the finalize action.

### Decision reasons

- `release`: stable version selected; verify the post step, tag and artifacts.
- `prerelease`: prerelease selected; verify the workflow's artifacts and, for explicit versions, its GitHub prerelease.
- `no-pull-request`: no PR found; check trigger and commit association when a release was expected.
- `not-merged`: a PR closed without merging; no release expected.
- `no-label`: no single-PR bump or no bump in the batch; check labels, pending work and later coverage.
- `no-release`: the single PR opted out; no bump or notes expected from that PR.
- `dependabot`: the action skipped the bot PR; no bump or notes expected from it.
- `already-released`: a label-derived decision found a release at its target; resume failed publishers at `released-version` and verify each registry; fail verification when it is empty.
- `no-prerelease-version`: no qualifying prerelease branch or draft; nothing to publish for the PR.
- `placeholder-version`: an explicit `0.0.0` outside batching; no release selected.
- `batched`: window not elapsed or a pending `major` prevents hotfix bypass; inspect pending PRs and the log.
- `nothing-pending`: no included PRs in the examined range; verify coverage separately.
- `error`: decision failed, for example conflicting intent, a hotfix merge blocked by a pending major, or missing standard sections in a multi-PR batch. Read the main-step error before proposing recovery.

The step summary mirrors the decision and can also show **Create release**, **Pull requests**, and an optional **Explanation**. These describe intent, not completion.

### Pull request prereleases

These apply only in repositories whose pull request workflow also runs the Release step.

- Version-named head or base branch: selects the base, with head taking precedence. A plain version selects `<version>-pr<number>.<short sha>` (isolated); a channel like `alpha` selects `<version>-alpha.<short sha>` (shared).
- Draft on ordinary branches: selects `<latest>-pr<number>.<short sha>` for isolated testing.
- Non-draft on ordinary branches: no prerelease version selected.

### Windowed release setup

Only when changing cadence, add a schedule so batches can publish without another merge, and share a concurrency group across triggers with `queue: max` rather than canceling in-progress releases. If the collector cannot reach the latest stable tag along first-parent history, or there is no tag and the history exceeds 250 commits, it warns and falls back to single-PR behavior; inspect the log before treating an absent batch list as empty.

### Checks

- Local checker: `cratis-check-pr.mjs`.
  - `--body-file <path>`: the body to check.
  - `--label <name>`: proposed labels, repeated or comma-separated.
  - `--pr <number>`: check an existing pull request.
  - `--add-label <name>` and `--remove-label <name>`: model a label edit.
  - `--base <branch>`: a target other than the default branch.
  - `--repo <owner/name>`: check against another repository.
  - `--strict`: warnings fail too.
  - Exit codes: `0` pass, `1` invalid, `3` unchecked (the policy rules could not be loaded).
  - It refuses a Cratis repository that has no pull request policy caller workflow.
- Pull request guard hook: runs the same checker before `gh pr create` and `gh pr edit`, and blocks a failing body or label. Write the body file in one command, then pass `--body-file` and literal `--label` values in a separate one; inline `--body` is blocked.
- Pull request policy check: verifies release intent and the note on the pull request. On pull requests into `main` it fails when there is no intent label, more than one bump label, or `no-release` beside a bump label. Dependabot pull requests pass.
- Release-note drift check (part of the policy check, warnings only): flags bullets naming code the diff no longer touches, a version the diff only removes, an unpublished registry claim, and a base merge that changed the diff. `--strict` fails on these locally.
- Go major-release policy check: enforces the root-module ceiling described in the [product release checks](references/product-release-checks.md).

## Authority and hand-off

- Preparing a note or a label does not authorize a push, label edit, merge, workflow dispatch or release. Propose those actions unless the request covers them.
- Hand back the title, body, consumer impact, label and rationale, and checker exit status. For diagnosis, report separately the run decision, pending or covered range, artifact evidence, and production state if applicable.
- Leave a `major` for explicit human approval and a human merge.
- For a failed Publish run, a release with the wrong notes, or a calculated tag already claimed by another commit, use `cratis-release-notes`.
- After a hook change, remind installed consumers to run `cratis ai update`.
