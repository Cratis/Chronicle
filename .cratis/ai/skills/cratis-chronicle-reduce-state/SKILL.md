---
name: cratis-chronicle-reduce-state
description: Use when a Chronicle read model needs an imperative fold over previous state, or when operating or recovering a reducer (failed partitions, replay or fast-forward). Not for plain mappings, counts, joins or children (use cratis-chronicle-project-view), or for effects after an event (use cratis-chronicle-react-to-fact).
compatibility: A supported application client connected to Chronicle and registered event types.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/SKILL.md -->

# Fold events into read-model state

A reducer answers “given this event and the state so far, what is the entire state now?” For example, a delivery slot might keep its existing reservation when a late cancellation names a different reservation. Names in the examples are illustrative. Use a projection if the transition is a mapping, even if it involves arithmetic; use a reactor if anything needs to happen outside the model.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Runtime contract

Chronicle groups matching events by event source ID. The connected client folds each source's events in sequence order; different sources may run concurrently. The current state can be absent. An active reducer returns state to the kernel for storage, so a successful append does not imply that a query already sees it. A disconnected worker cannot keep the model current. There is no reducer join or alternate grouping key.

Catch-up, retry and replay must compute the same result from the same history. Use recorded metadata, not the current clock, external lookups or mutable worker fields. A failed fold is not a successful partial update: report an error for unexpected input, but return the current state when a domain rule intentionally ignores a fact.

## Default path

1. Give the model one producer. Pick the model's identity and the reducer's stable observer ID before deploying; changing the latter registers a different observer.
2. Use the SDK's ordinary per-event form, with one handler per relevant registered event type. Start with active maintenance and the event log.
3. Initialize missing state from the event and its source ID. Otherwise carry forward unaffected fields and return the whole next model. Keep separate sources independent.
4. Register and run the client. Append a first event, an update and a guarded no-op for one source and a first event for another. Read both models after the observer reaches the append. Replay the history and check the same results, including deletion and recreation if applicable.

## Capability catalog

- **Per-event fold:** accept the event and possibly absent current model; return a replacement rather than mutate shared state.
- **Event context:** use the recorded source, sequence position, occurrence time or identity when the value belongs to the envelope rather than the payload.
- **Ignore:** return the previous model when an event does not change it; an error is not a no-op.
- **Remove:** return an absent result to delete the source's stored instance; a later event for that source arrives with absent state and creates it again.
- **Redacted events:** where your language reference has a Redacted events section, handle the redaction marker beside the original event type to sanitize or remove the state derived from it; it arrives when the reducer reads that position, typically during the replay Chronicle requests for replayable observers.
- **Model-owned fold:** use a self-reducing model when the SDK can discover transitions on the model itself; do not register a second producer.
- **Separate reducer:** keep transitions on a separate artifact for shared model contracts or when an instance is needed.
- **Registration:** use normal SDK discovery or typed registration; explicitly nominate artifacts in discovery-free hosts.
- **Observer ID:** specify a durable ID to preserve progress across a rename or move.
- **Changing between projection and reducer:** not a migration. Events, the model's shape and its queries can stay, but reusing the model's identity under the other kind neither converts nor reliably rebuilds the stored instances. Remove the previous producer so the model has one, stop the old writer before starting the new one, then request an explicit replay and verify it: the job completed, and stored state, query results and personal-data protection match the same history.
- **Sequence:** select a named event sequence when the input is not the event log.
- **Source store:** route a foreign store's subscribed events through its inbox; do not also select an unrelated sequence.
- **Active flag:** disable continuous maintenance when the client should register the definition but not keep a sink current.
- **Passive model:** reconstruct by key on demand when reads are rare or must fold the available history. Follow the SDK's passive declaration; an inactive observer alone does not universally enable passive reads. A passive read returns current state but does not guard a later append: another writer can append between the read and the write. When the state gates a write, guard the write. Use a reducer decision read only where the SDK offers one and admits this reducer; which reducers qualify differs per SDK, so follow the language reference and that skill. Otherwise guard a history read on the same sequence the append targets, or use a constraint that actually expresses the invariant (`cratis-chronicle-protect-decision`, `cratis-chronicle-constrain-append`).
- **Several sources, one instance:** not a reducer; its model is always keyed by event source. Build that model as a projection (`cratis-chronicle-project-view`). With root property mappings only, it is written exactly once on MongoDB (replica set or mongos); on SQL it is written exactly once too, tracked in `chronicle_sink_applied_positions` (created on first use; in Verify schema mode provision it first, or the projection is written unguarded and the kernel logs an error naming it). On a standalone MongoDB server, or with joins, children or removals, a repeated batch can be applied twice. Keep its updates idempotent. Assign a value the event carries; do not turn a delta into an assignment.
- **Bounded fold:** where offered, request a prefix of history for analysis; an event count is not an as-of timestamp.
- **Labels:** attach observer tags for organization without changing which events reach the fold.
- **Event-tag filter:** admit events matching any configured tag when only a tagged subset contributes. That rule holds on active delivery; check your language reference for on-demand reads.
- **Event-source-type filter:** narrow input to the producing source type; combine with other filter categories by intersection.
- **Event-stream-type filter:** narrow input to a stream type, not an individual stream ID.
- **Generation delivery:** leave compatibility delivery in place unless a handler must receive a specifically subscribed generation; see `cratis-chronicle-evolve-event`.
- **Definition change:** when the SDK requires a version marker, change it with the fold semantics so Chronicle can assess rebuilding; replay rather than skipping history when stored state is wrong.
- **Batch fold:** when bulk processing is cheaper, declare the observed types on one batch handler instead of per-event handlers. Fold the ordered entries of one source to one final state.
- **Batch context:** inspect delivery origin, partition set, sequence range and deadline for the enclosing page; these are not the current source's state.
- **Batch failure:** report a partition or event as failed when it cannot be folded; do not publish its tentative state.
- **Batch deferral:** request redelivery after a delay for a temporary condition only on delivery paths that permit deferral.
- **Page event limit:** cap events per page to bound work per delivery.
- **Page byte limit:** cap page size when event sizes vary.
- **Kernel page caps:** the kernel caps both limits with its own page maximums, and every path hands over at most 100 events per call by default (live and background delivery limits). A larger declared page needs the operator to raise those kernel limits; see `cratis-chronicle-deploy-kernel`.
- **Page delay:** an accepted fill-delay hint that is not currently enforced; do not rely on it for latency or throughput.
- **Partition concurrency:** bound simultaneous folds across sources to fit client resources; do not parallelize transitions within a source.
- **Replay notifications:** use begin/end notifications for whole-observer or partition replay when auxiliary resources need lifecycle management, never as model input.
- **Middleware or activation:** where supported, scope dependencies or instrumentation to delivery; keep their side effects out of the state calculation.
- **Status and waits:** inspect registration, connection, running state, checkpoint and failed partitions to distinguish a lagging view from a failed fold.
- **Replay:** request a rebuild from history after correcting the fold; inspect the resulting job rather than treating acceptance as completion.
- **Partition recovery:** retry a failed partition after fixing its cause instead of rebuilding unrelated sources.
- **Testing:** exercise the fold as a pure call with an event and a prior state, including absent state, a guarded no-op and removal; use the SDK's scenario harness where offered to check the model produced from a given history.
- **Fast-forward:** skip outstanding history only when deliberately abandoning that work; this retains existing derived state and cannot repair it. For operational procedures use `cratis-chronicle-inspect-observer`.
