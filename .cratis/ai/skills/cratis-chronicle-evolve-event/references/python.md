<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/python.md -->
# Python: evolve an event type

Event types carry an id and a generation: `@event_type(id="book-borrowed", generation=1)`. The client registers the generation and a JSON schema generated from the dataclass members.

- Keep the id stable across class renames by pinning `id=`.
- Adding or changing a member in a way old events cannot satisfy needs a new generation. The client does not yet register migrations between generations, so a new generation does not convert stored events: model the change as a new event type, or add the generation with its migration from a client that supports migrations, then keep readers tolerant of both shapes.
- Never reuse an id for a different meaning, and never edit a published event's existing members in place.
- Reducers and reactors written against an older generation can opt into pinned delivery: `@reducer(Model, generation_delivery=EventGenerationDelivery.PINNED)` or `@reactor(generation_delivery=EventGenerationDelivery.PINNED)` (import `EventGenerationDelivery` from `cratis_chronicle`). The kernel then delivers content in the generation each handler's event type declares and `context.event_type.generation` reports it. The default is `COMPATIBILITY`. `context.appended_generation` is the generation originally appended, or `None` when unknown (always so for event-log reads).
- Done when the registered type shows the new generation in the event store and a replay of old events through the reducer produces the expected read model.
