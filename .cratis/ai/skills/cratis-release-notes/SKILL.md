---
name: cratis-release-notes
description: Use when drafting or reviewing Cratis release notes, a migration or major-version upgrade guide or a release announcement, or when repairing a published release or recovering a failed Publish run. Not for choosing the release label or preparing the release pull request (use cratis-platform-prepare-release-pr).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-release-notes/SKILL.md -->

# Release notes for the person upgrading

## Contents

- What a release note is
- Choose the channel
- Default path
- Capability catalog
- Verify before handing over

## What a release note is

An upgrader wants to know whether their application changes, what breaks and what to do before installing. A feature list or a list of pull request titles cannot answer that. This skill writes the communication, not the release decision: the repository's release workflow owns version intent, gates, publication and recovery, so drafting never authorizes publishing, editing a release or closing issues.

In a Cratis repository that uses `cratis/release-action`, start with the pull request description, not a separate note. Check the actual Publish workflow: a repository can supply its own body or take a different release path.

- **GitHub release.** The action creates `Release <tag>` with the chosen body, stripping closed HTML comments. If nothing remains, GitHub generates notes. A pull request prerelease can publish artifacts but does not create a GitHub release.
- **Issue closing.** On release creation the action attempts to close same-repository issues marked `(#n)` in the published text, but only when authorized. For PR-derived notes it requires that reference both in the description being used and in a verified merge-time description. An edit at or after merge makes that PR's closure authorization unverifiable, even if its corrected text is published. Already-closed issues and PR numbers are untouched; a refused close only logs a warning.
- **Batched releases.** A positive release window can combine several pull requests. One keeps its body; several combine lead paragraphs and summaries into `## Summary` and concatenate the six change sections, retaining groups and bullet continuations. Unknown `##` sections and standalone prose in change sections are dropped. `no-release` and Dependabot PRs are omitted from the notes; a PR and its revert cancel out. Preserve the default revert description (`Reverts <owner>/<repo>#n` or `This reverts commit <sha>`) so the action recognizes it. The batch reads current descriptions: correct pending text if needed, then verify issue closure separately. A multi-PR batch with no collected change section fails with `error`; Publish is not the real-bullets policy check.
- **Weekly digest.** The documentation site's what's-new page lists the generated digest of public releases. Each extracted item gets its repository and release link. Summaries, continuations, group names and filler such as `None` are not carried over, and nested bullets become separate items. Private-repository link text is retained without the link; bare private URLs and `Cratis/<repo>#n` references are removed.
- **Embedded history.** Studio captures its Publish notes with Playbill for the in-app history; the CLI builds in its own release history for offline display and after updates. A GitHub body edit does not change artifacts already shipped.

Durable guidance lives in product upgrade guides and the site's Version compatibility page. This skill has no application SDK of its own. If the work leads into SDK-specific implementation guidance:

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Choose the channel

- **GitHub release note (default).** Every released change. Short, scannable, exact to the version.
- **Migration guide.** Choose it when upgrading needs a sequence, code or configuration changes, data or schema steps, or a major-version boundary. The release note links to it.
- **Announcement or blog post.** Choose it when readers need motivation and a demonstration rather than a change list. It links to the release note and guide; it is never a second changelog.

The weekly digest is generated from release notes; never write it by hand.

## Default path

1. **Establish the subject.** Product, tag or candidate version, previous version, artifact and package names, supported platforms and audience. Done when each is named from the workflow and the published artifacts, not assumed.
2. **Inventory what a consumer observes.** Compare against the actual base (for a pull request, the three-dot diff against a current target branch) and read specs, linked issues and the product source at that revision. For each change ask who uses this path, what happened before, what happens now, whether action is required and how they would notice. Check changed defaults, serialization, schema and stored data, runtime and dependency compatibility, deploy ordering, deprecations, removals, and upgrade and rollback limits. Drop internal refactors and specs that change nothing a consumer sees. Done when every bullet maps to a hunk and no hunk with consumer effect lacks a bullet.
3. **State the seams.** Cratis products move together at their seams: the Chronicle kernel and its clients, Arc and Chronicle, Components and Arc. When a change moves a seam, state the supported pairing as a fact the reader can act on, and update the Version compatibility page and the product's upgrade guide in the same change. For a Chronicle kernel change that breaks cross-version grain calls, include the stop-start notice below even if clients and data stay compatible. Which pairings were tested, and against what, is evidence for a pull request comment. Where a measurement drove the change, give the number; never estimate one to add weight.
4. **Draft the body.** An optional summary (a `## Summary` or one lead paragraph of one to three sentences, not both), then the standard sections of the pull request contract in `cratis-commits-and-pull-requests`, each once and only with real bullets. Within a section, put changes that need action first. Write each bullet so it reads alone, because the digest shows it without its heading or neighbors: the change, who it affects, the action if any, and who need not act. Put the upgrade action in the bullet itself; the summary may repeat it but never replaces it. Done when the policy check in step 5 passes.
5. **Check the body.** Run the repository's pull request policy check with the `cratis-commits-and-pull-requests` workflow; it owns the full body contract. Exit 0 under `--strict` is the pass; exit 3 means unchecked, not passed.
6. **Hand over what is unverified.** Tell the requester, or post a pull request comment, naming the checks run and the combinations not checked. The published note states only verified facts and never says "not verified".

One bullet can follow this shape, as a checklist of facts rather than a sentence to repeat:

> Applications that **[use this path]** may observe **[symptom]**. **[New behavior]**. **[Action]** before upgrading; **[unaffected path]** needs no change.

An illustrative body (names are illustrative):

```markdown
Shipment exports now use UTC throughout.

## Changed

- Shipment exports now write every timestamp in UTC. Regenerate stored exports after upgrading; exports without timestamps need no change (#123)

## Fixed

- An export started during a restart no longer stops after the first page (part of #124)
```

## Capability catalog

### Release-note body

| Element | What it does | Use when |
| --- | --- | --- |
| Lead paragraph or `## Summary` | Opens the release; merged into one summary in a batch; not in the digest | The change set needs one orienting sentence |
| `## Added` | New capability | Something can now be done that could not |
| `## Changed` | Different behavior of an existing capability | Existing users observe a difference; put required actions here |
| `## Fixed` | Defect corrected | Behavior now matches what was documented or intended |
| `## Removed` | Capability gone | Something stopped existing; name the replacement and the action |
| `## Security` | Security-relevant change | A vulnerability or exposure was closed |
| `## Deprecated` | Still works, scheduled to go | Users should move off it; name what to use instead |
| `### <group>` inside a section | Groups bullets on the release page and in a batch; the digest drops the name | A long section needs scanning aids; do not start a group name with a change-section name, or the digest may switch categories |
| `- <bullet>` | The authoring unit for each change; the digest recognizes `-`, `*` and any numeric marker followed by a dot and whitespace | Every change; write one line per bullet |
| Nested bullet | Stays under its parent in the notes; becomes a separate digest item | Detail that still reads alone |
| `(#n)` ending a bullet | Requests issue closure when the release is created; the action scans prose, not just bullet endings, subject to authorization | The release fully delivers that issue in this repository; do not use this form elsewhere in prose |
| `(#n) (#m)` | Requests closure for both | One bullet delivers several issues; never `(#n, #m)` |
| `(part of #n)` | Leaves n open | Partial delivery; say what remains |
| `(see #n)` | Related, leaves n open | Context only |
| `(Owner/Repo#n)` | Names another repository's issue, closes nothing | Cross-repository context |
| Fenced or inline code | Ignored for issue closing; the digest does not track fences or reset on unknown headings | Use inline code for short commands and identifiers; put multiline examples in a linked guide so bullet-like code after a recognized heading cannot leak into the digest |
| Chronicle stop-start notice | In the change's Changed or Removed bullet, write exactly `Requires a stop-start deploy: this release cannot share a cluster with <previous release>.` Substitute the incompatible release | When cross-version grain calls break: stop every old node before starting any new one. That grain-contract break affects node overlap, not the client gRPC contract or stored data |
| Absolute `https://` link | Survives the release page, the digest and API consumers | Every link; a relative link breaks off-repository, while `#anchor` and `mailto:` links are fine |
| Reference-link definition `[label]: https://…` | Kept once per label in a batch, where the first definition of a duplicate label wins; never carried into the digest | Links in the summary; inside bullets write the URL inline so the digest item keeps a working link |
| Closed HTML comment | Removed before publishing; a `(#n)` inside it closes nothing | Template hints and the agent-trace marker only; always close it, because an unclosed `<!--` is published as written and GitHub hides everything after it |
| What never goes in the body | Closing or linking keywords (see the contract in `cratis-commits-and-pull-requests`), review, verification or provenance notes, reviewer instructions such as merge order or draft status, template placeholders and agent transcripts all fail the policy check | Put them in a pull request comment; write an order consumers must follow as an upgrade bullet. `cratis-commits-and-pull-requests` owns the full list |
| Contributor credit | Names an external contributor and what they did | Unless they asked not to be named |
| Root cause sentence in a fix | Tells the reader whether to trust the fix | User-visible fixes; describe what now guards against regression as behavior, not as a list of specs |

### Release workflow inputs and outputs that shape notes

These are `cratis/release-action` inputs and outputs, not a promise that a repository exposes them all or uses the action for every trigger.

| Name | What it means for notes |
| --- | --- |
| `release-notes` input | Body and closure references for an explicit-version action release. Supply verified notes for the whole release range. In a PR-derived batch the descriptions supply the notes instead |
| `version` input | An explicit version overrides label selection; a prerelease suffix creates a GitHub prerelease. With no version, the action works from PRs. On dispatch with batching enabled, empty or `0.0.0` releases the pending batch; without batching the placeholder forces no release |
| `close-resolved-issues` input | Set to `false` to disable automatic closure; propose verified closures separately |
| `release-window` input | Positive minutes hold a batch from its oldest pending merge; use with a schedule and one concurrency group shared by all release triggers, keeping `queue: max` |
| `hotfix-labels` input | Bypass the window for the pending batch unless a major is pending. Only the hotfix's own merge run fails (`error`); later runs leave the range pending (`batched`) |
| `major-labels` input | Names labels that select a major bump; use for the repository's major-release intent |
| `minor-labels` input | Names labels that select a minor bump; use for the repository's minor-release intent |
| `patch-labels` input | Names labels that select a patch bump; use for the repository's patch-release intent |
| `no-release-labels` input | Names labels that suppress release for a PR; use for changes that should not create release notes or close issues through those notes |
| `tag-prefix` input | Forms the tag from the version; use it to identify the release named `Release <tag>` |
| `github-token` input | Authenticates the action; issue closing requires `issues: write` |
| `tag` output | Exact tag to check for the release and its published body |
| `version` output | Exact version to check in package registries and release notes |
| `previous-version` output | Version used as the bump base; empty for a first release or an explicit version. For a recovery with an explicit version, establish the base from the published releases and their tags |
| `should-publish` output | Signals downstream jobs to publish; verify the jobs and artifacts before calling the release shipped |
| `prerelease` output | Marks a prerelease decision; distinguish a PR artifact from an explicit-version GitHub prerelease |
| `isolated-for-pull-request` output | Marks a publish scoped to the PR rather than a shared release; use when checking where prerelease artifacts went |
| `pull-requests` output | Comma-separated PRs included in the batch; reconcile the merged body with the full release range |
| `reason` output | `release`, `prerelease`, `no-pull-request`, `not-merged`, `no-label`, `no-release`, `dependabot`, `already-released`, `no-prerelease-version`, `placeholder-version`, `batched`, `nothing-pending` or `error`; investigate `no-label` or `error`, even if Publish is green |

### Durable guides

- **Migration guide:** an old behavior → new behavior → required action table per upgrade path, then before and after code or commands. Read [channel guidance](references/channel-guidance.md) when writing one.
- **Major-version guide:** `upgrading/major-versions.md` in a product's documentation, parsed into the site's upgrade picker. Its at-a-glance rows, `### <from> to <to>` headings, `**<Title>** — released <YYYY-MM-DD>` lines and `**You do:**` actions are machine-read; read [channel guidance](references/channel-guidance.md) before editing it.
- **Version compatibility page:** the site's record of established pairings; update it when a release changes one.
- **Multi-language examples** in a guide: use `cratis-technical-examples`.

### Optional tooling

- **CLI release history:** see Project tooling in `cratis-chronicle-cli-operations` for inspecting what this installed CLI knows with `cratis release-notes`, `--version`, `--since` and output modes.
- **Direct draft:** if the Direct MCP server is installed, use its read-only `release-note-draft` prompt with `repository`, `release` and optionally `evidence`. Supply the verified release range, changes and issue references; Direct drafts but does not publish or write content.

### Repair and recovery

Read [publish repair](references/publish-repair.md) only when asked to correct a published release, close issues an edited release did not close, or recover a failed or cancelled Publish run. To explain why a merged change is still pending in a batch, use `cratis-platform-prepare-release-pr` (in `cratis/engineering/core`).

## Verify before handing over

1. Reconcile every version, affected range, capability and API against the release tag or exact candidate, and the published artifact when available; open every link. A blog post or summary points at source; it does not prove that a compatibility issue is resolved.
2. Have a reader of the affected integration confirm that the instructions are actionable. Exercise upgrade commands and compile before and after examples against the exact upgrade artifacts when feasible.
3. After the release, recheck the durable guide: remove "upcoming", prerelease pins and workaround language only once the final tag is verified, and keep historical notes separate from live guidance. Check that each fully delivered `(#n)` issue actually closed. If authorization was withheld or closure failed, propose manual follow-up unless it was already authorized.
4. Never imply that a green documentation build proved an upgrade safe.

If the note is harder to write than the change was to make, check for mixed intents or an unverified scope before publishing.
