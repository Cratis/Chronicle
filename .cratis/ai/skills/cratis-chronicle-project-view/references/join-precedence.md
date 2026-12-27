<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/join-precedence.md -->
# Join precedence

Read this when a read model takes one value from two joined event types (such as registered and renamed), when a `From` mapping and a join write the same property, or when a joined value is stale after a reassignment. It holds for every SDK and for the declaration language.

## What the engine does

- A joined event that arrives updates every instance whose `on` property holds its key. It creates nothing.
- When a root (`From`) event is handled, Chronicle looks up, for each joined event type separately, the latest stored event of that type before the root event, and applies its mappings. This backfill is what lets a new relationship pick up data that is already in the joined stream.
- The joined types are resolved one by one. They are not merged into one chronological stream, so when two types write one property the result follows the order the joins are resolved in, not which fact is newer.
- Joined mappings run after the `From` mappings of the same event. A `From` mapping cannot clear a value the backfill reapplies, and no operation clears a joined value.
- The backfill looks the joined event up by event source id, also when the join matches by an event property. Append the root before such a joined event.

## Default: one field per joined type

When two joined types describe one value, map each to its own property and resolve the value to show by precedence, in the query or on the screen.

| Joined event | Writes |
| --- | --- |
| Registered, carrying the name | `registeredName` |
| Renamed, carrying the new name | `currentName` |

Show `currentName` when it has a value, else `registeredName`.

When the question is which of two facts happened last, store when each occurred in its own property and compare them. Never infer it from arrival order.

## Avoid

- Two joins writing one property. A reassignment backfills both types, and the older name can overwrite the newer one.
- A `From` mapping and a join writing the same property (the C# analyzer reports `CHR0042`).
- A `From` mapping meant to reset a joined value.

## Specify

Use two keys and cover both orders:

- Rename after assign: the joined event arrives when the instance exists.
- Assign after rename: the root event arrives when both joined events are already stored.
- Reassign to another key whose joined source was renamed earlier.

## Screenplay update-only handlers

Screenplay's `from <Event> key <property> update only` (ESM v82) changes an existing row and never creates one. A miss is discarded for good: a row created later does not apply the earlier event, live or on replay. A join cannot stand in for it, because a join backfills the latest earlier event by event-source id. Stage renders it (from 6.80) as the C# client's root `From` with `UpdateOnly()` or `[FromEvent<T>(updateOnly: true)]`, and refuses it only when the projection also joins or removes via a join on that event (`STAGE-ESM-093`). `ReadModelScenario` does not honor update-only handlers ([Chronicle#7004](https://github.com/Cratis/Chronicle/issues/7004)), so prove the missing-row case against a running store.
