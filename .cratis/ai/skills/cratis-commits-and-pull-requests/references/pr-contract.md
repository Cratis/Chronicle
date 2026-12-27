<!-- cratis-ai-managed: skills/cratis-commits-and-pull-requests/references/pr-contract.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Pull request contract

The Cratis pull request policy check and the installed `cratis-check-pr.mjs` enforce this contract. If other guidance differs, follow this file. If this file differs from the check, the check is right; report the discrepancy as a bug in this file.

## Release label

- Set exactly one of `major`, `minor`, `patch`, `no-release` in the creating command. Swap it in one `gh pr edit --remove-label <old> --add-label <new>`; two or none stop the release.
- Dependabot pull requests should carry only `no-release`. The policy check does not fail them on labels or body: a separate job normalizes their labels, and a Dependabot pull request never publishes a release. `cratis-check-pr.mjs` skips their body check but still requires exactly one release label.
- `no-release` exempts no required check.
- `major` needs a human's explicit go-ahead and a human merge because it breaks consumers.

## Description

- The pull request description is the release note. Write each bullet as a change a consumer observes, with a migration step for breaking changes.
- Optionally start with either `## Summary` or one lead paragraph of one to three sentences, not both.
- Then use only these level-two sections: `## Added`, `## Changed`, `## Fixed`, `## Removed`, `## Security`, `## Deprecated`, in that order, each at most once and each holding bullets.
- Use `###` subheadings to group bullets inside a section.
- Include at least one real change bullet, except under `no-release`, where a summary alone passes. Prose, code examples and filler such as `N/A` do not count as change bullets.
- Use absolute `https://` web links because relative links break on the release page. `#anchor` and `mailto:` links also pass.
- Fenced and inline code are shown as code and exempt from the keyword, link and issue-reference rules.
- Closed HTML comments are stripped before publication. An unclosed comment is rejected because it would be published as written.
- Keep verification and review results, provenance, delivery instructions, placeholders, first-person narration and extra headings out of the body. Quoted UI text is allowed. Post reviewer material in a pull request comment immediately after creation, even under `no-release`, so the body can serve as the release note.
- Agent trace — when the called policy supports it and lists the author, add one trailing `<!-- agent-trace:v1 session=<value> -->` with optional `orchestrator`, `work`, `model` and `issue=Owner/Repo#n` fields (each once, no spaces in values); do not add attribution to visible notes. Values are opaque IDs or public names, never paths, host or user names, URLs or prompt text, because the description is public.

## Issue references

- `(#n)` ends the bullet that fully delivers a verified same-repository issue. Use it only when closure is authorized. After it come only more issue references, closing emphasis, sentence punctuation or `<br>`.
- Write one reference per issue: `(#12) (#13)`, never `(#12, #13)`, which closes nothing.
- Never put `(#n)` in the summary, a heading or an HTML comment, or use the pull request's own number (guidance; the check cannot see it). The release parser can recognize `(#n)` elsewhere in published prose, so do not rely on misplaced references to keep an issue open.
- `(part of #n)`, `(see #n)` and `see #n` keep the issue open. Put them at the end of the bullet by convention; the check does not enforce their position.
- `(Owner/Repo#n)` names another repository and closes nothing here.
- Never use a closing or linking keyword before an issue number, cross-repository reference or issue URL: `Close`, `Closes`, `Closed`, `Fix`, `Fixes`, `Fixed`, `Resolve`, `Resolves`, `Resolved`, `Ref`, `Refs`, `References`.
- **`no-release`:** The check accepts `(#n)`, but a `no-release` pull request is never published, so nothing closes the issue. Write `(#n)` only when the pull request fully delivers the issue; close it manually through `cratis-engineering-issue-hygiene` when authorized. Otherwise write `(part of #n)`.

## Check

Run this from the repository root before creating or editing a pull request:

```bash
node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file <pr-body> --label <label> --strict
```

Exit `0` passes, `1` fails and `3` means unchecked, never a pass. Under `no-release`, a missing change list passes, other release-note violations fail the local check, and CI only warns on those violations. A missing agent trace alone is advisory when the policy does not require it, but `--strict` fails on warnings.

## Example

```markdown
Order exports now work with more spreadsheet tools.

## Added

- Orders can now be exported as CSV (#12)

## Fixed

- Exported dates now retain their time zone (part of #13)
```
