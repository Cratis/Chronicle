<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/references/python.md -->
# Python: constraints and concurrency

Prerequisite: a connected event store (`cratis-chronicle-connect-application` where installed). Both mechanisms report on the append result; neither raises until you call `raise_if_failed()`.

## Unique constraints

```python
from cratis_chronicle import ConstraintBuilder, constraint

@constraint
class UniqueIsbn:
    def define(self, builder: ConstraintBuilder) -> None:
        builder.unique("unique-isbn").on(BookAdded, "isbn")
```

- `builder.unique(name).on(EventClass, *properties)` makes the property combination unique across the event sequence. Chain `.removed_with(EventClass)` to free a value when that event occurs, and `.ignore_casing()` for case-insensitive text.
- `builder.unique_event_type(name, *EventClasses)` allows each event source at most one event from the listed types (listing several makes them mutually exclusive).
- Give each constraint a stable name: it is the identity reported in a violation. A decorated class registers with the event store like other artifacts (`cratis-chronicle-connect-application` where installed).
- Done when appending a second event with the same value gives `result.is_success == False` and a `constraint_violations` entry naming the constraint; nothing is appended.

## Optimistic concurrency

```python
from cratis_chronicle import ConcurrencyScope

tail = await store.event_log.get_tail_sequence_number(event_source_id=book_id)
# ... read state and decide ...
result = await store.event_log.append(book_id, BookBorrowed("ada"), concurrency_scope=ConcurrencyScope(tail))
if result.concurrency_violations:
    ...  # state changed since it was read: read again and decide again
```

- The append is refused when a matching event was appended after `tail`. An empty source's tail is `EventSequenceNumber.UNAVAILABLE`, which disables the check; use `expects_no_matching_event=True` then. Narrow the scope with `event_types=(BookBorrowed,)`, `event_stream_type`, `event_source_type` or `event_stream_id`; require that nothing exists yet with `expects_no_matching_event=True`.
- Read the tail before reading the state the decision depends on, not after, so a concurrent append cannot slip between them.
- On a violation decide again from fresh state; never resubmit the same stale fact. Combine with `append_once` (`cratis-chronicle-record-event` where installed) when the call may also be retried.

Gap: there are no aggregates or units of work in this client; follow `cratis-chronicle-protect-decision`.
