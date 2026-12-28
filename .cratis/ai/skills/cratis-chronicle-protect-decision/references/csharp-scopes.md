<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-scopes.md -->
# Attach the predicate used by an explicit decision

- [`csharp-scopes-result.md`](csharp-scopes-result.md) — read when reading a scope result, handling refusals before sending, or deriving a scope for writes without an earlier decision.


## Build the scope from the position the decision used

Prefer the decision token: it captures both the fold's position and its filters. When you own a different, equally consistent read, import `Cratis.Chronicle.EventSequences.Concurrency` and build its predicate. Here `observed` is the position used by that read, **not** a tail fetched after deciding.

```csharp
var watched = new[] { typeof(SeatOffered).GetEventType()!, typeof(SeatReserved).GetEventType()! };
var observed = await eventStore.EventLog.GetTailSequenceNumber(eventSourceId: source, filterEventTypes: watched);
if (observed.IsUnavailable) return; // No seats offered.
var history = await eventStore.EventLog.GetForEventSourceIdAndEventTypes(source, watched);
var available = 0;
foreach (var e in history)
{
    if (e.Context.SequenceNumber.Value > observed.Value) continue;
    available += e.Content switch { SeatOffered => 1, SeatReserved => -1, _ => throw new System.InvalidOperationException() };
}
if (available <= 0) return;
var scope = new ConcurrencyScopeBuilder().WithEventSourceId(source).WithEventTypes(watched).WithSequenceNumber(observed).Build();
var result = await eventStore.EventLog.Append(source, new SeatReserved(), concurrencyScope: scope);
```

Import `Cratis.Chronicle.Events` for `GetEventType()`.

- `WithSequenceNumber` bounds matching history from above. For an empty matching history use `.ExpectingNoMatchingEvent()` instead. Zero is an actual position. `ConcurrencyScope.None` disables the check for a deliberately unconditional append; `NotSet` means no explicit scope supplied.
- Add `.WithEventSourceType(sourceType)`, `.WithEventStreamType(streamType)` or `.WithEventStreamId(streamId)` only for dimensions that bounded the read; omitting a dimension broadens the predicate. `ForEventSource<Trip>(stream: "Departures", streamId: streamId)` uses an `IEventSource` definition to set source type and resolve the declared stream, **not** the source ID.
- `WithEventType(typeof(SeatReserved))` and `WithEventType(eventType)` accept runtime types and Chronicle event types; `WithEventTypes(watched)` adds a collection. Without a type restriction all matching types count. Never omit a type that can change the rule.
- For several operations on one source, import `Cratis.Chronicle.EventSequences.Operations` and use `await eventStore.EventLog.ForEventSourceId(source, s => s.WithConcurrencyScope(scope).Append(new SeatReserved())).Perform();`. The configuration overload, e.g. `WithConcurrencyScope(b => b.WithEventSourceId(source).ExpectingNoMatchingEvent())`, builds the scope inline.
- For a mixed batch use `await eventStore.EventLog.AppendMany(events, concurrencyScopes: new Dictionary<EventSourceId, ConcurrencyScope> { [source] = scope, [other] = otherScope });`. Match the label to the scope's explicit source ID. An independent guard (a label without appended events) must identify its own protected history explicitly. For multiple predicates under one label pass the ordered `IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>` overload with `correlationId` and `tags`. With no explicit scope for a label, the client resolves each distinct route (declared dimensions, stream type, stream ID and source type) through the strategy. A route can resolve to no checked guard, for example an empty matching history under default settings. Equal resolved predicates share the earliest expected position, even when they come from different routes; different predicates keep separate guards, and the client never widens them into a whole-source check. In a batch without idempotency keys, several guards under one label, derived or explicit, need a kernel that advertises scope conjunctions. Otherwise the client throws `IncompatibleConcurrencyScopesForEventSource` before sending, and nothing is appended. Upgrade the kernel, or deliberately pass one explicit scope that covers the whole decision and accept broader conflicts. A batch in which any event carries an idempotency key refuses several distinct guards under one label even on a capable kernel, and writes nothing. On retry it keeps independent guards while events remain, but moves a guard on a label whose events were already appended to that label's durable tail, so a write in between goes unseen; a fully applied replay checks nothing. Do not use idempotency keys when the decision depends on such a guard. Do not split the batch: separate appends no longer protect the decision atomically. Do not overwrite a guard in a dictionary. Inspect `AppendManyResult.ConcurrencyViolations` (single append: `AppendResult.ConcurrencyViolation`) separately from constraint violations and unknown outcomes.

## Inspect a scope and a position

- `scope.ExpectsNoMatchingEvent` is true when the scope asserts absence, which is what `.ExpectingNoMatchingEvent()` builds.
- `scope.IsIncomplete` is true when the scope is neither `NotSet` nor `None` and carries neither a position nor an absence expectation. An incomplete explicit scope that narrows history is treated as expecting absence unless `SkipIncompleteExplicitScopes` is on; one with no narrowing at all is sent unchecked.
- `EventSequenceNumber.First` is position zero, a real position. A tail lookup over empty matching history returns `EventSequenceNumber.Unavailable` (`IsUnavailable`); `IsActualValue` is true only for a real position. Express absence with `.ExpectingNoMatchingEvent()`, never with `First` or `Unavailable`.
