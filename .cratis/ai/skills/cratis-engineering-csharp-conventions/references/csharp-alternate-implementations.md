<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp-alternate-implementations.md -->
# Alternate implementations and stubs

## Contents

- When this applies
- Match semantics, not signatures
- Values that mean "do not narrow"
- Stubs fail loudly
- Uncovered public surface
- How it is proven

## When this applies

Platform libraries often ship several implementations of one interface: a persistent one per storage engine and an in-memory one, so the real code paths can run without infrastructure. Use this when adding or changing any implementation that has a sibling.

## Match semantics, not signatures

The signature says nothing about the contract. Before changing one implementation:

1. Open the persistent implementation of the same member and read what it does with each argument, including ordering, paging, inclusive or exclusive bounds, and what "not found" returns.
2. Make the alternate implementation give the same answer for the same input.
3. Add or extend one spec that runs against every implementation, rather than one spec per implementation that each encodes its own belief.

A divergence here does not fail. It makes specs that run on the alternate implementation pass vacuously, which is worse than a red build.

## Values that mean "do not narrow"

Omission may be null, a sentinel, or an empty set. Match the specific entry point's contract. In Chronicle, `EventSequenceQueryCriteria` defaults its event source ID to null. Its `HasEventSourceId` uses the same null-safe test as the separate-parameter filter: neither null nor `EventSourceId.Unspecified` narrows the result.

```csharp
if (eventSourceId?.IsSpecified == true)
{
    events = events.Where(_ => _.Context.EventSourceId == eventSourceId);
}
```

For criteria-based reads, use `criteria.Matches(event.Context)` for in-memory matching or translate its predicates for the storage engine. Do not reuse the separate-parameter `Filter` predicates blindly:

| Input | `EventSequenceQueryCriteria` | Separate-parameter `Filter` |
| --- | --- | --- |
| Event source type | A non-empty type narrows, including `EventSourceType.Default`; null and `Unspecified` do not. | Narrows only if `eventSourceType?.IsDefaultOrUnspecified == false`; `Default` does not narrow. |
| Event stream type | A non-empty type other than `EventStreamType.All` narrows. | Narrows if `eventStreamType?.IsAll == false`. |
| Event stream ID | Not a criterion. | Narrows if `eventStreamId?.IsDefault == false`. |
| Event types | Null or empty means no filter; otherwise match the event type IDs. | Null or empty means no filter; otherwise match the event type IDs. |

Include null, sentinel, and concrete values in parity specs, especially the default source type on both entry points.

## Stubs fail loudly

A member that is not implemented yet throws a custom exception that names the missing member. Never leave it returning `Task.CompletedTask`, `default` or an empty collection: a spec can then assert on work that never happened. Either implement it or make the gap impossible to miss.

## Uncovered public surface

Treat "no spec touches this public API" as a defect in itself. A whole read surface can be dead for releases when nothing calls it. When adding public API, add at least one spec that exercises it end to end, through the same entry point a consumer uses.

## How it is proven

- One shared spec passes against every implementation of the interface.
- A query for "everything" returns the same rows from the alternate implementation as from the persistent one.
- A search of the change finds no member that returns a completed task or an empty result without doing its work.
