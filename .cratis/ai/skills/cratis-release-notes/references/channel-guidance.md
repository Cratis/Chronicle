<!-- cratis-ai-managed: skills/cratis-release-notes/references/channel-guidance.md -->
# Channel guidance

## Contents

- Release note
- Migration guide
- Major-version guide
- Announcement

## Release note

The body contract (sections, issue references, links, what never goes in the body) is owned by `cratis-commits-and-pull-requests`; this section covers how to make the note useful.

- Keep it short enough to scan, but never compress away the boundary that makes a change safe to adopt: who is affected, what they must do, and who need not act.
- Write the action where the reader looks for it: in the `## Changed` or `## Removed` bullet of the change that needs it, first in its section. For a Chronicle stop-start release, name the incompatible release in the required notice and make clear that old and new nodes must not overlap; do not imply a client or data migration just because grain calls changed.
- Use descriptive group headings and meaningful link text. The bullet shape in the skill is a checklist of facts, not a sentence to repeat across items.
- Link the migration guide from every bullet whose action needs more than one sentence.
- A `no-release` body follows the same contract. The action does not use that PR's notes to close issues, even when a later batch contains its commit. Verify delivery before proposing a separate closure, and close it only when authorized.

## Migration guide

A migration guide lives in the product's `upgrading/` documentation. Write one per major boundary, or per topic when one change (a new default, a changed generated value) needs its own steps.

- Open with who is affected and, when most readers need nothing beyond the version bump and a rebuild, say so first.
- Give a compact *old behavior → new behavior → required action* table for each affected upgrade path, then source-verified before and after code or commands. Show code in every client language the change affects; use `cratis-technical-examples` for multi-client snippets.
- Separate required migration from optional cleanup.
- Name the sequencing for schema, stored state and data changes, and for deploy ordering across seams (which component upgrades first).
- Explain each escape hatch with its cost and when it stops being available.
- When no action is needed, state why and for whom rather than implying it for everyone.
- State the guide's scope and known exclusions, so a reader who does not find their API knows whether it was assessed. Never infer backward compatibility for APIs or configuration that were not assessed.
- Where a release left no record, say so rather than guessing.

Optional examples of the shape (not sources of Cratis facts): [Wolverine's migration guide](https://wolverinefx.io/guide/migration.html) and [Marten's migration guide](https://martendb.io/migration-guide.html).

## Major-version guide

A product's `upgrading/major-versions.md` is both a page and the data for the documentation site's upgrade picker. The site lists a product in the picker only when this file exists, links to it, and fails its build when the file parses to no boundaries, so a changed shape is caught rather than shown as an empty picker.

The parsed shape:

| Part | Exact form | Picker use |
| --- | --- | --- |
| At-a-glance row | `\| [<from> → <to>](#<from>-to-<to>) \| <touches> \| <one line> \|`, with the `→` arrow | The touches column and the one-line summary |
| Boundary heading | `### <from> to <to>`, whole numbers and nothing else on the line, below a `##` section | One boundary per heading; any later `##` heading ends it |
| Title line | `**<Title>** — released <YYYY-MM-DD>` (an em dash or a hyphen) | The first one in the boundary is its title and date |
| Action | `**You do:** <action>`, which may wrap over following lines until a blank line | The action; without it the picker shows the one-line summary |

Writing a boundary:

- Name what the jump touches (for example compile-time, wire, stored state, configuration, cluster) in the at-a-glance row, because that decides how much work the jump is.
- Keep the boundary to a title line, a paragraph of what changed, a link to a dedicated upgrade page when the steps need more than a paragraph, and one `**You do:**` action.
- Call out a release to step over rather than onto, and name the one to land on.
- Match an existing published guide rather than redesigning the format. If the format must change, change the documentation site's script that parses this file in the same change, regenerate, and check both the page and the picker.

## Announcement

- Explain the motivation and show a small, realistic success, then link to the exact-version release note and the migration guide.
- It is not a second, independent changelog; every claim in it traces to the release note.
- Never claim personal experience on behalf of a named author without their review.
