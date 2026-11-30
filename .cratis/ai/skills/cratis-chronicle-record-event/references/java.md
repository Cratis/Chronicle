<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/java.md -->
# Append through the Java facade

Declare a Java record `@EventType public record AuthorRegistered(String name) {}` in its own file and register it. On the blocking store, `var result = store.getEventLog().append(authorId, new AuthorRegistered(name));`. Inspect the outcome before using `result.getSequenceNumberValue()` as a position. Do not call suspend APIs or invent a position when transport fails.

## Append through a declared event source

Choose this when the account declares named streams or default concurrency dimensions. Include the definition in artifact discovery:

```java
import io.cratis.chronicle.eventSources.ConcurrencyDimension;
import io.cratis.chronicle.eventSources.EventSource;
import io.cratis.chronicle.eventSources.EventStream;

@EventSource(concurrency = {ConcurrencyDimension.EventSourceId, ConcurrencyDimension.EventStreamType},
    streams = {@EventStream(name = "Transactions", description = "Account movements")})
class AccountEventSource {}
```

Build options with `new AppendOptionsBuilder().throughEventSource(AccountEventSource.class, "Transactions").build()` (from `io.cratis.chronicle.java`) and pass them to `sequence.append(accountId, deposited, options)`. The named stream is validated. A contradictory explicit route fails the whole append, including a multi-entry batch. Unless an explicit concurrency scope is supplied, the declared dimensions narrow the tail that is read and checked. Verify that the event lands in the declared stream and a batch containing a contradictory route appends nothing.
