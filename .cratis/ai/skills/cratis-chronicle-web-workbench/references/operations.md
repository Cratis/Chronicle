<!-- cratis-ai-managed: skills/cratis-chronicle-web-workbench/references/operations.md -->
# Identify what each Workbench screen can change

## The screens

Routes are grouped by scope. Event-store-scoped screens apply to the whole
store; namespace-scoped screens apply to one tenant namespace.

**Namespace-scoped:** Dashboard (the landing screen, `Default/dashboard`) ·
Recommendations · Jobs · Sequences · Closed streams · Pivot · Patterns ·
Pattern heatmap · Observers · Failed partitions · Read Models · Identities · Seed Data.

**Event-store-scoped:** Dashboard · Event Types · Event sources · Read Model Types ·
Webhooks · External Services · Captures · Projections (namespace-routed) · Namespaces · Seed Data.

**System:** Users · Applications · Connected Clients · Servers · Development
Tools (offered only when the server reports them available).

Reducers, Reactors, Sinks and a store-wide Sequences view have routes but no menu
entry. Event types uses one list with a side panel (Schema and Observers tabs). Observer details includes
connected clients in Summary; Failed partitions has Retry and a detail panel.

## What each screen can change

Read-only: Read Models, Identities, Pivot, Behavior patterns, Pattern heatmap,
Connected Clients, Dashboards, Event sources, Closed streams.

Everything below mutates the running server.

| Screen | Operation | Confirmed in the UI? |
| --- | --- | --- |
| Observers | Replay observer | yes |
| Observers | Fast forward to sequence tail | yes |
| Observers | Clear quarantine | **no** |
| Observers | Remove observer | yes |
| Failed partitions | Retry partition | **no** |
| Jobs | Stop / Resume / Delete job | **no** |
| Recommendations | Perform | **no** |
| Recommendations | Ignore | yes |
| Sequences | Append event | — |
| Sequences | **Compensate** | yes, choose a registered compensation type and enter its content |
| Sequences | **Redact event** | yes, twice: a confirmation and a required reason |
| Sequences | **Revise event** | yes, and it lists the observers that will be replayed |
| Sequences | Save / delete saved query and folder | — |
| Event Types | Create / register event type | — |
| Read Model Types | Create / update definition | — |
| Projections | Save projection, save with inferred read model | — |
| Captures | Save / start / stop / delete capture | — |
| Webhooks · External Services | Add / remove | — |
| Namespaces | Create namespace | — |
| Users | Add, change password, require password change, remove | last two |
| Applications | Add, change secret, remove | remove |
| Development Tools | **Reset kernel state** | yes |

Fast forward skips every unhandled event,
discards failed partitions and retains already-built state. This is deliberate
loss of pending processing, not a repair or replay. Check the resulting job outcome and observer position; acceptance is not proof it ran.

**A missing confirmation dialog is not permission.** Clear quarantine, retry
partition, stop/resume/delete job, and perform recommendation all fire on the
first click. Decide before clicking, not after.

**Reset kernel state is the most destructive operation in the product.** It is
gated three ways — the *operation* is compiled in only for development builds
(`KernelStateResetter.IsAvailable`; in any other build the gRPC call still exists,
answers anonymously, and is a no-op), the screen reports itself unavailable when
the server says so, and a confirmation dialog guards the button. Never run it
against a store whose data anyone still needs, and never assume a production
build is protected by authentication here — it is protected by the operation
not being there.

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

None is the mechanism for a personal-data erasure request. Erasure is the
kernel's key-destruction path, keyed by compliance subject, and it is a
different operation with different scope.
