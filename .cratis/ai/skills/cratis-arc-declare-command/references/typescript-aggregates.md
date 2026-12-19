<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/typescript-aggregates.md -->
# Chronicle aggregate roots in TypeScript commands

Use an aggregate root when several commands share rules over one event source's history. It is an alternative to returning events from `handle()` after reading a read model; for a single command with a simple rule, returning events is the default. Requires `@cratis/arc.chronicle` and `builder.withChronicle(...)`. Names are illustrative.

## Define and bind

```typescript
import { field } from '@cratis/fundamentals';
import { eventType } from '@cratis/chronicle/events';
import { command, inject, key, rejected, validation } from '@cratis/arc.core';
import { AggregateRoot, commandAggregate } from '@cratis/arc.chronicle';

@eventType('SeatsReserved')
export class SeatsReserved {
    @field(Number) seats: number;
    constructor(seats: number) { this.seats = seats; }
}

export class Departure extends AggregateRoot {
    reserved = 0;

    constructor() {
        super();
        this.on(SeatsReserved, event => { this.reserved += event.seats; });
    }

    canReserve(seats: number): boolean { return seats > 0 && this.reserved + seats <= 40; }

    reserve(seats: number): void {
        if (!this.canReserve(seats)) throw new Error('The departure is full');
        this.apply(new SeatsReserved(seats));
    }
}

@command()
export class ReserveSeats {
    @field(String) @key() departureId = '';
    @field(Number) seats = 0;

    @inject(commandAggregate(Departure))
    handle(departure: Departure) {
        if (!departure.canReserve(this.seats)) return rejected(validation('The departure is full', ['seats']));
        departure.reserve(this.seats);
    }
}
```

The aggregate class is not registered or discovered; `commandAggregate(Departure)` is enough. Keep it in the slice file beside its events and command.

## Behaviour

| Member | Behaviour |
| --- | --- |
| `this.on(EventClass, handler)` | One handler per event class, registered in the constructor; a second handler for the same class throws. Runs on replay and on `apply`. Keep it to state changes: it runs again for every stored event on every load. The optional second argument is the stored event's context on replay and `undefined` during `apply`. |
| `apply(event)` | Runs the handler immediately and enrolls the event in the command's batch. |
| `isNew` (protected) | True when the route had no events at all at load, including event types the aggregate does not handle. Use it for create-once rules. |
| `commit()` | Optional. `return departure.commit()` makes the commit explicit. Never also return the same events: they would be appended twice, and Arc rejects a commit whose events were already staged. |

- **Loading:** by the command key (`@key()`, `getKey()` or `getEventSourceId()`). A command without a key fails before `handle()` runs. Only the event types the aggregate handles are replayed. One aggregate type is loaded once per command; there is no loading by another identifier.
- **Route:** the command's event source type, stream type and stream id. `@eventSourceDefinition(Source, 'Stream')` on the aggregate class instead loads and guards only that source and stream; a command and aggregate that declare different definitions fail.
- **Appending:** applied events are appended when the command succeeds, with nothing returned from `handle()`. A rejection or a thrown error appends nothing the aggregate applied.
- **Concurrency:** the tail of the route at load (every event on it, handled or not) is the concurrency scope. Anything appended to the route before the commit rejects the batch with a `concurrencyViolation` finding and appends nothing; submit again to reload.
- **Rejecting:** ask the aggregate in `handle()` and return `rejected(validation(...))`. A throw inside the aggregate is a guard against a caller that skipped the question and surfaces as an exception, not as validation.
- **Batch:** applied and returned events, including those of nested commands, share one batch on one event log. An append made directly on the event store inside `handle()` is outside it and stays stored even if the batch is rejected.
- **Stale reads:** `commandReadModel` and `readModelForValidation` read the stored projection, which can lag behind the aggregate's replayed state.

## Specifications

The in-memory `ChronicleCommandScenario` cannot load aggregates and fails the command. Specify aggregate commands with `ChronicleKernelScenario` (`cratis-arc-testing-typescript` where installed).

## Not supported in this SDK

A failure list on the aggregate, an activation hook, and loading an aggregate for an identifier other than the command key. Reject through validation or a thrown error, and use one event source per command key.
