<!-- cratis-ai-managed: skills/cratis-commits-and-pull-requests/references/pr-description.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Describe the delivery

## Contents

- Default
- Body shape for release notes
- Never in the body
- Links and markup
- Issue references
- Keep the release note true to the diff
- Check before submitting

## Default

Use the repository's pull request template and say what a consumer gets: short, user-facing bullets, with migration guidance for anything breaking. Follow this shape when the body is checked by Cratis policy or used as release notes. Otherwise use the repository's own description and issue-closing process.

## Body shape for release notes

Policy can check a body without publishing it. For a single-PR release, `cratis/release-action` uses the body after stripping closed comments outside code. If no notes remain, GitHub generates them. Batched releases can combine several descriptions rather than publish any one verbatim.

Follow [the pull request contract](pr-contract.md) for the summary, section order and required change bullets.

- Write each bullet as the change a consumer observes. Include the migration step for a breaking change.
- Closed HTML comments are removed before publishing, so a template hint left in a comment is harmless. A body that is only a comment counts as no notes, and an unclosed comment is rejected, because it would be published as written.

## Never in the body

Keep reviewer information out of the release notes. Post it immediately in a pull request comment (`gh pr comment <n> --body-file <file>`), even for `no-release`. Policy catches common forms, not all editorial violations:

- Verification, test plans and results: `Tested:`, `Checks:`, "CI green", gate or tier results.
- Review status and provenance: `Review: approved`, who or which model reviewed or wrote it, `Co-Authored-By:` lines, tool attribution footers, prompt transcripts. The only sanctioned attribution is the hidden agent-trace marker described in the skill.
- Delivery mechanics: `Draft:`, "Stacked on #n", merge or deploy ordering.
- Claims not yet true: "not yet verified", planned follow-ups, template placeholders.
- A narrative of the work: what was tried, renamed files, internal refactors with no consumer effect.
- First-person narration, except quoted UI text. This is editorial policy even when the checker accepts the sentence.
- Extra headings (including Overview, Description, Changes, Test plan, Verification, Notes or Limitations), empty sections or bullets outside a change section.

A product change to a review feature can still be a valid note; a report on reviewing this change is not.

When you correct a description without its diff, fix only its form: reword claims as the change a consumer observes, move reviewer material to the review comment, and remove template placeholders. Treat the result as unverified and say so when you return it. Before submission, check every claim against the diff as described in Keep the release note true to the diff, and drop any the diff does not support. Never return a body that contains a placeholder for the author to fill in.

## Links and markup

Release notes are read off-repository, so a relative link breaks.

- Absolute `https://` links. A relative path is rejected; `#anchor` and `mailto:` links pass.
- Avoid raw HTML. An HTML heading or bold or italic line counts as the heading it renders as.
- Headings are only the summary and the six section names at `##`, plus `###` grouping inside a section.
- Fenced and inline code are exempt from the keyword, link and issue-reference rules, and are shown as code.

## Issue references

[The pull request contract](pr-contract.md) defines the issue-reference rules; the table shows their effect.

| Written | Effect |
| --- | --- |
| `… now does X (#12)` | Requests closing issue 12 after release creation |
| `… (#12) (#13)` | Requests both; one `(#n)` per issue |
| `… (#12, #13)` | Closes nothing; write `(#12) (#13)` |
| `… (part of #12)` | Stays open; say what remains |
| `… (see #12)` or `see #12` | Related, stays open |
| `… (Cratis/Repo#12)` | Names another repository, closes nothing here |
| `(#12)` in the summary, a heading or mid-bullet | Policy violation; move it to the end of the delivering bullet |
| `(#12)` inside an HTML comment | Policy violation; a stripped comment does not close an issue |
| A closing or linking keyword before a number or issue URL | Policy violation; see the contract's keyword list |

Policy allows only more references, closing emphasis, sentence punctuation and `<br>` (including self-closing forms) after the trailing marker. Omit it when there is no issue. The release action attempts to close open issues in the same repository after creating the release, only if `close-resolved-issues` is enabled and the token can write issues. It skips already closed issues and pull requests. Closure failures warn without failing publication; confirm the actual issue state separately.

## Keep the release note true to the diff

Before drafting or updating the body, compare the branch with the actual base. For a pull request into `main`, read `git diff --stat origin/main...HEAD` against a current `origin/main`; substitute the real target ref otherwise.

- Merge the target branch first and refresh the body afterwards. The three-dot diff can still show work that landed independently.
- Inspect the affected hunks and drop every bullet for work already on the base through another pull request, or dropped while resolving a conflict.
- Confirm each named version, package and registry against the diff and the current publishing workflow. Do not name a registry the workflow does not publish to.

Where the called policy runs the drift check, it warns but does not block on drift. Signals include a bullet naming code the diff no longer touches, a version the diff only removes, a registry no workflow publishes to, or a merge from the base that changed the contents.

## Check before submitting

Run the repository's pull request policy check if it supplies one. Where the Cratis policy applies, write the draft to `pr-body.md` in the ignored `.ai-work` folder, then run the installed checker from the repository root, with `<pr-body>` as that file's literal path:

```bash
node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file <pr-body> --label patch
node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file <pr-body> --pr 123 --strict
```

| Option | Use |
| --- | --- |
| `--body-file <path>` | The draft to check |
| `--label <name>` | A proposed release label; repeat or comma-separate to model several; replaces the live labels |
| `--pr <selector>` | Forward a PR number, URL or branch to `gh pr view` for live labels, body, author and base |
| `--add-label`, `--remove-label` | Model a label edit on that pull request |
| `--base <branch>` | The target branch when it is not the default |
| `--repo <owner/name>` | Another repository than the checkout's |
| `--strict` | Fail on warnings, including drift and fallback rules; use before submitting |

The local checker is a partial preflight, not the hosted policy job. It enforces intent locally and runs notes and drift. It forwards the policy caller's literal `agent-authors` and `require-agent-trace` inputs. With a policy that supports agent traces, a listed author without a valid trace triggers a warning, or a failure when a trace is required, as in the hosted job. A missing-trace warning alone does not block a `no-release` body. Exit `0` means preflight passed; `1` means it failed. If rule fetch fails, a floating ref can use the bundled rules; a fixed ref normally needs its own valid cache. Exit `3` means **unchecked** because there were no usable rules. Do not claim a pass; retry when rules are available.

In a Cratis repository with a recognized policy caller, the shell guard applies that partial preflight to `gh pr create` and `gh pr edit`:

- An inline body (`--body`, `-b`) is refused. Pass `--body-file`.
- Write the body file in an earlier, separate command. A command that writes the file and submits it in one invocation is refused, because the guard reads the file before the command runs.
- A label-only edit is checked against the current body as well.
- Values of `--body-file`, `--label`, `--base` and `--repo` must be literal; stdin (`-`), variables and command substitutions are refused. Put every option except `-R`/`--repo` after `gh pr create` or `gh pr edit`.
- Without live or usable fallback rules, or without Node, it warns and allows; treat that as unchecked.

When the checker rejects the description, fix the description, not the implementation.
