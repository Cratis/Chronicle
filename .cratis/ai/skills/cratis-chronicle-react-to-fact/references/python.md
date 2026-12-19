<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/python.md -->
# Python: reactors

A reactor runs side effects as events are appended. Methods take an event and optionally its `EventContext`, and may be `async`; the event is matched by the first parameter's type.

```python
from cratis_chronicle import EventContext, reactor, tag

@tag("loans", "notifications")
@reactor
class LoanNotifications:
    async def borrowed(self, event: BookBorrowed, context: EventContext) -> None:
        await send_mail(f"{context.event_source_id} was borrowed by {event.borrower}")
```

- A method that raises fails only that event source's partition; the kernel retries it later while other event sources keep flowing. Do not catch and swallow an error to keep the partition moving: that loses the effect.
- Delivery is at least once and may repeat after a retry or reconnect, so make the effect idempotent (key it by `context.sequence_number` or the event source id). Never promise exactly-once effects.
- A reactor is created with no arguments; inject dependencies with `Artifacts.discover(..., instance_factory=...)` (`cratis-chronicle-connect-application` where installed).
- To act on a fact with a command, call it through its own pipeline; do not derive authority from the triggering event.
- Pinned generation delivery: `@reactor(generation_delivery=EventGenerationDelivery.PINNED)` (`cratis-chronicle-evolve-event` where installed).
- Observers re-register on every connection and need a running process; an unobserved event is delivered when the reactor next connects.
- Done when appending the event runs the method once per appended event and a raised error is retried.

Gap: reactor middlewares and observer management (replay, failed partitions) are not supported; use the Chronicle CLI for those.
