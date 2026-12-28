<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/events-and-constraints.md -->
# Events, tags and constraints

## Contents

- Events
- Inline events
- Tags
- Data subject
- Generations
- Public events and origin
- Constraints

Names in the examples are illustrative.

## Events

An event is a fact that happened, named in the past tense with its subject: `PermitIssued`, never `Created` or `PermitUpdated`. Declare it in the slice whose command or capture records it. Each event has one purpose; if an optional property exists only to cover a second situation, declare a second event.

```play excerpt
event PermitIssued
  description "A permit became valid for one vehicle in one zone."
  plate      PlateNumber
  zone       ZoneCode
  validUntil Date
```

| Member | Purpose |
| --- | --- |
| property lines | The payload. The event source id is never payload; projections read it as `$eventSourceId`. |
| `description`, `documentation` | Meaning and reasoning. |
| `tag <value>` | A tag stored on every occurrence. |
| `id "<old name>"` | Keeps the stored event name when an event that already has stored occurrences is renamed. Leave it out for a new event; an id equal to the name reports `PLAY0471`. |
| `file <path>` | Navigation to the realizing source. |

An event with no properties is valid: the fact and its source are the information.

## Inline events

`produces event <Name>` inside a command declares the event where it is produced, with each property typed and mapped on one line. Use it for a single-producer event. Inline declarations allow a rename-only `id "<old name>"`; extract to a standalone event for `generation` or `public`.

```play excerpt
produces event DeskReleased
  releasedBy String = $identity.id
```

## Tags

Tags are stored beside the event so consumers can filter and group.

- On the event: `tag booking`, `tag "billing"`, `tag $context.tenant`, `tag $context.identity.id`. Applies to every occurrence.
- On one `produces` block or one capture `append` block: applies to that append only.

Only a literal tag (a bare word or a quoted string) binds executably; a computed `$context` tag documents intent and is refused at executable binding.

A specification asserts tags with `tag` and `no tags` under `then <Event>`.

## Data subject

An event is about its event source unless it says otherwise. When the payload identifies a different person, mark that property `subject` as its last modifier:

```play excerpt
event ContactChanged
  customerId CustomerId subject
  note       String
```

One `subject` per event, on a required scalar `String`, `Uuid` or concept over them (or an `Int`-backed concept). The mark is lineage metadata for compliance reporting; it does not by itself erase or redact anything.

## Generations

An event without `generation` is generation 1. To change the shape of an event that has been stored, keep every earlier shape and add the next one in the same slice:

```play excerpt
event ProjectRegistered generation 1
  projectId Uuid
  name      String

event ProjectRegistered generation 2
  name String
```

- Generations start at 1 and continue without gaps.
- A reference to the event name means the highest generation; mappings, projections, constraints and `then` assertions are checked against that shape.
- Screenplay does not express the migration between generations; the target must supply it. See the `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`) skill before evolving a released event, and prefer a new, differently named event when the meaning changed.

## Public events and origin

- `public event <Name>` marks a local contract other applications may consume.
- `event <Name> from "<origin>"` declares a contract owned by another application; an origin implies `public`. With a generation: `public event Dispatched generation 1 from "Fulfillment"`.

Unmarked events are private. Commands cannot produce public events; only `Translate` slices cross the boundary. See the `cratis-screenplay-model-translation` (profile `cratis/screenplay`) skill.

## Constraints

A constraint is a rule the event store enforces when events are appended, so it holds under concurrency where a read-then-decide rule cannot. Declare it in the `StateChange` slice whose events it guards.

```play excerpt
constraint OneActivePermitPerPlate
  unique plate on PermitIssued
  released by PermitRevoked
  message "This vehicle already has an active permit"
```

| Line | Meaning |
| --- | --- |
| `unique <property>[, <property>…] on <Event>` | A key held by one event source is unavailable to every other. Prefer one required property. Repeat the line for other events that claim the same key. |
| `unique event <Event>` | An event source may have this event at most once. Several lines under one name are mutually exclusive. |
| `released by <Event>` | That event on the holding event source frees the claim. Repeatable. |
| `no overlap <start> for <length> <unit> on <Event> [per <property>…]` | No other event source in the same scope holds an overlapping interval. `until <end>` replaces `for …`. Repeat the line for other events that claim the same resource. |
| `buffer before\|after <n> <unit>` | Keeps other intervals clear of the core; `no overlap` only. |
| `ignore casing` | Compare text without regard to case. Property rules only. |
| `message "<text>"` | Returned instead of the default message. Never include the colliding value. |

Behavior to rely on:

- A violating event rejects the whole command; none of its events are committed.
- The holder may append the same value again. Appending a different value replaces the claim and frees the old value.
- Absent values are skipped. An event whose constrained properties are all absent claims nothing.
- Screenplay reference execution compares the remaining ordered values as a tuple; Chronicle joins their text with `-` before hashing. `("A-B", "C")` and `("A", "B-C")` therefore collide in Chronicle. Prefer one required canonical key. Use multiple properties only when every component is required and their rendered values exclude `-`; test the deployed store as well as the model.
- The constraint applies across the whole event sequence of a namespace (tenant), not only this slice.
- The name is the constraint’s identity. Chronicle treats a renamed property constraint as newly named and schedules a rebuild from stored events. Plan for historical reindexing and review collisions before relying on the renamed constraint; renaming does not reset historical claims.
- Property rules name properties the event declares directly; nested paths are not supported. Do not mix `unique event` and property rules under one name.
- A `constraint` with only `file <path>` names hand-written store-specific code. It warns (`PLAY0396`) and is refused by executable binding; prefer `unique`.

### Intervals that must not overlap

Use `no overlap` for a booking, shift or reservation that may not collide with another on the same resource.

```play excerpt
constraint RoomIsFree
  no overlap startsAt for lengthMinutes minutes on RoomBooked per roomId
  buffer after 15 minutes
  released by BookingCancelled
  message "The room is already booked at that time"
```

- Each booking is its own event source (`for bookingId`); scope the competition with `per roomId`. Routing events to the resource makes bookings replace each other and warns (`PLAY1212`). Without `per`, every target competes. Do not scope by resource and day: a booking can cross midnight.
- Intervals are half-open: one ending at 10:30 does not overlap one starting at 10:30. A buffer keeps the other interval's core out and buffers may overlap, so the required gap is `max(before, after)`.
- Start and `until` are required scalar `Date` or `DateTime` of one type (`Time` is `PLAY1211`). `for` takes a positive integer literal or a required `Int` property in minutes, hours or days (days only for `Date`). Scope keys are required scalar properties. Rules under one name agree on interval and scope types.
- The newest target event of a source replaces its previous claim, so rescheduling needs no release. Cancelling needs `released by`. Past claims stay until released, replaced or emptied; there is no clock.
- A recorded target event claims no period when its start or end is empty (null, an empty text or `0001-01-01`), or when its `for` length has a `pii` type and is null or zero. The period it held can then be booked again. Absent or unreadable values, a negative length and a zero length of any other type refuse as `Contract`, and so does every new event with empty dates or a length that is not positive.
- A malformed rule or buffer is `PLAY1210`; incompatible property types or scopes are `PLAY1211`.
- Chronicle has no interval constraint. A runner must concurrency-scope appends over the target and release event types, which serializes writers of those types. A host that cannot do this must refuse the model, and its sandbox specifications do not count as passes.

Use a constraint for uniqueness and non-overlap. Use `require` over a protected read for a state-transition rule, and `concurrency` to detect a racing change.
