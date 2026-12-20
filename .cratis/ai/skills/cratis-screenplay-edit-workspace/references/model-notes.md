<!-- cratis-ai-managed: skills/cratis-screenplay-edit-workspace/references/model-notes.md -->
# Model notes and storylines

## Contents

- Notes
- Read notes
- Propose notes
- Storylines

## Notes

Model notes keep questions, tasks, review notes and issue links beside the model elements they concern, in the committed `.screenplay/notes.json`. They never change source, compiler verdicts or executable model bytes, and they have their own `notesRevision`. Kinds: `question`, `task`, `note`, `issue`. Each is open until it has a `resolution`. Names below are illustrative.

An anchor is `{ "semanticId": … }` or `{ "application": true }`. Because the anchor is a stable identity, renames and moves through the tools keep notes attached. Removing the element orphans the note; it is never deleted silently. Never put secrets or personal data in note text, authors, references or resolutions. `author` is unverified free text, and IDs and timestamps come from the server.

## Read notes

`list-model-notes` filters:

| Argument | Values |
| --- | --- |
| `anchor` | `{ semanticId }`, `{ application: true }`, `{ address, kind }`, a typed address or a source handle |
| `scope` | Dotted module, feature or slice; includes descendants and ancestor notes |
| `kind` | `question`, `task`, `note`, `issue` (all when omitted) |
| `state` | `open` (default), `resolved`, `orphaned`, `all` |
| `ref` | An exact reference ID in `refs` or `resolution.ref` |
| `view` | `items` (default) or `findings` (one `model-note.open-question` finding per open question) |

Continuation pages need `expectedNotesRevision`.

## Propose notes

`propose-model-notes` takes `expectedRevision`, `expectedCatalogRevision`, `expectedNotesRevision` and 1–200 `operations`:

| `operation` | Fields |
| --- | --- |
| `add` | `kind`, `text`, `author`, exactly one `anchor` or `target`; optional `refs` |
| `edit` | `id`; optional `kind`, `text`, `refs` (replaces the whole list) |
| `resolve` | `id`, `resolution: { by, text, author }`; `semanticId` and `ref` go inside `resolution` as `by` requires |
| `reopen` | `id`; clears the resolution |
| `reanchor` | `id`, exactly one `anchor` or `target` |
| `remove` | `id` |

A `target` may be a dotted `{ address, kind }`, a typed address or a source handle. A declaration without its own identity is replaced by its nearest identified owner, and `add` and `reanchor` report every such case in `substitutions`; review them before applying.

`resolution.by`: `specification` and `description` need `resolution.semanticId`; `external-decision` needs `resolution.ref`; `decision` takes either optionally; `dismissed` explains in `text`. Resolving a question does not implement its answer: change the model first, then resolve with the evidence.

A reference, in `refs` or as `resolution.ref`, is `{ id, url?, tracker? }`: `url` is an absolute HTTP(S) URL that is never fetched, and `tracker` is `github`, `jira`, `linear` or `other`. An `issue` note needs one or more `refs`, and every one of them must name its `tracker`, for example `[{"id":"OPS-42","tracker":"jira"}]`.

To resolve an existing question with an external decision, pass:

```json
{
  "expectedRevision": "<workspace revision>",
  "expectedCatalogRevision": "<catalog revision>",
  "expectedNotesRevision": "<notes revision>",
  "operations": [
    { "operation": "resolve", "id": "<note ID>",
      "resolution": { "by": "external-decision", "author": "Review team",
        "text": "Cancellation after check-in is handled at the front desk.",
        "ref": { "id": "OPS-42", "tracker": "jira" } } }
  ]
}
```

Review the before/after notes using `read-proposal` with `proposalId` and `view: "notes"`. After approval, call `apply` with `proposalId`, `expectedRevision` and `expectedCatalogRevision` from the proposal inputs; the retained notes plan checks its own revision. Stale notes refuse with `NotesRevisionDrift`; read again and propose again. Unreadable notes refuse with `UnreadableNotes` and are never repaired by the server. Source proposals list `orphanedNotes`; after the change, check `state: "orphaned"` and reanchor or remove deliberately.

On the CLI, `screenplay <root> --open-questions report` lists open questions and `--open-questions fail` exits `1` while any remain in `--scope`.

## Storylines

A storyline names an ordered path through the model, such as a user journey. It is declared at the top level of one document and never changes what the model executes:

```screenplay excerpt
storyline CancelAStay "A guest cancels a stay"
  description "From the request to the updated stay list"
  command CancelStay "The guest asks to cancel"
  event StayCancelled
  query ActiveStays "The desk sees the change"
```

Step kinds are `module`, `feature`, `slice`, `command`, `event`, `readmodel`, `query`, `screen` and `reaction`. Qualify an ambiguous name with its container, such as `Stays.CancelStay`. Renames and moves through the tools rewrite steps. A missing step is warning `PLAY0942` and an ambiguous one `PLAY0198`. `list-storylines` reads them; `propose-ast` (`StorylineSyntax`, `StorylineStepSyntax`) or `propose-source` edits them.
