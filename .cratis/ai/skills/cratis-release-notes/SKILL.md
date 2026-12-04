---
name: cratis-release-notes
description: Use when drafting or reviewing Cratis release notes, migration guidance or a release announcement. Not for choosing release intent or preparing the release PR (use cratis-platform-prepare-release-pr).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-release-notes/SKILL.md -->

# Release notes for the person upgrading

An upgrader wants to know whether their application changes, what will break,
and what to do before installing. A feature list and a list of pull request
titles cannot answer that. This skill writes the *communication*, not the
release decision. The repository's release workflow owns version intent,
gates, publication and recovery; drafting never authorizes publishing or
editing a release. If the task also includes release planning, select the
separate `cratis/methodology/governed-releases` profile as needed; that is not
required to draft notes.

## Establish the exact subject

Before writing, identify product, tag or candidate version, previous version,
artifact/package names, supported platforms, and the audience. Inventory
observable changes from the diff, specs, linked issues/PRs, and authoritative
product source at that revision. Confirm whether the publishing workflow uses the PR description as release notes,
then follow the repository's template and pull-request contract. Do not turn
a draft into a claim about shipped behavior.

For each change, ask: who uses this path, what happened before, what happens
now, is action required, and how would they notice? Check changed defaults,
serialization/schema/data migrations, runtime and dependency compatibility,
deploy ordering, deprecations/removals, and upgrade/rollback limits. Report
what was not verified to the requester or in a PR comment; the published note
states only verified facts and never says 'not verified'.

Cratis products move together at their seams: the Chronicle kernel and its
clients, Arc and Chronicle, Components and Arc. When a change touches a
seam, state supported pairings as facts the reader can act on. Which pairings were tested, and against
which branch or commit, is evidence for the PR comment. There is no central
compatibility matrix to defer to, so the release note may be the only place
a reader learns the supported pairings. Where a measurement drove the change,
such as how many deployments hit a failure, give the number; never estimate
one to add weight.

Use a GitHub release note by default. Choose a durable migration guide when upgrades require a sequence or code changes. Choose an announcement when readers need motivation and a demonstration, not a second changelog. Read [channel guidance](references/channel-guidance.md) for the required structure and issue-reference policy.

Read [publish repair](references/publish-repair.md) only when asked to correct published notes or diagnose release-action batching or recovery. Drafting does not authorize either operation.

## Verify before handing over

1. Reconcile every version, affected range, capability and API against the
   release tag or exact candidate and published artifact when available; verify
   each reference and link. A blog post or release summary is a pointer to
   source, not proof that a compatibility issue is resolved.
2. Have a reader of the affected integration check that the instructions are
   actionable. Exercise upgrade commands and compile before/after examples
   with the exact upgrade artifacts when feasible; use `cratis-technical-examples` for
   the example workflow.
3. Recheck the evergreen migration guide after release. Remove 'upcoming',
   prerelease pins and obsolete workaround language only after verifying the
   final tag. Keep historical notes separate from live guidance. For a major
   upgrade guide, preserve the owning site's machine-consumed format:
   Cratis's upgrade picker reads `upgrading/major-versions.md` headings such as
   `### <from> to <to>`, linked at-a-glance rows, `**Title** — released YYYY-MM-DD`
   metadata, and explicit `**You do:**` actions.
   Match an existing published guide, then verify both the page and the picker.
4. Name the checks actually run and the combinations not checked to the
   requester or in a PR comment, never in the published note. Do not imply
   that a green docs build proved an upgrade safe.
