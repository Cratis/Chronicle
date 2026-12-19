---
name: cratis-chronicle-react-to-fact
description: Use when a service must act on an appended Chronicle fact, including replay-safe external effects, derived events, and deadline, timeout or expiry handling done as a sweep over a stored list of pending work when a scheduled fact arrives. Not for maintaining query state from facts (use cratis-chronicle-project-view) or for declaring such a process in a Screenplay model (use cratis-screenplay-model-automation).
compatibility: A supported application client and a registered event type.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/SKILL.md -->

# React to a committed fact

A reactor is a named observer. Chronicle delivers matching events to the connected application and tracks its position. Handler success acknowledges work; it is not a transaction with an external system. Use a reactor when something must happen **after** a fact is recorded, not to accept or reject the original decision.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

For C# page handling and partition retry see `references/csharp-pages.md`. For observer recovery and job tracking, use `cratis-chronicle-inspect-observer` (where installed).

## Default: one typed handler, one idempotent effect

1. Start with a connected service and a registered event. Bind one per-event handler to that type in the service's normal artifact registration. Keep the observer ID stable across deployments: a new identity has no checkpoint.
2. For example, on ParcelDispatched ask the carrier to issue a tracking notice (names are illustrative). Give the receiver a stable key scoped to the observer, store, namespace, sequence, partition, sequence number and effect name. The receiver must record the key atomically with issuing the notice. A local flag written after a successful request leaves a crash window.
3. For **new notices only**, start the new subscription at the tail and exclude the notice from replay. Otherwise expect initial catch-up from history. Restart resumes the stored position. Neither setting excludes retry. Await the receiver's outcome; propagate failure rather than acknowledging unfinished work.
4. Wait for subscription, append a matching fact and verify the notice. Interrupt acknowledgement after the receiver accepts it; on redelivery expect the same key and one notice. Test replay separately. If no handler ran, check the store, namespace, sequence, registered type, filters and failed partitions before changing the ID. If the receiver cannot deduplicate, do not automate irreversible redelivery.

## Capability catalog

Use the project's reference for the supported form of each operation.

**Subscription and dispatch**

- Discovery or explicit registration — bind typed handlers once; don't register a second subscription just to wait for the first.
- Identity — pin the deployed identity before renaming or moving a reactor to retain its checkpoint.
- Sequence — observe the event log normally; select another sequence only when it owns the input.
- Source store — react to another store's facts from the local per-source inbox. Where the SDK infers the route from a declared origin, registration also provisions the forwarding subscription: do not add another for the same source, since a second subscription ID forwards its own copies into the same inbox. An explicit input sequence suppresses that provisioning and needs exactly one explicit subscription. Either way the producer must publish the fact to its outbox; its event log is not forwarded. See `cratis-chronicle-publish-contract` (where installed).
- Generation delivery — use compatibility delivery normally; pin the declared generation when conversion would change the handler's contract.
- Tags — label the observer for inspection; labels do not filter deliveries.
- Event-tag filter — accept any of the selected event tags; combine with source-type and stream-type restrictions when both must match.
- Declared source and stream filter (C#-only) — restrict to a declared event-source definition and one of its declared streams in one declaration instead of separate source-type and stream-type values; an unknown source or undeclared stream fails registration.
- Output stream ID — direct bare returned events to a stream; this sets output metadata, not an input filter.
- Runtime definition — define typed callbacks for selected types or subscribe a common callback when classes are inconvenient.
- Raw delegate — declare observed types and process content plus context when runtime types are not available; unregister a dynamic subscription when finished.
- Event context — inspect the triggering source and sequence position rather than assuming the event payload contains routing metadata.
- Activation and services — obtain dependencies from the host's scope; select per-event activation when state must not be shared within a page; do not rely on mutable handler fields surviving redelivery.
- Read-model argument — resolve related state by event source, or supply a key resolver when the model uses a different key. Stored state may lag.
- Middleware — wrap individual invocations for tracing or shared infrastructure, not business ordering.

**Replay and effects**

- Start at tail — skip existing facts only on first registration in a namespace. It never moves an observer that already has a saved position and does not suppress explicit replay. A kernel that predates it ignores the request and the new subscription catches up from the beginning, so upgrade the kernel before the client. Changing the subscription's identity makes a new observer that starts at the tail again, skipping anything the old one had not handled.
- Replay exclusion — disable replay for the whole observer or skip selected handlers when replay must not repeat their effects.
- Replay override — substitute a replay handler for the ordinary handler of that type, or bind a replay-only event type; ordinary handlers otherwise run unless excluded.
- Handler changes — deploying changed handler code does not reprocess history: the reactor continues from its saved position. Adding or removing a handled event type does not replay either on a kernel with default settings; the kernel recommends a replay instead of starting one. The development kernel image is the exception: it requests a replay when the reactor's set of handled event types changes, never for a code-only change, and a reactor with replay disabled is still not replayed. Request an explicit replay when earlier events must be handled again, and only when the handlers are replay-safe.
- Replay lifecycle — receive begin/end notifications for the replay or a partition when rebuilding auxiliary state.
- Retry schedule — a failed partition is retried automatically with exponentially growing delays, and recovery is requested again when the reactor subscribes again, for example after a deployment. After deploying the fix, check whether the partition recovered before requesting anything; an accepted retry is not proof of recovery. Retries are bounded by default; a maximum of zero retry attempts means unlimited retries. A partition that used up its attempts is quarantined and automatic retries stop. Once the cause is fixed, an operator retry of a connected reactor's exhausted partition is still accepted, but it keeps the spent budget, so one more failure quarantines the partition again; clearing its quarantine starts a fresh budget. For the retry budget and quarantine see `cratis-chronicle-inspect-observer` (where installed).
- Delivery identity — use the stable delivery identity plus a distinct label per external operation; a delivery attempt number is not a receipt key.
- Derived fact — return a registered event when success should append a fact, or complete without a result for no append.
- Targeted output — explicitly route an output to another source instead of inheriting the trigger's source.
- Multiple outputs — return an ordered collection for one append operation rather than appending incrementally in a loop.
- Output metadata — supply source, subject or stream metadata when the derived event needs routing or subject information distinct from its trigger.
- Guarded outputs — attach independent concurrency conditions to an ordered multi-target append when stale decisions must fail together. Missing or unset conditions permit strategy resolution; explicit no-check bypasses it. Where the SDK permits repeated guard labels, preserve them rather than collapsing them into a map.
- Effect epoch — deliberately change the identity of automatic returned outputs when redefining already-processed effects; keep output order stable otherwise.
- Result handler — register a custom interpreter only for recognized application return contracts; a command returned through an Arc integration is a new decision, not an already-established fact.
- Durable work without a fact (edge case, only where the SDK and kernel support it) — when the work is operational rather than domain history, such as a background task or one-time start-up or shut-down work for a rollout, record an occurrence. An occurrence is stored outside the event log, so no projection, reducer or reactor sees it, and it is delivered to its handler at least once under a lease. Record it with an idempotency identity taken from the originating request, and reuse that identity on a retry: a repeat with the same payload records nothing new, and a repeat with a different payload is refused. Its payload is stored as plaintext and is never erased with a subject, so keep personal data and secrets out. A receipted effect commits the handler's events together with a record of the outcome, so a repeated delivery returns that outcome instead of appending twice; it cannot make an external call atomic.

**Pages, recovery and alternatives**

- Explicit batch handler — bulk-process matching entries of a page, possibly across sources; bind each event type to exactly one method. Do not depend on order across methods or return per-event effects from a batch.
- Batch context — inspect whole-page identity, bounds and origin to distinguish live, catch-up, replay and retry from the filtered entries delivered to a method.
- Settlement — fail an affected partition at its entry or defer it when temporary unavailability is not a handling error; report by source to restart at its first entry or by entry to retain earlier progress. A whole-call failure fails all participating partitions; other methods can see duplicates after partial failure.
- Page size — bound event count or serialized bytes for downstream capacity; an oversized event travels alone. The kernel does not wait to fill live pages on the delay hint.
- Partition concurrency — cap independent partitions processed concurrently for downstream capacity; preserve order within each partition, not across them.
- Subscription readiness — wait before appending in a live-only test; handle timeout or cancellation rather than assuming registration means ready.
- State and failures — inspect progress and failed partitions before retrying; clear quarantine only after fixing the cause.
- Replay or fast-forward — replay to process history again. Fast-forward is the opposite: it moves the observer to the tail, skips every unhandled event without invoking the handler and discards its failed partitions. State already built is kept. Events appended after the tail was read are handled once the observer routes again; fast-forward does not lift an observer quarantine. Use it only to abandon a backlog deliberately, never as a repair.
- Operational diagnosis and repair — diagnose with `cratis-chronicle-inspect-observer` (where installed), which stops before changing state; perform an authorized retry, quarantine clear, replay, fast-forward, observer removal or job stop, resume or delete through `cratis-chronicle-cli-operations` (where installed), or through the SDK calls in your language reference. Each returns an outcome to match: an accepted call is not a completed repair.
- Retired reactor — a reactor whose code is deleted, renamed or moved without a pinned identity stays registered as a disconnected observer with its position. Remove it only when no service needs it; removal covers every namespace, and registering it again starts from the beginning.
- Two versions connected at once — when instances of two application versions register the same observer with different event types, the last registration wins and the other version stops receiving. Only when the last connected instance of the winner leaves does a superseded version take over: connected standbys are tried newest first, and one that cannot take over is skipped. This automatic hand-over neither lifts a quarantine nor reactivates a retired observer (a redeploy or restart that subscribes the reactor again does end its observer quarantine), and events of types only the departed version handled are not replayed to the new one. Serving both type sets at once is not supported: keep the overlap short or put new handling in a separate reactor with its own ID. The hand-over is not exactly-once, so keep effects keyed on delivery identity.
- Rehearsals and branches — reactors run in a rehearsal as in production, so its effects must be safe there. In a branch only reactors opted in for the branch name run (`[RunsInBranch("name")]`, TypeScript `@runsInBranch('name')`); every other reactor is skipped.
- Read-model reactor — observe additions, modifications or removals when the change to a view is the trigger. Use materialized change detection for stored snapshots when needed. Delivery is best-effort, not a durable event subscription: a failing handler is logged or reported and never retried, with no failed partition to recover and no exactly-once delivery. Changes made while disconnected are not guaranteed to arrive, a change can arrive again after reconnecting, and snapshot comparison can merge intermediate states. Never trigger once-only external effects (payments, messages) from a view change; react to the domain event with an event reactor and make the external call idempotent.

## Multi-step processes (sagas and process managers)

Cratis has no saga or process-manager building block. Build a multi-step process from facts, reactors and read models, chosen by its shape:

| Shape of the process | Use |
| --- | --- |
| Short and linear, no waiting (default) | A chain of reactors: each reactor handles one fact and returns the next event, or the next command where your language reference shows a command integration; without one a returned command is not executed. Add a work-list read model (`cratis-chronicle-project-view`): the opening fact adds the item, and only a completion or cancellation fact removes it. |
| Steps that also need guarded ordering and an explicit closure | Still facts, reactors and a work-list read model. Add a process stream: one stream per run, a stream decision guards the step order against competing appends (`cratis-chronicle-protect-decision`) and completing the stream refuses later appends (`cratis-arc-declare-command`, `references/csharp-chronicle-streams.md`). It gives only those two guarantees; it does not drive the steps. |
| Waits for a person, another fact or a deadline | The same chain with a work-list item that stays open while the process waits. The wait is not code: the next step is a reactor for the fact that ends the wait, such as the approval, the answer or the recorded expiry. A reactor never waits itself. |
| One entity's lifecycle | A status on the entity's read model, built from its facts (`cratis-chronicle-project-view`). Commands decide from the entity's facts, not from that status. |

**Outcome after the effect.** When a step calls an external system, the reactor makes the call first and returns the outcome fact only after the call is confirmed. Never append the outcome fact before the call or from the command that requested it: nothing rolls it back when the call fails, and every reader then sees an outcome that did not happen. A failed or unconfirmed call fails the handler, so the step is redelivered; make the call idempotent with the delivery identity. Record a refusal the external system confirms as its own fact, not as a handler failure.

**No rollback across steps.** Each step commits on its own, and nothing spans a reactor's returned events and commands, several returned commands, or several steps. A failed step is redelivered, so first make each step safe to repeat and let a transient failure retry. Compensate only when the domain decides to reverse completed work: record that decision as a fact and issue a compensating command for each completed step it reverses. Chronicle does not prevent a duplicate compensation, so make each one safe to repeat. Keep the item on the work list until a completion or cancellation fact removes it. Never delete or redact events to undo a step.

**A step that committed before its handler failed.** Skipping replay is not exactly-once delivery: a handler that fails after its command committed is redelivered and executes the command again. If the command mints a new identity on each execution, the retry addresses a different event source, and a uniqueness constraint refuses it on every attempt, so the partition never recovers by retrying. Before retrying the partition, reconcile the entity the first attempt committed to the key of the triggering fact and persist that mapping. From then on the handler looks the identity up, or allocates it once per triggering key. Never drop the constraint, swallow the refusal, parse an outside key as the local identity or match entities by name.

**Order.** Each handler method sees its events in order within one event source. Two methods of the same reactor are not ordered relative to each other, even for the same event source: a batch method and a per-event method each keep only their own order. When two effects must happen in a set order, handle them in one method. Order does not hold across event sources or between observers: a reactor can handle a fact before a projection has stored it, and the reverse. When logic needs the facts of two entities in order, put them on one event source or carry the needed data on the later event. Limiting partition concurrency protects a downstream system; it does not create a global order. With several instances of a service connected, keep the kernel's default fan-out, which keeps each event source on one instance while the set of connected instances is unchanged. Scaling or a reconnect can move an event source to another instance, so do not hold per-source state in instance memory.

## Deadlines, timeouts and expiry

Time passing is not a fact, and a reactor never waits, sleeps or owns a timer. Do not build a saga, a process manager or a timer per item. Whether the work is a slice of its own is decided in `cratis-modeling-design-event-model` (where installed).

1. **Pending list.** Keep a stored (materialized) read model of the open work, holding each item's deadline so the due ones can be selected by it. The opening fact adds the item; every fact that closes the work removes it. A passive model is not this list: each read replays the events and nothing is stored or indexed.
2. **Scheduled fact.** An application-owned clock fact carrying its time is appended when due, by a Chronicle scheduled append or the host's scheduler. Nothing runs until it is appended.
3. **Sweep.** A reactor handles the clock fact, selects the items due at the fact's time (never the wall clock) and issues one guarded command per candidate, passing that same time.
4. **The command decides again.** The list only nominates: it can lag, and a retried sweep meets items it already handled. A candidate that is gone or not yet due is refused as "nothing to do", and the sweep continues; any other refusal fails the handler.
5. **The expiry is a fact.** It removes the item, and the next step reacts to it.

Excluding the sweep from replay stops old clock facts from sweeping again. It does not make the sweep run once: initial catch-up and recovery of a failed partition still call it, which is why step 4 is required.

Worked sweep, the clock fact and result handling: `cratis-platform-deliver-slice` (Draining a to-do list and Time in its C# reference).

Read [provenance](references/provenance.md) when checking attribution.
