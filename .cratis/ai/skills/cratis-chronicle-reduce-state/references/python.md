<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/references/python.md -->
# Python: reducers

A reducer folds the events of one event source into a read model. Each method takes an event, the read model so far (`None` for the first event) and optionally the `EventContext`; it returns the new state, or `None` to remove it. The event is matched by the first parameter's type, not the method name.

```python
import dataclasses
from dataclasses import dataclass

from cratis_chronicle import EventContext, reducer

@dataclass
class BookLoans:
    title: str = ""
    on_loan: bool = False

@reducer(BookLoans)
class BookLoansReducer:
    def added(self, event: BookAdded, current: BookLoans | None) -> BookLoans:
        return BookLoans(title=event.title)

    async def borrowed(self, event: BookBorrowed, current: BookLoans | None, context: EventContext) -> BookLoans | None:
        return dataclasses.replace(current, on_loan=True) if current else None
```

- Methods may be `async`. Keep them pure: no I/O, clock or randomness, because the kernel replays them; read time from `context`.
- Never mutate `current` in place; return a new instance (`dataclasses.replace`).
- `active=False` only stops maintenance; passive (on-demand) reducers are not supported.
- Pinned generation delivery: `@reducer(BookLoans, generation_delivery=EventGenerationDelivery.PINNED)` (`cratis-chronicle-evolve-event`).
- Read the result with `await store.read_models.get_instance_by_key(BookLoans, str(book_id))`; it is eventually consistent with the log.
- Done when appending the events changes the instance for that key and a method that raises leaves other event sources flowing.
