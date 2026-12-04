<!-- cratis-ai-managed: skills/cratis-release-notes/references/channel-guidance.md -->
# Channel-specific guidance

## Write for the right channel

- **Exact-version release note (GitHub/PR):** when the workflow publishes the
  merged PR description, write it for the reader upgrading. Follow the repository’s PR
  template and release policy. For release intent and labels, use
  `cratis-platform-prepare-release-pr` from `cratis/engineering`. No development
  write-up (no Overview, Verification or Test plan headings; put review notes
  and verification details in a PR comment); follow the
  issue reference policy in `cratis-commits-and-pull-requests`.
  Never use `Closes`, `Fixes` or `Refs` before a number (also in bold or a link),
  and put no issue reference
  inside an HTML comment (release-action removes comments before publishing,
  so the issue is silently not closed; a body that is only a comment counts as
  empty and GitHub generates the notes); and absolute
  `https://` links only. Sections are in
  a fixed order (Added, Changed, Fixed, Removed, Security, Deprecated); within
  a section, put changes requiring action first, then new capabilities and
  fixes. State impact and the user's next action in plain language: state an
  upgrade action in its `## Changed` or `## Removed` bullet (a first
  `## Summary` section or an unheaded lead paragraph, not both, may mention it
  too). Do not list internal
  refactors or specs that change nothing users observe. For a
  user-visible fix, a sentence of root cause and of what now guards against a
  regression, stated as observable behavior rather than a list of specs, is
  user-facing: it tells the reader whether to trust the fix. Credit an
  external contributor by name or handle and say what they did, unless they
  asked not to be named.
- **Migration guide (durable product docs):** a compact *old behavior → new
  behavior → required action* table for each affected upgrade path, followed
  by source-verified before/after code or commands. Distinguish required
  migration from optional cleanup, name sequencing for schema/data changes,
  and explain escape hatches with their cost or expiry. If no action is needed,
  state why and for whom, rather than implying it for everyone. State the
  table's scope and its known exclusions, so a reader who does not find their
  API knows whether it was assessed. Do not infer backward compatibility for
  APIs or configurations that were not assessed.
- **Announcement or blog post:** explain the motivation and show a small
  realistic success, then link to the exact-version note and migration guide.
  It is not a second independent changelog. Do not claim personal experience
  on behalf of a named author without their review.

Keep the release note concise enough to scan, but do not compress away the
boundary that makes a change safe to adopt. One item can follow this shape:

> Applications that run **[workflow]** on **[affected versions]** may observe
> **[symptom]**. In **[new version]**, **[new behavior]**. **[Action]** before
> upgrading; **[unaffected path]** does not need to change. [Migration guide].

That is a checklist for facts, not a template to repeat word-for-word across
items. Use descriptive headings, meaningful links, and natural sentence rhythm.

A `no-release` PR body still follows this contract. Its `(#n)` closes nothing
because no release runs, so the issue is closed separately, and only when the
request includes that effect; never imply automatic closing.

For every pull request, write the body file in a step of its own before
`gh pr create --body-file`.
