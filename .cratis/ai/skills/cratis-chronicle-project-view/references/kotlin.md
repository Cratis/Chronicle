<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/kotlin.md -->
# Project a Kotlin read model

Use `io.cratis:chronicle` with a connected event store and registered event types. Names are illustrative. Discover the following artifacts with the store, or register `Ticket::class` with `store.readModels.register` and `store.projections.register` in a coroutine.

```kotlin
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.projections.*
import io.cratis.chronicle.readModels.ReadModel

@EventType data class TicketOpened(val subject: String)
@ReadModel
@FromEvent(TicketOpened::class)
data class Ticket(
    @FromEventSourceId val id: String = "",
    @SetFrom("subject") val title: String = ""
)
```

Append `TicketOpened("Replace valve")` on source `t1`; after processing, `store.readModels.getInstanceByKey(Ticket::class, "t1")?.title` should be `Replace valve`. If missing, check store, namespace, key and observer progress before changing the mapping.

## Declaration and keys

- Matching names auto-map. Put `@NoAutoMap` on the class or an excluded member for explicit ownership. With `@SetFrom("details.label", TicketOpened::class)` read a different payload path; without an event type it applies across matching declared sources.
- `@Projection(id = "OpenTickets", eventSequence = "intake")` overrides projection identity and sequence independently; otherwise class name and event log. `@ReadModel(id = "Tickets", displayName = "Ticket list")` configures model identity separately. Keep deployed IDs on rename. All-optional primary constructor parameters let the SDK serialize an initial instance; use deterministic defaults.
- Use `@Passive` from `readModels` for occasional keyed folds instead of a stored window. `@NotRewindable` marks the definition non-rewindable; it does not block observer replay. `ChronicleOptions.defaultSinkTypeId` selects the document sink; otherwise `CHRONICLE_SINK_TYPE` or MongoDB.
- For an explicit definition instead of model annotations implement `IProjectionFor<Ticket>` and override `fun define(builder: IProjectionBuilderFor<Ticket>) { builder.from(TicketOpened::class) { it.set(Ticket::title).toProperty("subject") } }`. Register the projection **instance**, not its class. Use `autoMap()`, `noAutoMap()` or `notRewindable()` on the root builder. `set(...).to { e -> ... }` is `@Deprecated` and never runs the lambda: it maps the event property with the same name as the target read-model property, so when the names differ the field is never set. Map a differently named event property with `toProperty("eventPropertyName")` (a String; there is no property-reference overload) and a constant with `toValue(...)`.
- Default key is event source ID. Use `@FromEvent(TicketOpened::class, key = "ticketId")` only if the event actually carries `ticketId`. In a `from` block use `it.usingKey("ticketId")`, `it.usingConstantKey("all")` for one summary, or `it.usingCompositeKey { k -> k.property("site", "siteId"); k.toEventContextProperty("source", "eventSourceId") }` for structured identity.

## Event and property operations

- Put `@Join` on a Kotlin property, not with `@field:`, which the reader misses. A join needs the team ID already stored on the ticket. `TicketOpened` above carries none, so declare `@EventType data class TicketAssigned(val teamId: String)`, add `@FromEvent(TicketAssigned::class)` and `val teamId: String = ""` to `Ticket` (matching names auto-map) and append it on the ticket's source. Then `@Join(TeamNamed::class, on = "teamId", eventPropertyName = "name") val teamName: String = ""` follows the stored team ID. `on` names the read-model property that holds the joined source's ID; Chronicle matches it against the joined event's event source ID, so the event payload need not repeat that ID. Every `@Join` for one event type shares a single `on`, taken from the first mapping, so give them all the same `on`. `on` and `eventPropertyName` both default to the annotated property's own name; set `eventPropertyName` whenever the event field you want has a different name. If the defaulted name is missing from the event, registration throws `InvalidPropertyForType`; if the event has a field with that name, that field is mapped without error. Fluent equivalent: `builder.join(TeamNamed::class) { it.on("teamId").set<String>("teamName").toProperty("name") }`; `on`, `set` and `setOnce` also accept property references such as `it.on(Ticket::teamId)`.
- `@RemovedWith(TicketClosed::class)` deletes by key; `@RemovedWithJoin(TeamDeleted::class)` deletes by join. Fluent `removedWith` accepts `usingKey` and `usingParentKey`; `removedWithJoin` accepts `usingKey`.
- `@SetValue(TicketClosed::class, "closed")` assigns a literal (write numeric and boolean constants as text); `clear = true` instead of a value clears a nullable field. `@SetFromContext(TicketOpened::class, "occurred")` copies context. Add `setOnce = true` to `SetFrom` or `SetFromContext` for first nonempty assignment.
- In a `from` block use `it.set(Ticket::id).toEventSourceId()`; other assignment sources include `toValue("open")`, `toProperty("subject")`, `toEventContextProperty("occurred")`, and `toCausedBy(CausedByProperty.SUBJECT)` (`NAME` and `USER_NAME` are for display). Use `setOnce` instead of `set` for first assignment.
- `@AddFrom(TimeLogged::class, "minutes")` / `@SubtractFrom(TimeCorrected::class, "minutes")` apply a numeric delta. Fluent `it.add("total").with("minutes")` or `subtract`. `@Count`, `@Increment`, `@Decrement` take an event type and optional `constantKey = "all"`; fluent `it.count("changes")`, `increment` and `decrement` change by one.
- `@FromEvery(contextProperty = "occurred")` or `@FromAll(property = "label")` sets a shared mapping. Context takes precedence over payload. Both write the same catch-all definition; fluent `fromAll` delegates to `fromEvery`. Use `builder.fromEvery { it.set<String>("actor").toCausedBy(CausedByProperty.SUBJECT) }`; `setOnce` and the other assignment sources except `to` are also available. `@CountFromAll("eventSourceId")`, `@IncrementFromAll` and `@DecrementFromAll` group by the named context key; fluent `it.count("changes", "eventSourceId")` (or `increment` / `decrement`).
- Dictionary: in `from`, `val key = DictionaryKey.fromEvent("category")`; `it.add("minutesByCategory", key).with("minutes")`. The key can instead be `DictionaryKey.fromContext("eventType.id")` or `DictionaryKey.fromCausedBy(CausedByProperty.SUBJECT)`. `set`, `setOnce`, `count`, `increment`, `decrement`, `add`, `subtract` target one entry; `it.removeKey("minutesByCategory", key)` deletes just that entry. Payload paths are case-sensitive.

## Collections and variants

- On `val notes: List<Note>` use `@ChildrenFrom(NoteAdded::class, key = "noteId", identifiedBy = "id", parentKey = "ticketId")`. Map child fields on `Note`; key selects the child, parentKey selects the ticket (both default to source ID). Append is default. Specify only one of `prepend = true`, `orderBy = "rank"`, `orderByDescending = "rank"` and keep ordering consistent across events. For child removal specify `@RemovedWith(NoteDeleted::class, key = "noteId", parentKey = "ticketId")` on the parent’s `notes` collection property alongside `@ChildrenFrom`, not on `Note`.
- Fluent: `builder.children(TicketDetail::notes, Note::class) { c -> c.identifiedBy("id").orderBy(Note::rank).from(NoteAdded::class) { it.usingKey("noteId").usingParentKey("ticketId").set(Note::text).toProperty("message") } }`. `prepend()` and `orderByDescending` change insertion order; `setOnce` preserves first child value. Fluent child removal is unsupported; use a model-bound collection when children must be removed.
- For one optional sub-object use `@Nested val assignment: Assignment? = null`; put `@FromEvent(Assigned::class)` and `@ClearWith(Unassigned::class)` on `Assignment`. Fluent `builder.nested(TicketDetail::assignment, Assignment::class) { it.from(Assigned::class) { m -> m.set(Assignment::name).toProperty("name") }; it.clearWith(Unassigned::class) }`.
- Use `@VariantOf(WorkItem::class, key = "id")` and `@EntersOn(TicketOpened::class)` for a stage-specific model. `EntersOn` accepts an explicit event key. Other events update only. Fluent `builder.variantOf(WorkItem::class, Ticket::id).entersOn(TicketOpened::class)`. Register sibling variants and the `@GlobalFor(WorkItem::class)` shared mapping class together; verify entering the other stage removes the previous instance.

For graph declarations and traversal boundaries see [Graph projections](kotlin-graphs.md).

## Reading and operating

With `val rm = store.readModels`, use suspend reads in a coroutine:

- `rm.getInstanceByKey(Ticket::class, "t1")` returns null if absent. `rm.dehydrateSession(Ticket::class, "t1", sessionId)` releases session state; the keyed lookup has no session argument.
- `rm.getInstances(Ticket::class, eventCount = 100)` bounds folded events, not result rows. Omit the bound only for an intentional whole-collection read. `rm.getSnapshotsById(Ticket::class, "t1")` gives historical snapshots by correlation.
- `rm.materialized.getInstances(Ticket::class, skip = 50)` fetches stored rows (defaults: skip 0, take 50). `rm.materialized.observeInstances(Ticket::class).collect { page -> ... }` emits windows including the initial page; `rm.watch(Ticket::class).collect { changes -> ... }` emits changesets, not initial rows. Cancel the collecting job when done. `IReadModelReactor` handlers such as `fun modified(ticket: Ticket)` consume these changesets, not materialized page differences; register one with `ReadModelReactors(store.readModels, store.eventLog).register(TicketAlerts())` (not discovered) and cancel the returned `Job` when done.
- For externally queried records `rm.release(ticket, subject)` or `rm.releaseMany(tickets)` returns released values; authorize first.
- `store.projections.query("from TicketOpened\n    set title to subject")` previews a declaration against the event log without registering it. Supply `eventSequenceId` for another sequence. Match `ProjectionQueryResult.Projected` (`entries` JSON or `instancesOf(Ticket::class)`) vs `Invalid` (`errors` with line, column and message). Register graphs and query the graph sink instead. In text, set `automap` or `no automap` in a join’s `with` block to override its scope. Keep the declaration as the source of truth; code generation loses the override.
- This client has no observer-completion wait. To read a change just appended, use a `@Passive` read model, which is computed from the events on each read, or let the consumer observe the stored view (`rm.materialized.observeInstances`, `rm.watch`). Never sleep for a fixed delay and assume the view has caught up.
- Inspect `store.observers.getAll()` and `store.failedPartitions.getFor("OpenTickets")` when a view lags. `store.observers.fastForward("OpenTickets")` intentionally abandons backlog; do not use it to repair a mapping.

## Definition errors

Thrown while the definition is built or registered; fix the declaration.

| Exception | Cause |
| --- | --- |
| `InvalidPropertyForType` | A validated model-bound path names an event or event-context property whose first path segment (compared case-insensitively) does not exist, including a name defaulted from the annotated property (such as `@Join` without `eventPropertyName`). Not checked: `@Join`'s `on` (a read-model property), `@SetFrom` without an event type, and the payload `property` of `@FromEvery` or `@FromAll` |
| `UnknownReadModelProperty` | A builder call names a property the target type does not have, or `@ChildrenFrom`'s `orderBy` or `orderByDescending` names a property the child type does not have |
| `ChildrenOrderingAlreadyDefined`, `ConflictingChildrenOrdering` | A child collection given more than one ordering |
| `VariantMustDeclareEntersOnEvent` | A variant without the event that activates it |
| `GlobalHandlerPropertyNotOnVariant` | A shared (global) handler maps a property one variant lacks |
| `ProjectionRegistrationNotApplied` | The kernel accepted the registration but could not apply it; read `failure` |

## Not supported in this SDK

- No document builder for projection tags, pinned generation delivery (projections use compatibility delivery), per-projection container, model indexes, event output, or per-stream passive configuration. Use store configuration or backing-store indexes where appropriate; use an owning service with the required declaration surface otherwise. `@NoAutoMap` excludes a mapping, not a field from the query contract.
- No standalone context key on `from`, constant/context/composite parent-key builder, scalar child assignment, add-child-from-payload builder or fluent child join. Map explicit payload keys and concrete identified child events, or move the definition to a supported declaration surface.
- No keyed fold metadata/session overload, typed admitted decision read, reactor over materialized page windows or typed projection replay/wait operation here. Use a guarded command in its owning service; collect materialized pages and compare by identity if needed. To replay, run `cratis chronicle observers replay <observer-id>` (the observer id is the projection id; see `cratis-chronicle-cli-operations` where installed), then verify the processed position rather than assuming append means caught up.
