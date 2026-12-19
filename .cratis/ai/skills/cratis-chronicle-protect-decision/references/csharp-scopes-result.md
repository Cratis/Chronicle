<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-scopes-result.md -->
# Read and refuse with a scope in C#


## Read the result

Check `HasConcurrencyViolations` on every append. A single append exposes `ConcurrencyViolation`; a batch exposes `ConcurrencyViolations`.

- A `ConcurrencyViolation` carries `EventSourceId`, `ExpectedEventSequenceNumber` and `ActualEventSequenceNumber`. When the kernel reports them it also carries `ConflictingEventTypeId` and `ConflictingEventSequenceNumber` (the first matching event after the expected position; both stay empty when that event could not be looked up), `Scope` (the predicate and expected position that failed) and `ScopeIndex`. All four are optional diagnostics and can be absent; a single-scope append can omit `Scope` and `ScopeIndex`. `ScopeIndex` counts the scopes the client sent after merging duplicates and resolving derived ones, not the list you passed: identify the failed guard by `Scope`. A violation caused by revised or redacted history rather than by a new event has equal expected and actual positions and no conflicting event. Log the violation, then read again and make a new decision; never resend the stale events.
- `ConcurrencyCheckPerformed` on a single append is true only when its scope was actually compared against the event store. It is false for `ConcurrencyScope.None`, when no scope was supplied or resolved, for an unchecked first append into a scope, and for an incomplete scope that was skipped. A success with false proves nothing about contention. Assert true in contention tests and whenever correctness depends on the guard running.
- On a batch the flag is true only when every scope sent was checked. False can therefore mean that some scopes were checked and others skipped: make every scope checkable rather than reading false as "nothing ran". A batch carrying idempotency keys is different. It first drops the guards on read-only labels and on labels already appended. It then reports true when, on any append attempt it made, every remaining scope was checkable; one unchecked remaining scope keeps that attempt false. An attempt that failed its check and wrote nothing still counts. True there proves neither that events were written nor that every dependency was checked.

## Refusals before sending

The client throws these while building or validating the append. Nothing is sent and nothing is appended. Fix the scope; do not drop a guard to make the append pass.

| Exception | Cause | Fix |
| --- | --- | --- |
| `ConcurrencyScopeLabelMustBeSpecified` | An event target or a scope label is unspecified, empty or whitespace | Give every event and every scope a real source ID |
| `ConcurrencyScopeEventSourceIdDoesNotMatchLabel` | A scope narrows by a source ID other than the label it is passed under | Label the scope with the source ID it narrows by |
| `IndependentConcurrencyScopeMustBeExplicit` | A label without appended events has a scope that is `NotSet` or incomplete | Give that scope a position or `.ExpectingNoMatchingEvent()` |
| `DuplicateConcurrencyScopeForEventSourceId` | One label carries contradictory scopes: the same predicate with two different positions, or `None` or `NotSet` mixed with another scope | Keep one scope per predicate; do not mix unchecked and checked scopes under a label |
| `IncompatibleConcurrencyScopesForEventSource` | Several distinct guards under one label on a kernel that does not advertise scope conjunctions | Upgrade the kernel, or pass one explicit scope that covers the whole decision; do not split the batch |
| `ConcurrencyScopeStreamDoesNotMatchAppend` | A definition-linked scope (`ForEventSource<T>(stream: ...)`) names another stream of the same definition than the single append is routed to | Guard the append's own stream. To guard another stream of the same source as well, use the ordered `AppendMany` overload and pass that stream's scope under the append's source label, not under a separate label. Pass the write-side scope explicitly beside it: an explicit scope for a label replaces the derived one |

## Derive a scope only for writes without an earlier decision

`ConcurrencyOptions.DefaultStrategy` defaults to `typeof(OptimisticConcurrencyStrategy)`. The strategy's `GetScope(source, eventTypes: watched)` reads the tail with the same filters it puts on the predicate. Its `GetScope(dimensions, source, ...)` overload applies the definition's concurrency dimensions, so a guard need not be per source. `[EventStream("Stream", Concurrency = ConcurrencyDimensions.EventSourceId | ConcurrencyDimensions.EventStreamType | ConcurrencyDimensions.EventStreamId)]` replaces the `[EventSource(..., Concurrency = ...)]` dimensions for appends through that stream; include `EventSourceId` when the rule is per instance. A strategy evaluated at append time cannot protect an earlier read.

- Set `options.ConcurrencyOptions.CheckFirstAppendIntoAScope = true` to have the optimistic strategy expect absence on an empty filtered tail. By default it skips the first check. Do not design on an unchecked first append: turn the option on, or pass `ConcurrencyScope.None` where an unchecked write is intended. An explicit absence expectation does not depend on this option.
- For a custom strategy set `DefaultStrategy = typeof(MyStrategy)` implementing `IConcurrencyScopeStrategy` (assigning any other type throws `TypeIsNotAConcurrencyStrategy` at configuration); do not substitute custom strategy guards for enforced read protection. Return `ConcurrencyScope.None` only when an unchecked write is intended.
- Keep `SkipIncompleteExplicitScopes` false: a narrowed explicit scope missing a position otherwise becomes unchecked rather than expecting absence. Keep `AllowRouteScopeStreamMismatch` false: a definition-linked explicit scope must match a single append's stream. Instead of weakening route validation, pass a dependency on another source as a labelled independent condition, and one on another stream of the same source under that source's label in the ordered batch overload.
