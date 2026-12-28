<!-- cratis-ai-managed: skills/cratis-chronicle-web-workbench/references/operations.md -->
# Know what each Workbench operation changes before running it

## Contents

- Screens that only read
- Which operations ask before acting
- Before changing delivery or access
- Compensation, redaction, and revision
- Troubleshooting a screen

## Screens that only read

These screens issue no state-changing operation: both Dashboards, Pivot,
Patterns, Pattern heatmap, Failed partition groups, Read Models, Branches, Identities,
Closed streams, Event sources, both Seed Data views, Connected Clients and
Servers. Sequences is read-only until you pick Append, Redact, Revise or
Compensate; **Export** changes nothing on the server but writes unmasked event
content to a local file.

## Which operations ask before acting

A confirmation dialog is a last check, not the approval. Obtain approval before
opening the screen, because the operations in the right-hand column run on the
first click.

| Screen | Asks for confirmation | Runs on first click |
| --- | --- | --- |
| Observers | Replay, Replay partition, Fast forward, Remove observer | Clear quarantine |
| Failed partitions | — | Retry |
| Constraints | Reindex | — |
| Jobs | Delete when more than one job is ticked | Stop, Resume, Delete of a single job |
| Recommendations | Ignore, Unignore | Perform |
| Sequences | Redact, Revise, delete saved query, delete folder | — (Append and Compensate submit from their own dialog) |
| Webhooks, External Services | Remove | **Test** and add both contact the webhook endpoint |
| Captures | Delete | Start, Stop |
| Users | Remove, Require password change | — |
| Applications | Remove | — |
| Federation | Revoke grant, Remove binding | Reinstate grant |
| Development Tools | Reset kernel state | — |

Operations that open a form (add, edit, change password or secret, save) take
effect when the form is submitted.

## Before changing delivery or access

Replay a single partition rather than the whole observer if only that event source needs reprocessing. Fast forward is not a faster replay: it discards failures and skips pending work without rebuilding state. Preserve the original position and failure details so the approved scope can be checked afterward.

On Jobs, check which rows are ticked before deleting: **Select all** ticks every listed job. For constraint reindexing, check the returned job ID in Jobs; the browser requests all constraints on the selected namespace's event log. For federation changes verify the side: grants govern producer access; bindings configure the consuming peer. Never share application secrets in diagnostics.

## Compensation, redaction, and revision

For read-only inspection, use **Compare revisions** in the sequence event details. It compares the raw revisions already returned with the event, without transforming schemas or changing state. Missing or unavailable history does not mean the revisions are identical.

Use the browser sequence detail for these event operations; observer recovery commands are not substitutes.

- **Compensate** is available for a selected event with a registered compensation type. With approval for that append, select the type, enter its content, and confirm. This appends a new event to the same source and stream, linked to the original sequence number; it does not revise or remove the original. Handlers for the new type may act on it, so check the intended downstream effect. Check the sequence for the linked event before considering a repeat; multiple compensations for one target are possible.
- **Redact** removes an event's content, retained causation property values,
  revision history and content hashes. It requires a reason and records the
  redaction itself. It does not reach backups, oplogs or already-forwarded events.
  Use redaction for content that should never have been appended.
- **Revise** rewrites an event's content. Its confirmation dialog enumerates the
  replayable observers that will be affected — read that list before confirming,
  because it is the blast radius.

Redaction and revision have no supported CLI command. Do not substitute a CLI read, a terminal Workbench action or subject erasure for them.

None is the mechanism for a personal-data erasure request. Erasure is the
kernel's key-destruction path, keyed by compliance subject, and it is a
different operation with different scope.

## Troubleshooting a screen

Confirm the screen and any CLI command you intend to use exist in the deployed Workbench and installed CLI (check the installed CLI's help before assuming a command). Reducers, Reactors, Sinks and a store-wide Sequences view have no menu entry; do not plan work around them. Use Observers for reducers and reactors, and the namespace Sequences screen for events. Development Tools is listed only when the server reports the tools available, which a production server does not. For a dashboard or detail view that looks stale, reproduce it in the same scope (store or namespace) and compare it with the Sequences or Observers data before proposing a fix.
