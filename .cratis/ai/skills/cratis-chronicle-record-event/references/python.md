<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/python.md -->
# Python: declare and record events

Prerequisite: a connected event store (`cratis-chronicle-connect-application`). In an Arc application, return the event from the command instead (`cratis-arc-declare-command`).

## Declare an event

```python
from dataclasses import dataclass

from cratis_chronicle import concept, event_type, tag

@concept
@dataclass(frozen=True)
class BookId:
    value: str

@tag("library", "loans")
@event_type
@dataclass
class BookBorrowed:
    borrower: str

@event_type(id="book-returned", generation=1)
@dataclass
class BookReturned:
    returned_by: str
```

- The type id defaults to the class name and the generation to 1. Pin `id=` for a shared contract or before a rename; the id, not the class name, identifies the schema.
- Attributes travel camelCased (`returned_by` is `returnedBy`). Supported members: UUIDs, datetimes, dates, times, timedeltas, decimals, enums, lists, dicts, nested dataclasses and `@concept` values (carried as the primitive they wrap). Keep exact amounts in `Decimal` or integer minor units, never `float`.
- `@tag(...)` labels every occurrence of the type; `tags=` on an append adds labels for that call (read them back in `event.context.tags`). On a reactor, reducer or projection class `@tag` labels the definition and does not filter events.
- Place `@event_type` above `@dataclass`.

## Append

```python
result = await store.event_log.append(book_id, BookBorrowed("ada"))
result.raise_if_failed()
```

- The event source id is a stable `str` or `UUID` of the affected instance, never a new id per write.
- A refusal is reported on the result, not raised: check `is_success`, `constraint_violations` and `concurrency_violations`, or call `raise_if_failed()` (raises `AppendFailedError`). Report a refused append as refused. Done when `is_success` is true and `sequence_number` is the position to retain.
- `append_many(event_source_id, [e1, e2])` appends several events for one event source atomically.

## Retry safely

A lost response is not a refusal. Use `append_once` with a key generated once per operation and reused on every retry:

```python
operation_id = str(uuid.uuid4())  # once, not per retry
result = await store.event_log.append_once(book_id, BookBorrowed("ada"), idempotency_key=operation_id)
result.raise_if_failed()
```

- `result.outcome` is `AppendOutcome.COMMITTED` (new event), `ALREADY_APPENDED` (the original sequence number, nothing written) or `ALREADY_APPENDED_AFTER_ERASURE` (a successful retry that restores no erased data). `UNKNOWN` comes from a newer kernel: the event may have been written, so reconcile before retrying.
- A key already bound to a different event shows in `result.idempotency_conflicts`. Keys are unique per event sequence and namespace and are retained, so keep personal data out of them. `append_many_once` takes `(event, key)` pairs; its `outcomes` and `sequence_numbers` follow input order.
- A kernel that does not support keyed appends rejects the call rather than appending without keys. A plain `append` is not deduplicated.

## Read

```python
for event in await store.event_log.get_for_event_source_id(book_id):
    print(event.context.sequence_number, event.context.event_type.id, event.content)
```

Also `get_from(sequence_number)`, `has_events_for(event_source_id)` and `get_tail_sequence_number(event_source_id=...)`.

## Context

Correlation, causation and identity travel in context variables, so they follow `async` code:

```python
from cratis_chronicle import Identity, correlation, identity

with correlation(request_id), identity(Identity(subject=user_id, name=user_name)):
    await store.event_log.append(book_id, BookBorrowed(user_name))
```

Gaps: seeding, copying and redacting events, and named tags are not supported; use the Chronicle CLI or a supported client. Event-source and stream definitions exist as transport-independent definitions in `cratis_chronicle.event_sources` but are not yet sent with appends.
