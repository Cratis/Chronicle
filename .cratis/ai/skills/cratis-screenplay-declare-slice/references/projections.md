<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/projections.md -->
# Projections

## Contents

- What a projection is
- Operation catalog
- Shared mappings: every and all
- Routing: which instance an event changes
- Mapping lines
- Dictionary entries
- Expressions
  - Text templates
- Projection fragment
- Joins
- Children and nested objects
- Removal
- Variants
- Projecting to a public event

Names in the examples are illustrative.

## What a projection is

`projection <Name> => <ReadModel>` declares how events become a stored, queryable read model. It is processed asynchronously after events are committed, so a read model is eventually consistent: a command's caller sees the change when the projection has caught up, and an `observable` query pushes it. A projection is rebuilt by replaying events, so it must depend only on events, never on the order of unrelated instances or on the current time. A projection is the default way to build a read model; use a reducer only when the next state needs the previous state in a way the operations below cannot express.

## Operation catalog

| Operation | What it does | Use when |
| --- | --- | --- |
| `from <Event>[, <Event>…]` | Creates or updates the instance an event selects. | Always: every projection has at least one. |
| automatic mapping (default) | Copies each event property into the read-model property with the same name and a compatible type. | Leave on; write lines only for renamed, constant or metadata values. |
| `no automap` | Turns automatic mapping off for the projection, or inside one `every` block. `automap` turns it back on in an inner scope that supports it. | Every value must be chosen explicitly, for example when a same-named property means something else. |
| `key <expr>` on a `from` | Selects the instance from a payload value instead of the event source id. | The read model is keyed by something other than the event's own source. |
| `key` block of `part = expr` lines | Selects an instance of a read model with several `key` properties. | Composite identity. |
| `key <Type>` block | Builds one composite-typed key value. | The key property itself is a `type`. |
| `every` | Mappings applied for every event the projection subscribes to. `exclude children` keeps child events out. | A last-changed timestamp or similar shared value. |
| `all` | Subscribes across every event type in the sequence. See Shared mappings below. | A view of activity regardless of event type. Rare. |
| `join <label> on <property>` with `with <Event>` blocks | Keeps values from a related entity current on existing instances. | The view shows data owned by another event source. |
| `children <property> identified by <expr>` | Maintains a collection property, one item per identity. | A list inside the view. |
| `nested <property>` | Maintains one optional object property. | A single owned sub-object. |
| `clear with <Event>` | Inside `nested`: sets the object back to absent. | The sub-object stops existing. |
| `remove with <Event> [key <expr>]` | Deletes the instance, or one child inside `children`. | The thing leaves the view. |
| `remove via join on <Event> [key <expr>]` | Inside `children`: removes, from every parent, the children whose identity equals the removal event's key. | A referenced entity is deleted. |
| `variant <ReadModel>` with `enters on <Event>` | One identity appears in exactly one of several read models. | Lifecycle stages need different shapes. |
| `sort by <path> [ascending\|descending]` | Inside `children`: inserts items in sorted position. | An ordered list. |
| `insert first` / `insert last` | Inside `children`: where a new item goes. | Newest-first or oldest-first lists. |
| `parent <expr>` | Inside a child `from`: the value that selects the parent instance. | The child event comes from a different event source than the parent. |
| `sequence <Name>` | Reads a named event sequence instead of the default one. | The events are stored in another sequence. |
| `file <path>` | Navigation to the realizing source. Additive. | An existing implementation. |

A `key` line directly on the projection does not route anything and warns (`PLAY0381`); put keys on each `from`.

Compiling does not report a read-model field that neither automatic mapping nor any line fills; only the opt-in `field-origins` check (`PLAY0534`) does (see Check it in the skill). It proves structure, not runtime behavior.

## Shared mappings: every and all

- `every` runs its mappings only for events the projection already subscribes to; it never broadens the subscription.
- A projection-level `all` subscribes to every event type, including types no `from` names, and runs its mappings for each.
- Use one `every` or `all` block per level. Inside `children` or `nested`, `all` loses the system-wide subscription and behaves as `every` (warning PLAY0380).
- `all` keeps the event-source default key: it produces one instance per event source that appends any event, never one total across sources. A `from` with its own key still routes that event by that key.
- An event type that only a `join` handles updates nothing when the join matches no instance, even with `all`. Add `include unmatched joins` as a line in the root `all` block to run the `all` mappings on the instance keyed by the event's source instead; the join mappings are not applied. A matching join routes the event as before. An older compiler rejects the line. It is allowed once, only at the root (`PLAY1264`). The executable model refuses it (`PLAY0268`), so such a projection cannot be specified or rendered yet; use it only when the owner wants those events counted.
- The reference evaluator refuses `all` beside removals, children or nested objects. Keep a projection you want to specify flat, or prove it on the runtime.

## Routing: which instance an event changes

- A `from` without a key changes the instance whose identity is the event's event source id.
- A key on one `from` does not carry over to another. Every handler for an event from a different source needs its own `key`.
- `from EventA key idA, EventB key idB, EventC` shares one mapping block between events that name the identity differently.
- The read model's `key` properties describe lookups. They do not route events; align each `from` key with them.
- A projection level uses each event type once. `from` (including comma-separated events), `remove with`, `remove via join` and `clear with` share one set, so a second reference to the same event is error PLAY0801, whether its key differs or matches. All joins at the level share a second, separate set, so an event may appear once in that first set and once in a join. The check compares event names exactly as written (case-sensitive); it does not resolve qualified names or generations. Each `children`, `nested` and variant block starts fresh, and separate projections are independent.
- Put all mappings for one event into its single `from` block at that projection level. Different events that change the same row may share one comma-separated `from` when their mappings match; otherwise give each its own `from`. A `from` routes its event to one row through its key, so a second `from` for the same event to reach another row is PLAY0801. A `join` updates every matching existing row, and `remove via join` removes matching children from every parent. Needing a second row does not make a second business fact. Emit a separate event only when a second domain fact actually occurs, produced by the command or reaction where it happens; never invent an event only to feed a read model, and a second key does not make a second fact.

### Ordinary `from`, `update only` and `join`

| Form | Event with no row yet | Later row creation |
| --- | --- | --- |
| `from E` (or `from E key k`) | Creates the row. | n/a |
| `from E key k update only` (ESM v82) | Writes nothing; the event is discarded for good. | Never applies the earlier event, live or on replay. |
| `join <label> on <property>` | Creates nothing. | Backfills: the latest earlier joined event is looked up. |

Use `update only` when an event may change a row but must not create it, and a late-created row must not pick it up. It takes one event at the projection root with an inline payload key: it addresses the row by that payload path, not by the event's event source id. It has no block `key`, no `parent` and no composite read-model identifier (`PLAY1238`) and is invalid outside the root projection body (`PLAY1239`). On a hit, its mappings and the scope's `every` mappings run.

```play excerpt
projection InvoiceBalance
  from InvoiceRegistered
    outstanding = total
  from PaymentRecorded key invoiceId update only
    subtract outstanding by amount
```

- Present: `InvoiceRegistered` then `PaymentRecorded` for that `invoiceId`: `outstanding` is the total less the amount.
- Missing: `PaymentRecorded` for an invoice that has no row: no row is created and nothing is written.
- Late creation: `InvoiceRegistered` arriving after that payment starts `outstanding` at the total; the earlier payment is not applied. A `join` would have applied it.

The model form selects ESM v82 and requires at least one such handler there. Stage renders it (from 6.80) as Chronicle's `UpdateOnly()` or `[FromEvent<T>(updateOnly: true)]`. It still refuses an event that the projection also uses in a join or a `remove via join` (`STAGE-ESM-093`). It also generates no read-model or query specification whose events reach the handler (`STAGE-ESM-011`), because Chronicle's `ReadModelScenario` does not honor update-only handlers ([Chronicle#7004](https://github.com/Cratis/Chronicle/issues/7004)); prove those cases against a running store. Never rewrite the handler as a join, which can backfill by event-source id.

For each event, write down its event source, its payload and the row it should change before writing the handler. Test two rows that would collide under the wrong key.

## Mapping lines

| Line | Effect |
| --- | --- |
| `target = <expr>` | Assigns. `set target to <expr>` is the same thing spelled out. |
| `set once target = <expr>` | Assigns only while the target has no value. |
| `clear target` | Sets the target to absent. |
| `increment target` / `decrement target` | Adds or subtracts one. |
| `count target` | Counts the events handled by this block. |
| `add target by <expr>` / `subtract target by <expr>` | Adds or subtracts an event value. `<expr>` may be one product of two numeric values, `add total by unitPrice * quantity` (only one `*`, only after `by`; selects language/semantic version `29.0`). A bare `total = unitPrice * quantity` is not supported. |
| `target.<dynamic key> = <expr>` | Writes one dictionary entry. See Dictionary entries. |
| `remove target.<dynamic key>` | Deletes one dictionary entry. See Dictionary entries. |

## Dictionary entries

A target may end in a dynamic key, so one property holds one entry per distinct key value:

```play excerpt
from SlotAssigned
  slots.$eventContent.slot = series
  count assignmentsByCaller.$causedBy.subject
from SlotDropped
  remove slots.$eventContent.slot
```

- **Key sources.** `.$eventContent.<path>` (an event property), `.$eventContext.<path>` (event metadata) or `.$causedBy.subject`, `.name` or `.userName`. Prefer `subject` to display names for identity. Any other `$` source, such as `.$eventSourceId`, is not resolved and becomes the literal key text (warning PLAY0299); to key by source, write `.$eventContext.eventSourceId`. `$eventContent` without a path, or another `$causedBy` member, is error PLAY0957. A path the handled event lacks is warning PLAY0961.
- **Operations.** Assignment, `set once`, `increment`, `decrement`, `count`, `add`, `subtract` and `remove` accept a dynamic key. `clear` with one is error PLAY0963: use `remove <target>`, which must end in a dynamic key (PLAY0956). Removing a missing entry does nothing. Escape a property named `with` or `via`, which would otherwise start a `remove with` or `remove via join` block: `remove @with.$eventContent.slot`.
- **Where they belong.** Screenplay has no dictionary type, so a dynamic key into a property the model's read model declares is warning PLAY0962. A dynamic key into a property the read model does not declare gets the usual unknown-property warning. Use dictionary entries only on a projection whose read model the Screenplay model does not declare, such as one defined in application code. Do not turn such a dictionary into `children`.
- **Proof.** Dynamic-key and `remove` lines are checked and printed, but binding refuses them with PLAY0268 and the reference evaluator does not run them. Prove update and removal against the runtime projection.

An explicit line wins over automatic mapping for the same target. A mapping whose source is absent writes absent; it does not keep the earlier value.

## Expressions

| Expression | Value |
| --- | --- |
| `name`, `address.city` | An event property or a path into it. |
| `$eventSourceId` | The event source id of the occurrence. |
| `$eventContext.occurred` | When the event occurred. |
| `$eventContext.eventSourceId`, `$eventContext.eventType` | Other occurrence metadata. |
| `$causedBy.subject`, `$causedBy.name`, `$causedBy.userName` | The identity recorded as the cause. |
| `"text"`, `42`, `true` | A literal. |
| `` `Order ${orderNumber}` `` | An executable text template in a `from` or `join` assignment; double quotes make a plain literal. See Text templates below. |

`$eventContext.` is the event's metadata. It is a different namespace from the command-side `$context.`; neither falls back to the other.

### Text templates

In a `from` or `join` handler, use ``fullName = `${firstName} ${lastName}` `` to set a scalar text property. `set` overwrites; `set once` keeps an existing value. Projection templates require ESM v68 support. Check that the target admits templates and that the Chronicle kernel evaluates them; passing specifications alone does not prove target support.

Each `${…}` reads a scalar event property path, `$eventSourceId`, an admitted scalar `$eventContext` path or a `$causedBy` member. The reference evaluator supports `$causedBy.subject`, `.name` and `.userName`; an admitted context path can still require a host evaluator. Holes are reads, not arbitrary expressions.

Parts concatenate in order: text is unchanged, booleans are `true` or `false`, and numbers use invariant formatting. Null or an absent optional value contributes empty text without trimming surrounding text; an absent required number contributes `0`.

| Diagnostic | What to change |
| --- | --- |
| `PLAY1202` | Use `set` or `set once` on scalar text, not an enum, a collection, a non-text target or an arithmetic operand. Assign an enum property its member as quoted text, `stage = "won"`; a bare member is read as an event property (`PLAY0273`). |
| `PLAY1203` | A template key or parent key reaching the binder is refused. Map the stored identity property instead. A template in a typed composite key part fails earlier, at source compilation (`PLAY0073`). |
| `PLAY1204` | A graph mapping cannot use a template. Read the desired text from an event property. |
| `PLAY1205` | Move the assignment from `every` or `all` to a `from` or `join` handler. |
| `PLAY1206` | Use literal text or an admitted scalar read. Date-times, including `$eventContext.occurred` and DateTime-based concepts, can format in host-local time and fail even at source compilation. Map the date-time separately or read already formatted text. |
| `PLAY1207` | A projection template cannot contain a literal `${` or escape a hole with `\${`. Use a plain string or read the literal text from an event property. |

`PLAY1201`, the blanket projection-template refusal, is retired.

## Projection fragment

```play excerpt
type TripLine
  tripId   TripId
  distance Distance

type Insurance
  provider     String
  policyNumber String

module Fleet
  feature Vehicles
    slice StateView VehicleOverview
      readmodel Vehicle
        id            VehicleId key
        plate         String
        depotId       DepotId
        depotName     String
        driverName    String optional
        totalDistance Distance
        tripCount     Int
        addedAt       DateTime
        lastActivity  DateTime
        trips         TripLine[]
        insurance     Insurance optional

      projection VehicleProjection => Vehicle
        every
          lastActivity = $eventContext.occurred
          exclude children
        from VehicleAdded
          id = $eventSourceId
          set once addedAt = $eventContext.occurred
        from DriverAssigned
          driverName = driverName
        from DriverUnassigned
          clear driverName
        from TripLogged
          add totalDistance by distance
          count tripCount
        from TripVoided
          decrement tripCount
        join depotName on depotId
          with DepotOpened
            depotName = name
          with DepotRenamed
            depotName = name
        children trips identified by tripId
          sort by distance descending
          from TripLogged key tripId
            parent $eventSourceId
            distance = distance
          remove with TripVoided key tripId
        nested insurance
          from InsuranceSet
            provider     = provider
            policyNumber = policyNumber
          clear with InsuranceCancelled
        remove with VehicleRetired

```

The fragment assumes the concepts and the events are declared elsewhere in the model; `plate` and `depotId` arrive through automatic mapping from `VehicleAdded`.

## Joins

`join <label> on <property>` matches the joined event's **event source id** against the read-model property. A payload field with the same name does not establish the match. The label is for readers.

- A join enriches instances that exist. It never creates one.
- When a `from` later sets the `on` property, the latest joined values are looked up, so both arrival orders end in the same state. Prove both orders in specifications. A `with` block that sets the `on` property does not trigger that lookup: the row keeps the old joined values until the next joined event. When an event moves rows to another record, as a merge does, carry the new joined values on that event and set them in the same `with` block.
- Inside a `with` block, `automap` copies same-named properties of the joined event.
- Inside `children`, the child's identity is what must match.

## Children and nested objects

Declare the item shape as an application-root `type` and the property as `Type[]`. `identified by` names the item property that identifies one item.

- A child `from` routes to the parent by event source id unless `parent <expr>` names the parent's identity.
- `key <expr>` on a child `from` selects the item.
- `sort by` positions an item when it is inserted; a later change to the sort field does not move it.
- Children blocks nest: a child may itself declare `children`, `nested`, `join` and `remove with`.
- `nested <property>` builds one optional object from its own `from` blocks and returns it to absent with `clear with`.

## Removal

- Root `remove with <Event>` deletes the whole instance; a later `from` for the same key creates it again.
- When a removed record can be restored, every view that removes it on the delete fact also needs a `from` on the restore fact, or the record never returns to that view. That `from` can only set what the restore fact carries, so give the fact the values the view needs, or keep the row and map a deleted flag. Specify delete followed by restore for each such view.
- Use the same key rule for removal as for creation: `remove with UserDeleted key userId`, or a `key` block naming every part.
- Inside `children`, `remove with` removes one item and leaves the parent.
- `remove via join on <Event> [key <expr>]` works only inside `children`, never inside a `nested` object. It removes, from every parent, the children whose identity equals the removal event's key (its event source id, or the explicit `key`). At the projection root it parses and validates, but Chronicle does not delete root instances through it, and `screenplay specs` refuses the whole projection (`UnsupportedProjectionBlock`), so every specification that depends on that projection is reported unsupported. A `join` only copies values; it never cascades a deletion. To delete a root row, use `remove with <Event>` on an event that carries that row's own key. When rows must disappear with a related entity, model them as `children` identified by that entity's key and use `remove via join on` its deletion event.

## Variants

```play excerpt
projection VehicleState
  variant OnRoad
    enters on VehicleAdded
    enters on ServiceCompleted
  variant InService
    enters on ServiceStarted
```

The projection names a shared identity, not a read model; it has no `=> Target`. Each variant is a declared read model. An entering event places the identity in that variant and removes it from the siblings. Other handlers inside a variant update it only while the identity is there. Keep the entering events on the shared entity's event source.

## Projecting to a public event

In a `Translate` slice with `direction outbound`, a projection may name the slice's `public event` after `=>`. It then publishes that event from private events. See the `cratis-screenplay-model-translation` (profile `cratis/screenplay`) skill.
